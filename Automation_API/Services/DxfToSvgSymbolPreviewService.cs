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
    public class DxfToSvgSymbolPreviewService
    {
        private const string PreviewVersion = "v5";
        private const string LogFileName = "symbol-preview-render.log";
        private const int MaxInsertDepth = 8;
        private readonly SymbolPreviewDiagnosticService diagnosticService;

        public DxfToSvgSymbolPreviewService()
        {
            diagnosticService = new SymbolPreviewDiagnosticService();
        }

        public SymbolPreviewResult GenerateSymbolPreview(string symbolCode)
        {
            Stopwatch totalWatch = Stopwatch.StartNew();
            SymbolPreviewResult result = new SymbolPreviewResult();
            bool cacheHit = false;
            BoundingBoxInfo originalBoundingBox = new BoundingBoxInfo();
            BoundingBoxInfo renderedBoundingBox = new BoundingBoxInfo();
            SvgBuildMetrics svgMetrics = new SvgBuildMetrics();
            DxfParseResult parseMetrics = new DxfParseResult();

            try
            {
                result.SymbolCode = CleanSymbolCode(symbolCode);
                if (string.IsNullOrWhiteSpace(result.SymbolCode))
                {
                    result.ErrorMessage = "symbolCode was not provided.";
                    return result;
                }

                SymbolPreviewDiagnosticResult diagnostic = diagnosticService.DiagnoseSymbolPreview(result.SymbolCode);
                ApplyDiagnostic(result, diagnostic);
                originalBoundingBox = CloneBoundingBox(result.BoundingBox);
                if (!diagnostic.DwgExists || !diagnostic.OdaAvailable || !diagnostic.ConversionSuccess || !diagnostic.DxfExists)
                {
                    result.ErrorMessage = FirstNonEmpty(diagnostic.ErrorMessage, "Preview pipeline failed before DXF rendering.");
                    return result;
                }

                string svgPath = ResolveCachePath(result.SymbolCode, diagnostic);
                result.SvgPath = svgPath;
                if (File.Exists(svgPath))
                {
                    cacheHit = true;
                    DxfParseResult cachedParse = ParseDxf(diagnostic.DxfOutputPath);
                    if (cachedParse.UsefulGeometryEntityCount == 0)
                    {
                        cachedParse = ParseDxf(diagnostic.DxfOutputPath, false);
                        cachedParse.FallbackToFullPreview = true;
                        cachedParse.Warnings.Add("Clean preview fallback: useful geometry was empty");
                    }
                    parseMetrics = cachedParse;
                    result.Success = true;
                    result.SvgDataUrl = BuildDataUrl(File.ReadAllText(svgPath, Encoding.UTF8));
                    result.WebViewUrl = svgPath;
                    result.EntityCount = cachedParse.EntityCount;
                    result.RenderedEntityCount = cachedParse.Rendered.Count;
                    result.SkippedEntityCount = cachedParse.SkippedCount;
                    result.SkippedEntityTypes = cachedParse.SkippedTypes.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
                    result.RenderedEntityTypes = cachedParse.Rendered
                        .Select(e => e.Type)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(e => e, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    result.Warnings.AddRange(cachedParse.Warnings);
                    renderedBoundingBox = CalculateRenderedBoundingBox(cachedParse.Rendered, result.Warnings);
                    result.BoundingBox = renderedBoundingBox;
                    svgMetrics = BuildMetrics(renderedBoundingBox);
                    return result;
                }

                DxfParseResult parsed = ParseDxf(diagnostic.DxfOutputPath);
                if (parsed.UsefulGeometryEntityCount == 0)
                {
                    parsed = ParseDxf(diagnostic.DxfOutputPath, false);
                    parsed.FallbackToFullPreview = true;
                    parsed.Warnings.Add("Clean preview fallback: useful geometry was empty");
                }
                parseMetrics = parsed;
                result.EntityCount = parsed.EntityCount;
                result.RenderedEntityCount = parsed.Rendered.Count;
                result.SkippedEntityCount = parsed.SkippedCount;
                result.SkippedEntityTypes = parsed.SkippedTypes.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
                result.RenderedEntityTypes = parsed.Rendered
                    .Select(e => e.Type)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(e => e, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                result.Warnings.AddRange(parsed.Warnings);

                BoundingBoxInfo renderBox = CalculateRenderedBoundingBox(parsed.Rendered, result.Warnings);
                renderedBoundingBox = renderBox;
                result.BoundingBox = renderBox;

                if (!renderBox.IsKnown || parsed.Rendered.Count == 0)
                {
                    result.ErrorMessage = !renderBox.IsKnown
                        ? "DXF parser did not find a valid bounding box."
                        : "DXF parser did not find renderable entities.";
                    return result;
                }

                SvgBuildResult svgBuild = BuildSvg(parsed.Rendered, renderBox);
                svgMetrics = svgBuild.Metrics;
                Directory.CreateDirectory(Path.GetDirectoryName(svgPath));
                File.WriteAllText(svgPath, svgBuild.Svg, Encoding.UTF8);
                result.SvgDataUrl = BuildDataUrl(svgBuild.Svg);
                result.WebViewUrl = svgPath;
                result.Success = File.Exists(svgPath);
                if (!result.Success)
                {
                    result.ErrorMessage = "SVG file was not written.";
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                result.Warnings.Add("SVG preview generation failed: " + ex.Message);
            }
            finally
            {
                totalWatch.Stop();
                WriteLog(result, cacheHit, totalWatch.ElapsedMilliseconds, originalBoundingBox, renderedBoundingBox, svgMetrics, parseMetrics);
            }

            return result;
        }

        private static void ApplyDiagnostic(SymbolPreviewResult result, SymbolPreviewDiagnosticResult diagnostic)
        {
            if (diagnostic == null)
            {
                result.ErrorMessage = "Preview diagnostic returned no data.";
                return;
            }

            result.DwgPath = diagnostic.ExpectedDwgPath;
            result.SelectedDwgPath = string.IsNullOrWhiteSpace(diagnostic.SelectedDwgPath) ? diagnostic.ExpectedDwgPath : diagnostic.SelectedDwgPath;
            result.SelectedOdaPath = string.IsNullOrWhiteSpace(diagnostic.SelectedOdaPath) ? diagnostic.OdaExecutablePath : diagnostic.SelectedOdaPath;
            result.DxfPath = diagnostic.DxfOutputPath;
            result.BoundingBox = diagnostic.BoundingBox ?? new BoundingBoxInfo();
            result.EntityCount = diagnostic.EntityCount;
            result.Warnings.AddRange(diagnostic.Warnings);
        }

        private static DxfParseResult ParseDxf(string dxfPath, bool cleanPreviewMode = true)
        {
            DxfParseResult result = new DxfParseResult { CleanPreviewMode = cleanPreviewMode };
            string[] lines = File.ReadAllLines(dxfPath);
            string section = string.Empty;
            string entityType = string.Empty;
            List<DxfPair> entityPairs = null;
            DxfBlockDefinition currentBlock = null;

            Action finalizeEntity = () =>
            {
                if (string.IsNullOrWhiteSpace(entityType))
                {
                    return;
                }

                string normalized = (entityType ?? string.Empty).Trim().ToUpperInvariant();
                if (string.Equals(section, "BLOCKS", StringComparison.OrdinalIgnoreCase))
                {
                    if (normalized == "BLOCK")
                    {
                        string blockName = ReadString(entityPairs, "2");
                        if (!string.IsNullOrWhiteSpace(blockName))
                        {
                            currentBlock = new DxfBlockDefinition
                            {
                                Name = blockName,
                                BaseX = ReadDouble(entityPairs, "10"),
                                BaseY = ReadDouble(entityPairs, "20")
                            };
                            result.Blocks[blockName] = currentBlock;
                        }
                    }
                    else if (normalized == "ENDBLK")
                    {
                        currentBlock = null;
                    }
                    else if (currentBlock != null)
                    {
                        currentBlock.Entities.Add(new DxfRawEntity
                        {
                            Type = normalized,
                            Pairs = entityPairs == null ? new List<DxfPair>() : new List<DxfPair>(entityPairs)
                        });
                    }
                }
                else if (string.Equals(section, "ENTITIES", StringComparison.OrdinalIgnoreCase))
                {
                    AddEntity(result, normalized, entityPairs, DxfTransform.Identity(), true, 0, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                }
            };

            for (int i = 0; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                string value = lines[i + 1].Trim();

                if (code == "0")
                {
                    finalizeEntity();
                    entityType = string.Empty;
                    entityPairs = null;

                    if (string.Equals(value, "SECTION", StringComparison.OrdinalIgnoreCase))
                    {
                        section = ReadSectionName(lines, i + 2);
                        continue;
                    }

                    if (string.Equals(value, "ENDSEC", StringComparison.OrdinalIgnoreCase))
                    {
                        section = string.Empty;
                        currentBlock = null;
                        continue;
                    }

                    if (string.Equals(value, "SEQEND", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (string.Equals(section, "BLOCKS", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(section, "ENTITIES", StringComparison.OrdinalIgnoreCase))
                    {
                        entityType = value;
                        entityPairs = new List<DxfPair>();
                    }
                    continue;
                }

                if (entityPairs != null)
                {
                    entityPairs.Add(new DxfPair { Code = code, Value = value });
                }
            }

            finalizeEntity();
            result.BlockCount = result.Blocks.Count;

            return result;
        }

        private static void AddEntity(DxfParseResult result, string type, List<DxfPair> pairs, DxfTransform transform, bool countEntity, int depth, HashSet<string> insertStack)
        {
            string normalized = (type ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            if (countEntity)
            {
                result.EntityCount++;
            }

            DxfEntity entity = null;

            if (normalized == "LINE")
            {
                DxfPoint p1 = transform.Transform(ReadDouble(pairs, "10"), ReadDouble(pairs, "20"));
                DxfPoint p2 = transform.Transform(ReadDouble(pairs, "11"), ReadDouble(pairs, "21"));
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = p1.X,
                    Y1 = p1.Y,
                    X2 = p2.X,
                    Y2 = p2.Y
                };
            }
            else if (normalized == "CIRCLE")
            {
                DxfPoint center = transform.Transform(ReadDouble(pairs, "10"), ReadDouble(pairs, "20"));
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = center.X,
                    Y1 = center.Y,
                    Radius = Math.Abs(ReadDouble(pairs, "40")) * transform.AverageScale
                };
            }
            else if (normalized == "ARC")
            {
                DxfPoint center = transform.Transform(ReadDouble(pairs, "10"), ReadDouble(pairs, "20"));
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = center.X,
                    Y1 = center.Y,
                    Radius = Math.Abs(ReadDouble(pairs, "40")) * transform.AverageScale,
                    StartAngle = transform.TransformAngle(ReadDouble(pairs, "50")),
                    EndAngle = transform.TransformAngle(ReadDouble(pairs, "51"))
                };
            }
            else if (normalized == "TEXT" || normalized == "ATTRIB" || normalized == "ATTDEF")
            {
                if (result.CleanPreviewMode)
                {
                    if (normalized == "TEXT")
                    {
                        result.TextEntitySkippedCount++;
                    }
                    else
                    {
                        result.AttributeEntitySkippedCount++;
                    }
                    AddSkipped(result, normalized);
                    return;
                }

                DxfPoint p = transform.Transform(ReadDouble(pairs, "10"), ReadDouble(pairs, "20"));
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = p.X,
                    Y1 = p.Y,
                    Height = Math.Max(1, Math.Abs(ReadDouble(pairs, "40")) * transform.AverageScale),
                    Text = ReadString(pairs, "1")
                };
            }
            else if (normalized == "LWPOLYLINE" || normalized == "POLYLINE")
            {
                entity = ReadLightweightPolyline(pairs, normalized);
                if (entity != null && entity.Points != null)
                {
                    entity.Points = entity.Points.Select(p => transform.Transform(p.X, p.Y)).ToList();
                }
            }
            else if (normalized == "INSERT")
            {
                ExpandInsert(result, pairs, transform, depth, insertStack);
                return;
            }

            if (entity == null || !entity.IsRenderable)
            {
                AddSkipped(result, normalized);
                return;
            }

            result.Rendered.Add(entity);
            if (IsUsefulGeometryEntity(entity.Type))
            {
                result.UsefulGeometryEntityCount++;
            }
        }

        private static void ExpandInsert(DxfParseResult result, List<DxfPair> pairs, DxfTransform parentTransform, int depth, HashSet<string> insertStack)
        {
            result.InsertCount++;
            if (depth >= MaxInsertDepth)
            {
                result.MaxInsertDepthReached = true;
                result.SkippedInsertCount++;
                string depthBlock = ReadString(pairs, "2");
                result.Warnings.Add("Max INSERT expansion depth reached: " + depthBlock);
                return;
            }

            string blockName = ReadString(pairs, "2");
            if (string.IsNullOrWhiteSpace(blockName))
            {
                result.SkippedInsertCount++;
                result.Warnings.Add("INSERT skipped because block name is empty.");
                return;
            }

            if (result.CleanPreviewMode && IsConnectorBlockName(blockName))
            {
                result.ConnectorInsertSkippedCount++;
                result.SkippedInsertCount++;
                AddSkipped(result, "CONNECTION_BLOCK:" + blockName);
                result.Warnings.Add("Skipped connector INSERT for clean symbol preview: " + blockName);
                return;
            }

            if (insertStack.Contains(blockName))
            {
                result.SkippedInsertCount++;
                result.Warnings.Add("Max INSERT expansion depth reached: " + blockName + " (cycle detected)");
                return;
            }

            DxfBlockDefinition block;
            if (!result.Blocks.TryGetValue(blockName, out block) || block == null)
            {
                result.MissingBlockReferenceCount++;
                result.SkippedInsertCount++;
                result.Warnings.Add("INSERT references missing block: " + blockName);
                return;
            }

            DxfTransform childTransform = CreateInsertTransform(parentTransform, pairs, block);
            insertStack.Add(blockName);
            int before = result.Rendered.Count;
            foreach (DxfRawEntity raw in block.Entities)
            {
                AddEntity(result, raw.Type, raw.Pairs, childTransform, true, depth + 1, insertStack);
            }
            insertStack.Remove(blockName);

            if (result.Rendered.Count > before)
            {
                result.ExpandedInsertCount++;
                result.Warnings.Add("Expanded INSERT: " + blockName);
            }
            else
            {
                result.SkippedInsertCount++;
            }
        }

        private static DxfTransform CreateInsertTransform(DxfTransform parentTransform, List<DxfPair> pairs, DxfBlockDefinition block)
        {
            double insertX = ReadDouble(pairs, "10");
            double insertY = ReadDouble(pairs, "20");
            double scaleX = ReadOptionalDouble(pairs, "41", 1.0);
            double scaleY = ReadOptionalDouble(pairs, "42", scaleX == 0 ? 1.0 : scaleX);
            double rotationRadians = ReadOptionalDouble(pairs, "50", 0.0) * Math.PI / 180.0;
            scaleX = scaleX == 0 ? 1.0 : scaleX;
            scaleY = scaleY == 0 ? 1.0 : scaleY;
            double cos = Math.Cos(rotationRadians);
            double sin = Math.Sin(rotationRadians);
            DxfTransform local = new DxfTransform
            {
                A = cos * scaleX,
                B = sin * scaleX,
                C = -sin * scaleY,
                D = cos * scaleY
            };
            local.E = insertX - local.A * block.BaseX - local.C * block.BaseY;
            local.F = insertY - local.B * block.BaseX - local.D * block.BaseY;
            return parentTransform.Compose(local);
        }

        private static bool IsConnectorBlockName(string blockName)
        {
            return !string.IsNullOrWhiteSpace(blockName)
                && blockName.Trim().StartsWith("ARROW", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUsefulGeometryEntity(string type)
        {
            return string.Equals(type, "LINE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "CIRCLE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "ARC", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "LWPOLYLINE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "POLYLINE", StringComparison.OrdinalIgnoreCase);
        }

        private static DxfEntity ReadLightweightPolyline(List<DxfPair> pairs, string type)
        {
            DxfEntity entity = new DxfEntity { Type = type, Points = new List<DxfPoint>() };
            double? x = null;
            foreach (DxfPair pair in pairs ?? new List<DxfPair>())
            {
                if (pair.Code == "10")
                {
                    x = ParseDouble(pair.Value);
                }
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

        private static SvgBuildResult BuildSvg(List<DxfEntity> entities, BoundingBoxInfo box)
        {
            double padding = Math.Max(8, Math.Max(box.Width, box.Height) * 0.08);
            double viewWidth = Math.Max(1, box.Width + padding * 2);
            double viewHeight = Math.Max(1, box.Height + padding * 2);
            double strokeWidth = CalculateCleanPreviewStrokeWidth(viewWidth, viewHeight);

            StringBuilder svg = new StringBuilder();
            svg.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ")
                .Append(Num(viewWidth)).Append(" ")
                .Append(Num(viewHeight)).Append("\" width=\"100%\" height=\"100%\" preserveAspectRatio=\"xMidYMid meet\">");
            svg.Append("<rect x=\"0\" y=\"0\" width=\"").Append(Num(viewWidth)).Append("\" height=\"").Append(Num(viewHeight))
                .Append("\" fill=\"white\"/>");
            svg.Append("<g stroke=\"#263238\" stroke-width=\"").Append(Num(strokeWidth)).Append("\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\">");

            foreach (DxfEntity entity in entities)
            {
                AppendEntity(svg, entity, box, padding);
            }

            svg.Append("</g></svg>");
            return new SvgBuildResult
            {
                Svg = svg.ToString(),
                Metrics = new SvgBuildMetrics
                {
                    NormalizedWidth = viewWidth,
                    NormalizedHeight = viewHeight,
                    Padding = padding,
                    CleanPreviewStrokeWidth = strokeWidth
                }
            };
        }

        private static double CalculateCleanPreviewStrokeWidth(double viewWidth, double viewHeight)
        {
            double dimension = Math.Max(1, Math.Min(viewWidth, viewHeight));
            return Math.Max(1.0, Math.Min(1.8, dimension * 0.025));
        }

        private static void AppendEntity(StringBuilder svg, DxfEntity entity, BoundingBoxInfo box, double padding)
        {
            if (entity.Type == "LINE")
            {
                svg.Append("<line x1=\"").Append(Num(ToSvgX(entity.X1, box, padding))).Append("\" y1=\"").Append(Num(ToSvgY(entity.Y1, box, padding)))
                    .Append("\" x2=\"").Append(Num(ToSvgX(entity.X2, box, padding))).Append("\" y2=\"").Append(Num(ToSvgY(entity.Y2, box, padding))).Append("\"/>");
            }
            else if (entity.Type == "CIRCLE")
            {
                svg.Append("<circle cx=\"").Append(Num(ToSvgX(entity.X1, box, padding))).Append("\" cy=\"").Append(Num(ToSvgY(entity.Y1, box, padding)))
                    .Append("\" r=\"").Append(Num(entity.Radius)).Append("\"/>");
            }
            else if (entity.Type == "ARC")
            {
                AppendArc(svg, entity, box, padding);
            }
            else if (entity.Type == "TEXT" || entity.Type == "ATTRIB" || entity.Type == "ATTDEF")
            {
                if (!string.IsNullOrWhiteSpace(entity.Text))
                {
                    svg.Append("<text x=\"").Append(Num(ToSvgX(entity.X1, box, padding))).Append("\" y=\"").Append(Num(ToSvgY(entity.Y1, box, padding)))
                        .Append("\" fill=\"#37474f\" stroke=\"none\" font-family=\"Arial, sans-serif\" font-size=\"")
                        .Append(Num(Math.Max(6, entity.Height))).Append("\">")
                        .Append(EscapeXml(entity.Text)).Append("</text>");
                }
            }
            else if (entity.Type == "LWPOLYLINE" || entity.Type == "POLYLINE")
            {
                string points = string.Join(" ", entity.Points.Select(p => Num(ToSvgX(p.X, box, padding)) + "," + Num(ToSvgY(p.Y, box, padding))));
                svg.Append(entity.Closed ? "<polygon points=\"" : "<polyline points=\"")
                    .Append(points)
                    .Append("\"/>");
            }
        }

        private static void AppendArc(StringBuilder svg, DxfEntity entity, BoundingBoxInfo box, double padding)
        {
            double start = entity.StartAngle * Math.PI / 180.0;
            double end = entity.EndAngle * Math.PI / 180.0;
            double x1 = entity.X1 + entity.Radius * Math.Cos(start);
            double y1 = entity.Y1 + entity.Radius * Math.Sin(start);
            double x2 = entity.X1 + entity.Radius * Math.Cos(end);
            double y2 = entity.Y1 + entity.Radius * Math.Sin(end);
            double delta = entity.EndAngle - entity.StartAngle;
            if (delta < 0) delta += 360;
            int largeArc = delta > 180 ? 1 : 0;

            svg.Append("<path d=\"M ").Append(Num(ToSvgX(x1, box, padding))).Append(" ").Append(Num(ToSvgY(y1, box, padding)))
                .Append(" A ").Append(Num(entity.Radius)).Append(" ").Append(Num(entity.Radius))
                .Append(" 0 ").Append(largeArc).Append(" 1 ")
                .Append(Num(ToSvgX(x2, box, padding))).Append(" ").Append(Num(ToSvgY(y2, box, padding))).Append("\"/>");
        }

        private static BoundingBoxInfo CalculateRenderedBoundingBox(List<DxfEntity> entities, List<string> warnings)
        {
            double minX = double.PositiveInfinity;
            double minY = double.PositiveInfinity;
            double maxX = double.NegativeInfinity;
            double maxY = double.NegativeInfinity;

            List<DxfEntity> drawable = entities ?? new List<DxfEntity>();
            foreach (DxfEntity entity in drawable.Where(e => !IsTextEntity(e.Type)))
            {
                entity.ExpandBounds(ref minX, ref minY, ref maxX, ref maxY);
            }

            BoundingBoxInfo geometryBox = BuildBox(minX, minY, maxX, maxY, "DXF rendered entities");
            foreach (DxfEntity entity in drawable.Where(e => IsTextEntity(e.Type)))
            {
                if (geometryBox.IsKnown && !IsNearBox(entity, geometryBox))
                {
                    if (warnings != null)
                    {
                        warnings.Add("Text entity ignored for bounding box as an outlier: " + entity.Type + " at " + Num(entity.X1) + "," + Num(entity.Y1));
                    }
                    continue;
                }

                entity.ExpandBounds(ref minX, ref minY, ref maxX, ref maxY);
            }

            return BuildBox(minX, minY, maxX, maxY, "DXF rendered entities");
        }

        private static BoundingBoxInfo BuildBox(double minX, double minY, double maxX, double maxY, string source)
        {
            bool known = minX < maxX && minY < maxY
                && !double.IsInfinity(minX) && !double.IsInfinity(maxX)
                && !double.IsNaN(minX) && !double.IsNaN(maxX);

            return new BoundingBoxInfo
            {
                MinX = known ? minX : 0,
                MinY = known ? minY : 0,
                MaxX = known ? maxX : 0,
                MaxY = known ? maxY : 0,
                Source = source,
                IsKnown = known
            };
        }

        private static bool IsNearBox(DxfEntity entity, BoundingBoxInfo box)
        {
            double tolerance = Math.Max(box.Width, box.Height) * 2.0;
            return entity.X1 >= box.MinX - tolerance
                && entity.X1 <= box.MaxX + tolerance
                && entity.Y1 >= box.MinY - tolerance
                && entity.Y1 <= box.MaxY + tolerance;
        }

        private static bool IsTextEntity(string type)
        {
            return string.Equals(type, "TEXT", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "ATTRIB", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "ATTDEF", StringComparison.OrdinalIgnoreCase);
        }

        private static double ToSvgX(double x, BoundingBoxInfo box, double padding)
        {
            return x - box.MinX + padding;
        }

        private static double ToSvgY(double y, BoundingBoxInfo box, double padding)
        {
            return box.MaxY - y + padding;
        }

        private static string ResolveCachePath(string symbolCode, SymbolPreviewDiagnosticResult diagnostic)
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SKA",
                "Automation_API",
                "SymbolPreviewCache");

            string token = PreviewVersion + "_";
            if (!string.IsNullOrWhiteSpace(diagnostic.ExpectedDwgPath) && File.Exists(diagnostic.ExpectedDwgPath))
            {
                FileInfo dwg = new FileInfo(diagnostic.ExpectedDwgPath);
                token += dwg.Length.ToString(CultureInfo.InvariantCulture) + "_" + dwg.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                token += DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            }

            return Path.Combine(folder, SanitizeFileName(symbolCode) + "_" + ShortHash(token) + ".svg");
        }

        private static string BuildDataUrl(string svg)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(svg ?? string.Empty);
            return "data:image/svg+xml;base64," + Convert.ToBase64String(bytes);
        }

        private static SvgBuildMetrics BuildMetrics(BoundingBoxInfo box)
        {
            if (box == null || !box.IsKnown)
            {
                return new SvgBuildMetrics();
            }

            double padding = Math.Max(8, Math.Max(box.Width, box.Height) * 0.08);
            return new SvgBuildMetrics
            {
                Padding = padding,
                NormalizedWidth = Math.Max(1, box.Width + padding * 2),
                NormalizedHeight = Math.Max(1, box.Height + padding * 2),
                CleanPreviewStrokeWidth = CalculateCleanPreviewStrokeWidth(
                    Math.Max(1, box.Width + padding * 2),
                    Math.Max(1, box.Height + padding * 2))
            };
        }

        private static BoundingBoxInfo CloneBoundingBox(BoundingBoxInfo box)
        {
            if (box == null)
            {
                return new BoundingBoxInfo();
            }

            return new BoundingBoxInfo
            {
                MinX = box.MinX,
                MinY = box.MinY,
                MaxX = box.MaxX,
                MaxY = box.MaxY,
                Source = box.Source,
                IsKnown = box.IsKnown
            };
        }

        private static void WriteLog(
            SymbolPreviewResult result,
            bool cacheHit,
            long elapsedMs,
            BoundingBoxInfo originalBoundingBox,
            BoundingBoxInfo renderedBoundingBox,
            SvgBuildMetrics metrics,
            DxfParseResult parse)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, LogFileName);
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "PreviewVersion=" + PreviewVersion + Environment.NewLine +
                    "symbolCode=" + result.SymbolCode + Environment.NewLine +
                    "symbolName=" + result.SymbolCode + Environment.NewLine +
                    "partName=" + string.Empty + Environment.NewLine +
                    "success=" + result.Success + Environment.NewLine +
                    "sourceDxf=" + result.DxfPath + Environment.NewLine +
                    "dwgPath=" + result.DwgPath + Environment.NewLine +
                    "dxfPath=" + result.DxfPath + Environment.NewLine +
                    "svgPath=" + result.SvgPath + Environment.NewLine +
                    "cachePath=" + result.SvgPath + Environment.NewLine +
                    "cacheHit=" + cacheHit + Environment.NewLine +
                    "cacheStatus=" + (cacheHit ? "hit" : "miss/regenerated") + Environment.NewLine +
                    "cleanPreviewMode=" + (parse != null && parse.CleanPreviewMode).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "connectorInsertSkippedCount=" + (parse == null ? 0 : parse.ConnectorInsertSkippedCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "textEntitySkippedCount=" + (parse == null ? 0 : parse.TextEntitySkippedCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "attributeEntitySkippedCount=" + (parse == null ? 0 : parse.AttributeEntitySkippedCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "usefulGeometryEntityCount=" + (parse == null ? 0 : parse.UsefulGeometryEntityCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "cleanRenderedBoundingBox=" + FormatBoundingBox(renderedBoundingBox) + Environment.NewLine +
                    "cleanNormalizedWidth=" + Num(metrics == null ? 0 : metrics.NormalizedWidth) + Environment.NewLine +
                    "cleanNormalizedHeight=" + Num(metrics == null ? 0 : metrics.NormalizedHeight) + Environment.NewLine +
                    "cleanPreviewStrokeWidth=" + Num(metrics == null ? 0 : metrics.CleanPreviewStrokeWidth) + Environment.NewLine +
                    "fallbackToFullPreview=" + (parse != null && parse.FallbackToFullPreview).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "blockCount=" + (parse == null ? 0 : parse.BlockCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "insertCount=" + (parse == null ? 0 : parse.InsertCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "expandedInsertCount=" + (parse == null ? 0 : parse.ExpandedInsertCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "skippedInsertCount=" + (parse == null ? 0 : parse.SkippedInsertCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "missingBlockReferenceCount=" + (parse == null ? 0 : parse.MissingBlockReferenceCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "maxInsertDepthReached=" + (parse != null && parse.MaxInsertDepthReached).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "originalBoundingBox=" + FormatBoundingBox(originalBoundingBox) + Environment.NewLine +
                    "boundsBeforeFit=" + FormatBoundingBox(originalBoundingBox) + Environment.NewLine +
                    "renderedBoundingBox=" + FormatBoundingBox(renderedBoundingBox) + Environment.NewLine +
                    "boundsAfterExpansion=" + FormatBoundingBox(renderedBoundingBox) + Environment.NewLine +
                    "normalizedWidth=" + Num(metrics == null ? 0 : metrics.NormalizedWidth) + Environment.NewLine +
                    "normalizedHeight=" + Num(metrics == null ? 0 : metrics.NormalizedHeight) + Environment.NewLine +
                    "padding=" + Num(metrics == null ? 0 : metrics.Padding) + Environment.NewLine +
                    "ignoredForBoundingBoxTypes=TEXT, ATTRIB, ATTDEF, connector inserts, HATCH, VIEWPORT" + Environment.NewLine +
                    "boundingBox=" + FormatBoundingBox(result.BoundingBox) + Environment.NewLine +
                    "entityCount=" + result.EntityCount + Environment.NewLine +
                    "renderedEntityCount=" + result.RenderedEntityCount + Environment.NewLine +
                    "renderedEntityTypes=" + string.Join(", ", result.RenderedEntityTypes) + Environment.NewLine +
                    "skippedEntityCount=" + result.SkippedEntityCount + Environment.NewLine +
                    "skippedEntityTypes=" + string.Join(", ", result.SkippedEntityTypes) + Environment.NewLine +
                    "unsupportedEntityTypes=" + string.Join(", ", result.SkippedEntityTypes) + Environment.NewLine +
                    "elapsedMs=" + elapsedMs + Environment.NewLine +
                    "warnings=" + string.Join(" | ", result.Warnings) + Environment.NewLine +
                    "errorMessage=" + result.ErrorMessage + Environment.NewLine;
                File.AppendAllText(path, text);
            }
            catch
            {
            }
        }

        private static string FormatBoundingBox(BoundingBoxInfo box)
        {
            if (box == null || !box.IsKnown)
            {
                return "unknown";
            }

            return Num(box.MinX) + "," + Num(box.MinY) + " - " + Num(box.MaxX) + "," + Num(box.MaxY);
        }

        private static void AddSkipped(DxfParseResult result, string type)
        {
            result.SkippedCount++;
            if (!result.SkippedTypes.ContainsKey(type))
            {
                result.SkippedTypes[type] = 0;
            }

            result.SkippedTypes[type]++;
        }

        private static string ReadSectionName(string[] lines, int start)
        {
            for (int i = start; i < lines.Length - 1; i += 2)
            {
                if (lines[i].Trim() == "0")
                {
                    return string.Empty;
                }

                if (lines[i].Trim() == "2")
                {
                    return lines[i + 1].Trim();
                }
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
            return pair == null ? string.Empty : (pair.Value ?? string.Empty);
        }

        private static double ParseDouble(string value)
        {
            double parsed;
            return double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed) ? parsed : 0;
        }

        private static string Num(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string FirstNonEmpty(string first, string fallback)
        {
            return string.IsNullOrWhiteSpace(first) ? fallback : first;
        }

        private static string CleanSymbolCode(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string SanitizeFileName(string value)
        {
            string safe = new string((value ?? string.Empty).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            return string.IsNullOrWhiteSpace(safe) ? "symbol" : safe;
        }

        private static string ShortHash(string value)
        {
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                return BitConverter.ToString(hash).Replace("-", string.Empty).Substring(0, 12).ToLowerInvariant();
            }
        }

        private static string EscapeXml(string value)
        {
            return (value ?? string.Empty)
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }

        private class DxfParseResult
        {
            public bool CleanPreviewMode { get; set; }
            public bool FallbackToFullPreview { get; set; }
            public int EntityCount { get; set; }
            public int BlockCount { get; set; }
            public int InsertCount { get; set; }
            public int ExpandedInsertCount { get; set; }
            public int SkippedInsertCount { get; set; }
            public int MissingBlockReferenceCount { get; set; }
            public int ConnectorInsertSkippedCount { get; set; }
            public int TextEntitySkippedCount { get; set; }
            public int AttributeEntitySkippedCount { get; set; }
            public int UsefulGeometryEntityCount { get; set; }
            public bool MaxInsertDepthReached { get; set; }
            public int SkippedCount { get; set; }
            public Dictionary<string, int> SkippedTypes { get; set; }
            public Dictionary<string, DxfBlockDefinition> Blocks { get; set; }
            public List<DxfEntity> Rendered { get; set; }
            public List<string> Warnings { get; set; }

            public DxfParseResult()
            {
                SkippedTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                Blocks = new Dictionary<string, DxfBlockDefinition>(StringComparer.OrdinalIgnoreCase);
                Rendered = new List<DxfEntity>();
                Warnings = new List<string>();
            }
        }

        private class SvgBuildResult
        {
            public string Svg { get; set; }
            public SvgBuildMetrics Metrics { get; set; }

            public SvgBuildResult()
            {
                Svg = string.Empty;
                Metrics = new SvgBuildMetrics();
            }
        }

        private class SvgBuildMetrics
        {
            public double NormalizedWidth { get; set; }
            public double NormalizedHeight { get; set; }
            public double Padding { get; set; }
            public double CleanPreviewStrokeWidth { get; set; }
        }

        private class DxfPair
        {
            public string Code { get; set; }
            public string Value { get; set; }
        }

        private class DxfRawEntity
        {
            public string Type { get; set; }
            public List<DxfPair> Pairs { get; set; }

            public DxfRawEntity()
            {
                Pairs = new List<DxfPair>();
            }
        }

        private class DxfBlockDefinition
        {
            public string Name { get; set; }
            public double BaseX { get; set; }
            public double BaseY { get; set; }
            public List<DxfRawEntity> Entities { get; set; }

            public DxfBlockDefinition()
            {
                Entities = new List<DxfRawEntity>();
            }
        }

        private class DxfPoint
        {
            public double X { get; set; }
            public double Y { get; set; }
        }

        private class DxfTransform
        {
            public double A { get; set; }
            public double B { get; set; }
            public double C { get; set; }
            public double D { get; set; }
            public double E { get; set; }
            public double F { get; set; }

            public double AverageScale
            {
                get
                {
                    double scaleX = Math.Sqrt(A * A + B * B);
                    double scaleY = Math.Sqrt(C * C + D * D);
                    double scale = (Math.Abs(scaleX) + Math.Abs(scaleY)) / 2.0;
                    return scale <= 0 ? 1.0 : scale;
                }
            }

            public static DxfTransform Identity()
            {
                return new DxfTransform
                {
                    A = 1,
                    B = 0,
                    C = 0,
                    D = 1,
                    E = 0,
                    F = 0
                };
            }

            public DxfPoint Transform(double x, double y)
            {
                return new DxfPoint
                {
                    X = A * x + C * y + E,
                    Y = B * x + D * y + F
                };
            }

            public double TransformAngle(double degrees)
            {
                double radians = degrees * Math.PI / 180.0;
                double x = Math.Cos(radians);
                double y = Math.Sin(radians);
                double transformedX = A * x + C * y;
                double transformedY = B * x + D * y;
                return Math.Atan2(transformedY, transformedX) * 180.0 / Math.PI;
            }

            public DxfTransform Compose(DxfTransform child)
            {
                return new DxfTransform
                {
                    A = A * child.A + C * child.B,
                    B = B * child.A + D * child.B,
                    C = A * child.C + C * child.D,
                    D = B * child.C + D * child.D,
                    E = A * child.E + C * child.F + E,
                    F = B * child.E + D * child.F + F
                };
            }
        }

        private class DxfEntity
        {
            public string Type { get; set; }
            public double X1 { get; set; }
            public double Y1 { get; set; }
            public double X2 { get; set; }
            public double Y2 { get; set; }
            public double Radius { get; set; }
            public double StartAngle { get; set; }
            public double EndAngle { get; set; }
            public double Height { get; set; }
            public string Text { get; set; }
            public bool Closed { get; set; }
            public List<DxfPoint> Points { get; set; }

            public bool IsRenderable
            {
                get
                {
                    if (Type == "CIRCLE" || Type == "ARC")
                    {
                        return Radius > 0;
                    }

                    if (Type == "LWPOLYLINE" || Type == "POLYLINE")
                    {
                        return Points != null && Points.Count >= 2;
                    }

                    return true;
                }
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
                    foreach (DxfPoint point in Points)
                    {
                        Include(ref minX, ref minY, ref maxX, ref maxY, point.X, point.Y);
                    }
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
    }
}
