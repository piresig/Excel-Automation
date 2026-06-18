using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Automation_API.Services
{
    public class MacroSvgPreviewService
    {
        private const string PreviewVersion = "macro-svg-v2-insert-expand";
        private const bool IncludeTextInCompactPreview = false;
        private const int MaxInsertDepth = 4;

        public MacroSvgPreviewResult Generate(int macroId, string macroName)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            MacroSvgPreviewResult result = new MacroSvgPreviewResult
            {
                MacroId = macroId,
                MacroName = Safe(macroName)
            };
            string odaPath = string.Empty;
            int entityCount = 0;
            string entityTypes = string.Empty;
            DxfParseResult parsed = null;

            try
            {
                if (macroId <= 0)
                {
                    result.ErrorMessage = "MacroId was not provided.";
                    return result;
                }

                UserConfigurationsStore store = new UserConfigurationsStore();
                UserConfigurations configurations = store.Load();
                string applicationDataFolder = Safe(configurations.ApplicationDataFolder);
                MacroFolderResolveResult resolved = new MacroFolderResolver(store).Resolve(applicationDataFolder, macroId);
                result.ResolvedMacroPath = resolved.MacroFolder ?? string.Empty;
                if (!resolved.Success || string.IsNullOrWhiteSpace(result.ResolvedMacroPath))
                {
                    result.ErrorMessage = string.IsNullOrWhiteSpace(resolved.Message) ? "Macro folder not resolved." : resolved.Message;
                    return result;
                }

                result.ResolvedDrawingPath = ResolveDrawingPath(result.ResolvedMacroPath);
                result.FileType = Path.GetExtension(result.ResolvedDrawingPath).TrimStart('.').ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(result.ResolvedDrawingPath) || !File.Exists(result.ResolvedDrawingPath))
                {
                    result.ErrorMessage = "Macro drawing file not found.";
                    return result;
                }

                odaPath = new OdaPathResolver().Resolve() ?? string.Empty;
                string dxfPath = result.ResolvedDrawingPath;
                if (!string.Equals(Path.GetExtension(dxfPath), ".dxf", StringComparison.OrdinalIgnoreCase))
                {
                    string warning;
                    string log;
                    string tempRoot = Path.Combine(GetCacheFolder("MacroSvgPreviewCache"), "convert-" + Guid.NewGuid().ToString("N"));
                    dxfPath = new OdaDxfConverter().ConvertToDxf(odaPath, result.ResolvedDrawingPath, tempRoot, out warning, out log);
                    if (!string.IsNullOrWhiteSpace(warning))
                    {
                        result.Warnings.Add(warning);
                    }
                }

                result.DxfPath = dxfPath ?? string.Empty;
                if (string.IsNullOrWhiteSpace(result.DxfPath) || !File.Exists(result.DxfPath))
                {
                    result.ErrorMessage = "DXF conversion failed or generated no file.";
                    return result;
                }

                DxfGeometryInfo dxfInfo = new DxfGeometryReader().Read(result.DxfPath);
                result.Warnings.AddRange(dxfInfo.Warnings);
                if (dxfInfo.InsertionBase != null && dxfInfo.InsertionBase.IsKnown)
                {
                    result.InsertionBaseX = dxfInfo.InsertionBase.X;
                    result.InsertionBaseY = dxfInfo.InsertionBase.Y;
                }

                ExternalBlockResolver externalResolver = new ExternalBlockResolver(applicationDataFolder, odaPath, GetCacheFolder("MacroSvgPreviewCache"), result.Warnings);
                parsed = ParseDxf(result.DxfPath, externalResolver);
                ExpandMainInserts(parsed, externalResolver, result.Warnings);

                entityCount = parsed.EntityCount;
                entityTypes = string.Join(", ", parsed.EntityTypes.Select(item => item.Key + ":" + item.Value));
                result.InsertCount = parsed.InsertCount;
                result.ExpandedInsertCount = parsed.ExpandedInsertCount;
                result.InternalBlockExpandedCount = parsed.InternalBlockExpandedCount;
                result.ExternalBlockResolvedCount = parsed.ExternalBlockResolvedCount;
                result.UnresolvedInsertCount = parsed.UnresolvedInsertCount;
                result.SkippedInsertNames = parsed.UnresolvedInsertNames.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                result.SkippedEntityTypes = parsed.SkippedTypes.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
                result.Warnings.AddRange(parsed.Warnings);

                RenderPlan plan = BuildRenderPlan(parsed.Rendered, result.Warnings);
                result.BoundingBox = plan.UsedBoundingBox;
                result.RenderedEntityCount = plan.EntitiesToRender.Count;
                if (!result.BoundingBox.IsKnown || result.RenderedEntityCount <= 0)
                {
                    result.ErrorMessage = result.RenderedEntityCount <= 0
                        ? "Macro SVG not generated because renderedEntityCount=0."
                        : "Macro SVG not generated because bounding box is unknown.";
                    return result;
                }

                result.Width = result.BoundingBox.Width;
                result.Height = result.BoundingBox.Height;
                string fragment = BuildSvgFragment(plan.EntitiesToRender, result.BoundingBox);
                result.RenderViewBox = "0 0 " + F(Math.Max(1, result.BoundingBox.Width)) + " " + F(Math.Max(1, result.BoundingBox.Height));
                string svg = BuildStandaloneSvg(fragment, result.BoundingBox);
                result.SvgFragment = fragment;
                result.SvgDataUrl = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
                result.SvgPath = ResolveSvgCachePath(result);
                File.WriteAllText(result.SvgPath, svg, Encoding.UTF8);
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ShortError(ex);
                result.Warnings.Add("Macro SVG preview failed: " + ShortError(ex));
            }
            finally
            {
                stopwatch.Stop();
                result.ElapsedMs = stopwatch.ElapsedMilliseconds;
                WriteLog(result, odaPath, entityCount, entityTypes, parsed);
            }

            return result;
        }

        private static string ResolveDrawingPath(string macroFolder)
        {
            if (string.IsNullOrWhiteSpace(macroFolder) || !Directory.Exists(macroFolder))
            {
                return string.Empty;
            }

            string drawingsFolder = Path.Combine(macroFolder, "Drawings");
            string root = Directory.Exists(drawingsFolder) ? drawingsFolder : macroFolder;
            return Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(IsDrawing)
                .OrderBy(ScoreDrawing)
                .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault() ?? string.Empty;
        }

        private static int ScoreDrawing(string path)
        {
            string extension = Path.GetExtension(path);
            if (string.Equals(extension, ".dxf", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase)) return 1;
            return 2;
        }

        private static bool IsDrawing(string path)
        {
            string extension = Path.GetExtension(path);
            return string.Equals(extension, ".dxf", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".ewg", StringComparison.OrdinalIgnoreCase);
        }

        private static DxfParseResult ParseDxf(string dxfPath, ExternalBlockResolver externalResolver)
        {
            DxfParseResult result = new DxfParseResult();
            string[] lines = File.ReadAllLines(dxfPath);
            string section = string.Empty;
            string currentBlockName = string.Empty;
            bool readingBlockHeader = false;
            string entityType = string.Empty;
            List<DxfPair> entityPairs = null;
            List<DxfEntity> entityTarget = null;

            for (int i = 0; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                string value = lines[i + 1].Trim();
                if (code == "0")
                {
                    if (!string.IsNullOrWhiteSpace(entityType))
                    {
                        AddEntity(result, entityType, entityPairs, entityTarget);
                        entityType = string.Empty;
                        entityPairs = null;
                        entityTarget = null;
                    }

                    if (string.Equals(value, "SECTION", StringComparison.OrdinalIgnoreCase))
                    {
                        section = ReadSectionName(lines, i + 2).ToUpperInvariant();
                        currentBlockName = string.Empty;
                        readingBlockHeader = false;
                        continue;
                    }

                    if (string.Equals(value, "ENDSEC", StringComparison.OrdinalIgnoreCase))
                    {
                        section = string.Empty;
                        currentBlockName = string.Empty;
                        readingBlockHeader = false;
                        continue;
                    }

                    if (string.Equals(section, "BLOCKS", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.Equals(value, "BLOCK", StringComparison.OrdinalIgnoreCase))
                        {
                            currentBlockName = string.Empty;
                            readingBlockHeader = true;
                            continue;
                        }

                        if (string.Equals(value, "ENDBLK", StringComparison.OrdinalIgnoreCase))
                        {
                            currentBlockName = string.Empty;
                            readingBlockHeader = false;
                            continue;
                        }

                        if (readingBlockHeader && !string.IsNullOrWhiteSpace(currentBlockName))
                        {
                            readingBlockHeader = false;
                        }

                        if (!readingBlockHeader && !string.IsNullOrWhiteSpace(currentBlockName) && !string.Equals(value, "SEQEND", StringComparison.OrdinalIgnoreCase))
                        {
                            entityType = value;
                            entityPairs = new List<DxfPair>();
                            entityTarget = result.GetBlockEntities(currentBlockName);
                        }

                        continue;
                    }

                    if (string.Equals(section, "ENTITIES", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(value, "SEQEND", StringComparison.OrdinalIgnoreCase))
                    {
                        entityType = value;
                        entityPairs = new List<DxfPair>();
                        entityTarget = result.Rendered;
                    }

                    continue;
                }

                if (string.Equals(section, "BLOCKS", StringComparison.OrdinalIgnoreCase) && readingBlockHeader)
                {
                    if (code == "2" && string.IsNullOrWhiteSpace(currentBlockName))
                    {
                        currentBlockName = Safe(value);
                        result.GetBlockEntities(currentBlockName);
                    }
                    continue;
                }

                if (entityPairs != null)
                {
                    entityPairs.Add(new DxfPair { Code = code, Value = value });
                }
            }

            if (!string.IsNullOrWhiteSpace(entityType))
            {
                AddEntity(result, entityType, entityPairs, entityTarget);
            }

            result.BlockCount = result.Blocks.Count;
            return result;
        }

        private static void AddEntity(DxfParseResult result, string type, List<DxfPair> pairs, List<DxfEntity> target)
        {
            string normalized = Safe(type).ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(normalized)) return;
            result.EntityCount++;
            result.EntityTypes[normalized] = result.EntityTypes.ContainsKey(normalized) ? result.EntityTypes[normalized] + 1 : 1;

            DxfEntity entity = null;
            if (normalized == "LINE")
            {
                entity = new DxfEntity { Type = normalized, X1 = ReadDouble(pairs, "10"), Y1 = ReadDouble(pairs, "20"), X2 = ReadDouble(pairs, "11"), Y2 = ReadDouble(pairs, "21") };
            }
            else if (normalized == "CIRCLE")
            {
                entity = new DxfEntity { Type = normalized, X1 = ReadDouble(pairs, "10"), Y1 = ReadDouble(pairs, "20"), Radius = Math.Abs(ReadDouble(pairs, "40")) };
            }
            else if (normalized == "ARC")
            {
                entity = new DxfEntity { Type = normalized, X1 = ReadDouble(pairs, "10"), Y1 = ReadDouble(pairs, "20"), Radius = Math.Abs(ReadDouble(pairs, "40")), StartAngle = ReadDouble(pairs, "50"), EndAngle = ReadDouble(pairs, "51") };
            }
            else if (normalized == "LWPOLYLINE" || normalized == "POLYLINE")
            {
                entity = ReadPolyline(pairs, normalized);
            }
            else if (normalized == "TEXT" || normalized == "ATTRIB" || normalized == "ATTDEF")
            {
                entity = new DxfEntity { Type = normalized, X1 = ReadDouble(pairs, "10"), Y1 = ReadDouble(pairs, "20"), Height = Math.Max(1, Math.Abs(ReadDouble(pairs, "40"))), Text = ReadString(pairs, "1") };
            }
            else if (normalized == "INSERT")
            {
                entity = new DxfEntity
                {
                    Type = normalized,
                    BlockName = ReadString(pairs, "2"),
                    X1 = ReadDouble(pairs, "10"),
                    Y1 = ReadDouble(pairs, "20"),
                    ScaleX = ReadOptionalDouble(pairs, "41", 1),
                    ScaleY = ReadOptionalDouble(pairs, "42", 1),
                    Rotation = ReadOptionalDouble(pairs, "50", 0)
                };
                result.InsertCount++;
                if (!string.IsNullOrWhiteSpace(entity.BlockName))
                {
                    result.InsertNames[entity.BlockName] = result.InsertNames.ContainsKey(entity.BlockName) ? result.InsertNames[entity.BlockName] + 1 : 1;
                }
            }

            if (entity == null || !entity.IsRenderableOrInsert)
            {
                result.SkippedTypes[normalized] = result.SkippedTypes.ContainsKey(normalized) ? result.SkippedTypes[normalized] + 1 : 1;
                return;
            }

            (target ?? result.Rendered).Add(entity);
        }

        private static void ExpandMainInserts(DxfParseResult result, ExternalBlockResolver externalResolver, List<string> warnings)
        {
            List<DxfEntity> expanded = new List<DxfEntity>();
            foreach (DxfEntity entity in result.Rendered)
            {
                if (!IsInsertEntity(entity))
                {
                    expanded.Add(entity);
                    continue;
                }

                List<DxfEntity> insertEntities = ExpandInsertEntity(entity, result, externalResolver, warnings, 0);
                if (insertEntities.Count > 0)
                {
                    expanded.AddRange(insertEntities);
                    result.ExpandedInsertCount++;
                }
                else
                {
                    result.UnresolvedInsertCount++;
                    if (!string.IsNullOrWhiteSpace(entity.BlockName))
                    {
                        result.UnresolvedInsertNames.Add(entity.BlockName);
                    }
                }
            }

            result.Rendered = expanded;
            if (result.InsertCount > 0 && result.ExpandedInsertCount == 0)
            {
                warnings.Add("Macro component symbols are referenced as INSERT blocks and were not expanded.");
            }
            else if (result.UnresolvedInsertCount > 0)
            {
                warnings.Add(result.UnresolvedInsertCount.ToString(CultureInfo.InvariantCulture) + " INSERT block(s) could not be expanded.");
            }
        }

        private static List<DxfEntity> ExpandInsertEntity(DxfEntity insert, DxfParseResult root, ExternalBlockResolver externalResolver, List<string> warnings, int depth)
        {
            List<DxfEntity> output = new List<DxfEntity>();
            if (insert == null || string.IsNullOrWhiteSpace(insert.BlockName) || depth > MaxInsertDepth)
            {
                return output;
            }

            List<DxfEntity> blockEntities;
            if (root.Blocks.TryGetValue(insert.BlockName, out blockEntities) && blockEntities != null && blockEntities.Count > 0)
            {
                root.InternalBlockExpandedCount++;
                foreach (DxfEntity blockEntity in blockEntities)
                {
                    if (IsInsertEntity(blockEntity))
                    {
                        DxfEntity nestedInsert = blockEntity.Transform(insert.ScaleX, insert.ScaleY, insert.Rotation, insert.X1, insert.Y1);
                        output.AddRange(ExpandInsertEntity(nestedInsert, root, externalResolver, warnings, depth + 1));
                    }
                    else if (blockEntity.IsRenderable)
                    {
                        output.Add(blockEntity.Transform(insert.ScaleX, insert.ScaleY, insert.Rotation, insert.X1, insert.Y1));
                    }
                }
                return output;
            }

            List<DxfEntity> external = externalResolver == null ? new List<DxfEntity>() : externalResolver.Resolve(insert.BlockName);
            if (external.Count > 0)
            {
                root.ExternalBlockResolvedCount++;
                foreach (DxfEntity entity in external)
                {
                    if (entity.IsRenderable)
                    {
                        output.Add(entity.Transform(insert.ScaleX, insert.ScaleY, insert.Rotation, insert.X1, insert.Y1));
                    }
                }
            }

            return output;
        }

        private static bool IsInsertEntity(DxfEntity entity)
        {
            return entity != null && string.Equals(entity.Type, "INSERT", StringComparison.OrdinalIgnoreCase);
        }

        private static DxfEntity ReadPolyline(List<DxfPair> pairs, string type)
        {
            DxfEntity entity = new DxfEntity { Type = type, Points = new List<DxfPoint>() };
            double? x = null;
            foreach (DxfPair pair in pairs ?? new List<DxfPair>())
            {
                if (pair.Code == "10") x = ParseDouble(pair.Value);
                else if (pair.Code == "20" && x.HasValue)
                {
                    entity.Points.Add(new DxfPoint { X = x.Value, Y = ParseDouble(pair.Value) });
                    x = null;
                }
                else if (pair.Code == "70")
                {
                    entity.Closed = ((int)ParseDouble(pair.Value) & 1) == 1;
                }
            }

            return entity.Points.Count >= 2 ? entity : null;
        }

        private static RenderPlan BuildRenderPlan(List<DxfEntity> entities, List<string> warnings)
        {
            List<DxfEntity> graphic = (entities ?? new List<DxfEntity>()).Where(e => IsGraphicEntity(e.Type)).ToList();
            List<DxfEntity> text = (entities ?? new List<DxfEntity>()).Where(e => IsTextEntity(e.Type)).ToList();
            BoundingBoxInfo graphicBox = BuildBoundingBox(graphic, "macro DXF graphic entities");
            List<DxfEntity> textToRender = new List<DxfEntity>();
            foreach (DxfEntity entity in text)
            {
                if (!IncludeTextInCompactPreview || (graphicBox.IsKnown && !IsNearBox(entity, graphicBox)))
                {
                    continue;
                }

                textToRender.Add(entity);
            }

            BoundingBoxInfo usedBox = graphicBox.IsKnown ? graphicBox : BuildBoundingBox(textToRender, "macro DXF text entities");
            List<DxfEntity> render = new List<DxfEntity>();
            render.AddRange(graphic);
            render.AddRange(textToRender);
            if (text.Count > textToRender.Count)
            {
                warnings.Add("Text/attributes outside compact preview were ignored.");
            }

            return new RenderPlan { UsedBoundingBox = usedBox, EntitiesToRender = render };
        }

        private static string BuildSvgFragment(List<DxfEntity> entities, BoundingBoxInfo box)
        {
            StringBuilder svg = new StringBuilder();
            svg.Append("<g class=\"macro-drawing\" stroke=\"#111827\" stroke-width=\"1.6\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\" vector-effect=\"non-scaling-stroke\">");
            foreach (DxfEntity entity in entities)
            {
                AppendEntity(svg, entity, box);
            }
            svg.Append("</g>");
            return svg.ToString();
        }

        private static string BuildStandaloneSvg(string fragment, BoundingBoxInfo box)
        {
            double padding = Math.Max(2, Math.Max(box.Width, box.Height) * 0.1);
            double width = Math.Max(1, box.Width + padding * 2);
            double height = Math.Max(1, box.Height + padding * 2);
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100%\" height=\"100%\" viewBox=\"0 0 "
                + F(width) + " " + F(height) + "\" preserveAspectRatio=\"xMidYMid meet\"><rect x=\"0\" y=\"0\" width=\"" + F(width)
                + "\" height=\"" + F(height) + "\" fill=\"white\"/><g transform=\"translate(" + F(padding) + " " + F(padding) + ")\">" + fragment + "</g></svg>";
        }

        private static void AppendEntity(StringBuilder svg, DxfEntity entity, BoundingBoxInfo box)
        {
            if (entity.Type == "LINE")
            {
                svg.Append("<line x1=\"").Append(F(ToSvgX(entity.X1, box))).Append("\" y1=\"").Append(F(ToSvgY(entity.Y1, box)))
                    .Append("\" x2=\"").Append(F(ToSvgX(entity.X2, box))).Append("\" y2=\"").Append(F(ToSvgY(entity.Y2, box))).Append("\"/>");
            }
            else if (entity.Type == "CIRCLE")
            {
                svg.Append("<circle cx=\"").Append(F(ToSvgX(entity.X1, box))).Append("\" cy=\"").Append(F(ToSvgY(entity.Y1, box)))
                    .Append("\" r=\"").Append(F(entity.Radius)).Append("\"/>");
            }
            else if (entity.Type == "ARC")
            {
                AppendArc(svg, entity, box);
            }
            else if (entity.Type == "LWPOLYLINE" || entity.Type == "POLYLINE")
            {
                string points = string.Join(" ", entity.Points.Select(p => F(ToSvgX(p.X, box)) + "," + F(ToSvgY(p.Y, box))));
                svg.Append(entity.Closed ? "<polygon points=\"" : "<polyline points=\"").Append(points).Append("\"/>");
            }
            else if (IsTextEntity(entity.Type) && !string.IsNullOrWhiteSpace(entity.Text))
            {
                svg.Append("<text x=\"").Append(F(ToSvgX(entity.X1, box))).Append("\" y=\"").Append(F(ToSvgY(entity.Y1, box)))
                    .Append("\" fill=\"#334155\" stroke=\"none\" font-family=\"Arial, sans-serif\" font-size=\"").Append(F(Math.Max(4, entity.Height))).Append("\">")
                    .Append(Xml(entity.Text)).Append("</text>");
            }
        }

        private static void AppendArc(StringBuilder svg, DxfEntity entity, BoundingBoxInfo box)
        {
            double start = entity.StartAngle * Math.PI / 180.0;
            double end = entity.EndAngle * Math.PI / 180.0;
            double x1 = entity.X1 + entity.Radius * Math.Cos(start);
            double y1 = entity.Y1 + entity.Radius * Math.Sin(start);
            double x2 = entity.X1 + entity.Radius * Math.Cos(end);
            double y2 = entity.Y1 + entity.Radius * Math.Sin(end);
            double delta = entity.EndAngle - entity.StartAngle;
            if (delta < 0) delta += 360;
            svg.Append("<path d=\"M ").Append(F(ToSvgX(x1, box))).Append(" ").Append(F(ToSvgY(y1, box)))
                .Append(" A ").Append(F(entity.Radius)).Append(" ").Append(F(entity.Radius)).Append(" 0 ")
                .Append(delta > 180 ? "1" : "0").Append(" 1 ").Append(F(ToSvgX(x2, box))).Append(" ").Append(F(ToSvgY(y2, box))).Append("\"/>");
        }

        private static BoundingBoxInfo BuildBoundingBox(List<DxfEntity> entities, string source)
        {
            double minX = double.PositiveInfinity;
            double minY = double.PositiveInfinity;
            double maxX = double.NegativeInfinity;
            double maxY = double.NegativeInfinity;
            foreach (DxfEntity entity in entities ?? new List<DxfEntity>())
            {
                entity.ExpandBounds(ref minX, ref minY, ref maxX, ref maxY);
            }

            bool known = minX < maxX && minY < maxY && !double.IsInfinity(minX) && !double.IsInfinity(maxX);
            return new BoundingBoxInfo { MinX = known ? minX : 0, MinY = known ? minY : 0, MaxX = known ? maxX : 0, MaxY = known ? maxY : 0, Source = source, IsKnown = known };
        }

        private static bool IsNearBox(DxfEntity entity, BoundingBoxInfo box)
        {
            double tolerance = Math.Max(box.Width, box.Height) * 0.2;
            return entity.X1 >= box.MinX - tolerance && entity.X1 <= box.MaxX + tolerance && entity.Y1 >= box.MinY - tolerance && entity.Y1 <= box.MaxY + tolerance;
        }

        private static bool IsGraphicEntity(string type)
        {
            return string.Equals(type, "LINE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "ARC", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "CIRCLE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "LWPOLYLINE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "POLYLINE", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTextEntity(string type)
        {
            return string.Equals(type, "TEXT", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "ATTRIB", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "ATTDEF", StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveSvgCachePath(MacroSvgPreviewResult result)
        {
            string folder = GetCacheFolder("MacroSvgPreviewCache");
            string token = PreviewVersion + "_" + result.MacroId.ToString(CultureInfo.InvariantCulture) + "_" + Safe(result.ResolvedDrawingPath);
            if (File.Exists(result.ResolvedDrawingPath))
            {
                FileInfo info = new FileInfo(result.ResolvedDrawingPath);
                token += "_" + info.Length.ToString(CultureInfo.InvariantCulture) + "_" + info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);
            }
            token += "_insert_" + result.ExpandedInsertCount.ToString(CultureInfo.InvariantCulture) + "_external_" + result.ExternalBlockResolvedCount.ToString(CultureInfo.InvariantCulture);

            return Path.Combine(folder, "macro_" + result.MacroId.ToString(CultureInfo.InvariantCulture) + "_" + ShortHash(token) + ".svg");
        }

        private static string GetCacheFolder(string name)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API", name);
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static void WriteLog(MacroSvgPreviewResult result, string odaPath, int entityCount, string entityTypes, DxfParseResult parsed)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "macro-svg-preview.log");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----");
                sb.AppendLine("macroId=" + result.MacroId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("macroName=" + Safe(result.MacroName));
                sb.AppendLine("success=" + result.Success.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("resolvedMacroPath=" + Safe(result.ResolvedMacroPath));
                sb.AppendLine("resolvedDrawingPath=" + Safe(result.ResolvedDrawingPath));
                sb.AppendLine("fileType=" + Safe(result.FileType));
                sb.AppendLine("drawingFound=" + File.Exists(result.ResolvedDrawingPath).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("odaPath=" + Safe(odaPath));
                sb.AppendLine("dxfPath=" + Safe(result.DxfPath));
                sb.AppendLine("entityCount=" + entityCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("entityTypes=" + Safe(entityTypes));
                if (parsed != null)
                {
                    sb.AppendLine("blockCount=" + parsed.BlockCount.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("insertCount=" + parsed.InsertCount.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("insertNames=" + string.Join(", ", parsed.InsertNames.Select(kv => kv.Key + ":" + kv.Value)));
                    sb.AppendLine("expandedInsertCount=" + parsed.ExpandedInsertCount.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("internalBlockExpandedCount=" + parsed.InternalBlockExpandedCount.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("externalBlockResolvedCount=" + parsed.ExternalBlockResolvedCount.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("unresolvedInsertCount=" + parsed.UnresolvedInsertCount.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("unresolvedInsertNames=" + string.Join(", ", parsed.UnresolvedInsertNames));
                    sb.AppendLine("externalBlockTests=" + string.Join(" | ", parsed.ExternalBlockTests));
                }
                sb.AppendLine("boundingBox=" + FormatBox(result.BoundingBox));
                sb.AppendLine("renderViewBox=" + Safe(result.RenderViewBox));
                sb.AppendLine("insertionBase=" + F(result.InsertionBaseX) + "," + F(result.InsertionBaseY));
                sb.AppendLine("svgGenerated=" + (!string.IsNullOrWhiteSpace(result.SvgFragment)).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("svgPath=" + Safe(result.SvgPath));
                sb.AppendLine("renderedEntityCount=" + result.RenderedEntityCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("skippedEntityTypes=" + string.Join(", ", result.SkippedEntityTypes ?? new List<string>()));
                sb.AppendLine("skippedInsertNames=" + string.Join(", ", result.SkippedInsertNames ?? new List<string>()));
                sb.AppendLine("warnings=" + string.Join(" | ", result.Warnings ?? new List<string>()));
                sb.AppendLine("elapsedMs=" + result.ElapsedMs.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("errorMessage=" + Safe(result.ErrorMessage));
                File.AppendAllText(path, sb.ToString());
            }
            catch
            {
            }
        }

        private static string ReadSectionName(string[] lines, int start)
        {
            for (int i = start; i < lines.Length - 1; i += 2)
            {
                if (lines[i].Trim() == "0") return string.Empty;
                if (lines[i].Trim() == "2") return lines[i + 1].Trim();
            }

            return string.Empty;
        }

        private static double ReadDouble(List<DxfPair> pairs, string code)
        {
            DxfPair pair = (pairs ?? new List<DxfPair>()).FirstOrDefault(p => p.Code == code);
            return pair == null ? 0 : ParseDouble(pair.Value);
        }

        private static double ReadOptionalDouble(List<DxfPair> pairs, string code, double fallback)
        {
            DxfPair pair = (pairs ?? new List<DxfPair>()).FirstOrDefault(p => p.Code == code);
            return pair == null ? fallback : ParseDouble(pair.Value);
        }

        private static string ReadString(List<DxfPair> pairs, string code)
        {
            DxfPair pair = (pairs ?? new List<DxfPair>()).FirstOrDefault(p => p.Code == code);
            return pair == null ? string.Empty : Safe(pair.Value);
        }

        private static double ParseDouble(string value)
        {
            double parsed;
            return double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed) ? parsed : 0;
        }

        private static double ToSvgX(double x, BoundingBoxInfo box)
        {
            return x - box.MinX;
        }

        private static double ToSvgY(double y, BoundingBoxInfo box)
        {
            return box.MaxY - y;
        }

        private static string FormatBox(BoundingBoxInfo box)
        {
            return box == null || !box.IsKnown ? "unknown" : F(box.MinX) + "," + F(box.MinY) + " - " + F(box.MaxX) + "," + F(box.MaxY);
        }

        private static string ShortHash(string value)
        {
            using (SHA1 sha1 = SHA1.Create())
            {
                return BitConverter.ToString(sha1.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty))).Replace("-", string.Empty).Substring(0, 12).ToLowerInvariant();
            }
        }

        private static string ShortError(Exception ex)
        {
            return ex == null ? string.Empty : ex.GetType().Name + ": " + ex.Message;
        }

        private static string Safe(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Xml(string value)
        {
            return Safe(value).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
        }

        private class ExternalBlockResolver
        {
            private readonly string _applicationDataFolder;
            private readonly string _odaPath;
            private readonly string _cacheRoot;
            private readonly List<string> _warnings;
            private readonly Dictionary<string, List<DxfEntity>> _cache;
            private readonly Dictionary<string, bool> _inProgress;

            public ExternalBlockResolver(string applicationDataFolder, string odaPath, string cacheRoot, List<string> warnings)
            {
                _applicationDataFolder = Safe(applicationDataFolder);
                _odaPath = Safe(odaPath);
                _cacheRoot = Safe(cacheRoot);
                _warnings = warnings ?? new List<string>();
                _cache = new Dictionary<string, List<DxfEntity>>(StringComparer.OrdinalIgnoreCase);
                _inProgress = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            }

            public List<DxfEntity> Resolve(string blockName)
            {
                blockName = Safe(blockName);
                if (string.IsNullOrWhiteSpace(blockName)) return new List<DxfEntity>();
                List<DxfEntity> cached;
                if (_cache.TryGetValue(blockName, out cached)) return cached;
                if (_inProgress.ContainsKey(blockName)) return new List<DxfEntity>();
                _inProgress[blockName] = true;

                try
                {
                    string drawing = ResolveExternalDrawing(blockName);
                    if (string.IsNullOrWhiteSpace(drawing) || !File.Exists(drawing))
                    {
                        _cache[blockName] = new List<DxfEntity>();
                        return _cache[blockName];
                    }

                    string dxf = drawing;
                    if (!string.Equals(Path.GetExtension(dxf), ".dxf", StringComparison.OrdinalIgnoreCase))
                    {
                        string warning;
                        string log;
                        string tempRoot = Path.Combine(_cacheRoot, "external-" + SafeFileName(blockName) + "-" + Guid.NewGuid().ToString("N"));
                        dxf = new OdaDxfConverter().ConvertToDxf(_odaPath, drawing, tempRoot, out warning, out log);
                        if (!string.IsNullOrWhiteSpace(warning)) _warnings.Add("External block " + blockName + ": " + warning);
                    }

                    if (string.IsNullOrWhiteSpace(dxf) || !File.Exists(dxf))
                    {
                        _cache[blockName] = new List<DxfEntity>();
                        return _cache[blockName];
                    }

                    DxfGeometryInfo dxfInfo = new DxfGeometryReader().Read(dxf);
                    DxfParseResult parsed = ParseDxf(dxf, this);
                    ExpandMainInserts(parsed, this, _warnings);
                    RenderPlan plan = BuildRenderPlan(parsed.Rendered, _warnings);
                    List<DxfEntity> entities = plan.EntitiesToRender;
                    if (dxfInfo.InsertionBase != null && dxfInfo.InsertionBase.IsKnown)
                    {
                        entities = entities.Select(e => e.Transform(1, 1, 0, -dxfInfo.InsertionBase.X, -dxfInfo.InsertionBase.Y)).ToList();
                    }
                    _cache[blockName] = entities;
                    return _cache[blockName];
                }
                catch (Exception ex)
                {
                    _warnings.Add("External block " + blockName + " could not be rendered: " + ShortError(ex));
                    _cache[blockName] = new List<DxfEntity>();
                    return _cache[blockName];
                }
                finally
                {
                    _inProgress.Remove(blockName);
                }
            }

            private string ResolveExternalDrawing(string blockName)
            {
                if (string.IsNullOrWhiteSpace(_applicationDataFolder)) return string.Empty;
                string blockFolder = Path.Combine(_applicationDataFolder, "Block");
                string clean = Path.GetFileNameWithoutExtension(blockName);
                List<string> candidates = new List<string>
                {
                    Path.Combine(blockFolder, blockName),
                    Path.Combine(blockFolder, clean + ".dwg"),
                    Path.Combine(blockFolder, clean + ".DWG"),
                    Path.Combine(blockFolder, clean + ".ewg"),
                    Path.Combine(blockFolder, clean + ".EWG"),
                    Path.Combine(blockFolder, clean + ".dxf"),
                    Path.Combine(blockFolder, clean + ".DXF")
                };

                return candidates.Distinct(StringComparer.OrdinalIgnoreCase).FirstOrDefault(File.Exists) ?? string.Empty;
            }
        }

        private class DxfParseResult
        {
            public int EntityCount { get; set; }
            public int BlockCount { get; set; }
            public int InsertCount { get; set; }
            public int ExpandedInsertCount { get; set; }
            public int InternalBlockExpandedCount { get; set; }
            public int ExternalBlockResolvedCount { get; set; }
            public int UnresolvedInsertCount { get; set; }
            public Dictionary<string, int> EntityTypes { get; set; }
            public Dictionary<string, int> InsertNames { get; set; }
            public Dictionary<string, int> SkippedTypes { get; set; }
            public Dictionary<string, List<DxfEntity>> Blocks { get; set; }
            public List<string> UnresolvedInsertNames { get; set; }
            public List<string> ExternalBlockTests { get; set; }
            public List<DxfEntity> Rendered { get; set; }
            public List<string> Warnings { get; set; }

            public DxfParseResult()
            {
                EntityTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                InsertNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                SkippedTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                Blocks = new Dictionary<string, List<DxfEntity>>(StringComparer.OrdinalIgnoreCase);
                UnresolvedInsertNames = new List<string>();
                ExternalBlockTests = new List<string>();
                Rendered = new List<DxfEntity>();
                Warnings = new List<string>();
            }

            public List<DxfEntity> GetBlockEntities(string name)
            {
                name = Safe(name);
                List<DxfEntity> entities;
                if (!Blocks.TryGetValue(name, out entities))
                {
                    entities = new List<DxfEntity>();
                    Blocks[name] = entities;
                }
                return entities;
            }
        }

        private class RenderPlan
        {
            public BoundingBoxInfo UsedBoundingBox { get; set; }
            public List<DxfEntity> EntitiesToRender { get; set; }

            public RenderPlan()
            {
                UsedBoundingBox = new BoundingBoxInfo();
                EntitiesToRender = new List<DxfEntity>();
            }
        }

        private class DxfPair
        {
            public string Code { get; set; }
            public string Value { get; set; }
        }

        private class DxfPoint
        {
            public double X { get; set; }
            public double Y { get; set; }

            public DxfPoint Transform(double scaleX, double scaleY, double rotationDegrees, double translateX, double translateY)
            {
                double sx = X * scaleX;
                double sy = Y * scaleY;
                double rad = rotationDegrees * Math.PI / 180.0;
                double cos = Math.Cos(rad);
                double sin = Math.Sin(rad);
                return new DxfPoint
                {
                    X = sx * cos - sy * sin + translateX,
                    Y = sx * sin + sy * cos + translateY
                };
            }
        }

        private class DxfEntity
        {
            public string Type { get; set; }
            public string BlockName { get; set; }
            public double X1 { get; set; }
            public double Y1 { get; set; }
            public double X2 { get; set; }
            public double Y2 { get; set; }
            public double Radius { get; set; }
            public double StartAngle { get; set; }
            public double EndAngle { get; set; }
            public double Height { get; set; }
            public double ScaleX { get; set; }
            public double ScaleY { get; set; }
            public double Rotation { get; set; }
            public string Text { get; set; }
            public bool Closed { get; set; }
            public List<DxfPoint> Points { get; set; }

            public DxfEntity()
            {
                ScaleX = 1;
                ScaleY = 1;
            }

            public bool IsRenderable
            {
                get
                {
                    if (Type == "INSERT") return false;
                    if (Type == "CIRCLE" || Type == "ARC") return Radius > 0;
                    if (Type == "LWPOLYLINE" || Type == "POLYLINE") return Points != null && Points.Count >= 2;
                    return true;
                }
            }

            public bool IsRenderableOrInsert
            {
                get { return Type == "INSERT" || IsRenderable; }
            }

            public DxfEntity Transform(double scaleX, double scaleY, double rotationDegrees, double translateX, double translateY)
            {
                DxfEntity clone = new DxfEntity
                {
                    Type = Type,
                    BlockName = BlockName,
                    Radius = Radius * Math.Max(Math.Abs(scaleX), Math.Abs(scaleY)),
                    StartAngle = StartAngle + rotationDegrees,
                    EndAngle = EndAngle + rotationDegrees,
                    Height = Height * Math.Max(Math.Abs(scaleX), Math.Abs(scaleY)),
                    Text = Text,
                    Closed = Closed,
                    ScaleX = ScaleX * scaleX,
                    ScaleY = ScaleY * scaleY,
                    Rotation = Rotation + rotationDegrees
                };

                DxfPoint p1 = new DxfPoint { X = X1, Y = Y1 }.Transform(scaleX, scaleY, rotationDegrees, translateX, translateY);
                DxfPoint p2 = new DxfPoint { X = X2, Y = Y2 }.Transform(scaleX, scaleY, rotationDegrees, translateX, translateY);
                clone.X1 = p1.X;
                clone.Y1 = p1.Y;
                clone.X2 = p2.X;
                clone.Y2 = p2.Y;
                if (Points != null)
                {
                    clone.Points = Points.Select(p => p.Transform(scaleX, scaleY, rotationDegrees, translateX, translateY)).ToList();
                }

                return clone;
            }

            public void ExpandBounds(ref double minX, ref double minY, ref double maxX, ref double maxY)
            {
                if (Type == "CIRCLE" || Type == "ARC")
                {
                    Include(ref minX, ref minY, ref maxX, ref maxY, X1 - Radius, Y1 - Radius);
                    Include(ref minX, ref minY, ref maxX, ref maxY, X1 + Radius, Y1 + Radius);
                    return;
                }

                if ((Type == "LWPOLYLINE" || Type == "POLYLINE") && Points != null)
                {
                    foreach (DxfPoint point in Points) Include(ref minX, ref minY, ref maxX, ref maxY, point.X, point.Y);
                    return;
                }

                Include(ref minX, ref minY, ref maxX, ref maxY, X1, Y1);
                Include(ref minX, ref minY, ref maxX, ref maxY, X2, Y2);
            }

            private static void Include(ref double minX, ref double minY, ref double maxX, ref double maxY, double x, double y)
            {
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        private static string SafeFileName(string value)
        {
            string safe = Safe(value);
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                safe = safe.Replace(c, '_');
            }
            return string.IsNullOrWhiteSpace(safe) ? "block" : safe;
        }
    }
}
