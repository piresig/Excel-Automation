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
        private const string PreviewVersion = "v2";
        private const string LogFileName = "symbol-preview-render.log";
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
                WriteLog(result, cacheHit, totalWatch.ElapsedMilliseconds, originalBoundingBox, renderedBoundingBox, svgMetrics);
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

        private static DxfParseResult ParseDxf(string dxfPath)
        {
            DxfParseResult result = new DxfParseResult();
            string[] lines = File.ReadAllLines(dxfPath);
            bool inEntities = false;
            List<DxfPair> entityPairs = null;
            string entityType = string.Empty;

            for (int i = 0; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                string value = lines[i + 1].Trim();

                if (code == "0")
                {
                    if (!string.IsNullOrWhiteSpace(entityType))
                    {
                        AddEntity(result, entityType, entityPairs);
                        entityType = string.Empty;
                        entityPairs = null;
                    }

                    if (string.Equals(value, "SECTION", StringComparison.OrdinalIgnoreCase))
                    {
                        string sectionName = ReadSectionName(lines, i + 2);
                        inEntities = string.Equals(sectionName, "ENTITIES", StringComparison.OrdinalIgnoreCase);
                        continue;
                    }

                    if (string.Equals(value, "ENDSEC", StringComparison.OrdinalIgnoreCase))
                    {
                        inEntities = false;
                        continue;
                    }

                    if (!inEntities || string.Equals(value, "SEQEND", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    entityType = value;
                    entityPairs = new List<DxfPair>();
                    continue;
                }

                if (inEntities && entityPairs != null)
                {
                    entityPairs.Add(new DxfPair { Code = code, Value = value });
                }
            }

            if (!string.IsNullOrWhiteSpace(entityType))
            {
                AddEntity(result, entityType, entityPairs);
            }

            return result;
        }

        private static void AddEntity(DxfParseResult result, string type, List<DxfPair> pairs)
        {
            string normalized = (type ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            result.EntityCount++;
            DxfEntity entity = null;

            if (normalized == "LINE")
            {
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = ReadDouble(pairs, "10"),
                    Y1 = ReadDouble(pairs, "20"),
                    X2 = ReadDouble(pairs, "11"),
                    Y2 = ReadDouble(pairs, "21")
                };
            }
            else if (normalized == "CIRCLE")
            {
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = ReadDouble(pairs, "10"),
                    Y1 = ReadDouble(pairs, "20"),
                    Radius = Math.Abs(ReadDouble(pairs, "40"))
                };
            }
            else if (normalized == "ARC")
            {
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = ReadDouble(pairs, "10"),
                    Y1 = ReadDouble(pairs, "20"),
                    Radius = Math.Abs(ReadDouble(pairs, "40")),
                    StartAngle = ReadDouble(pairs, "50"),
                    EndAngle = ReadDouble(pairs, "51")
                };
            }
            else if (normalized == "TEXT" || normalized == "ATTRIB" || normalized == "ATTDEF")
            {
                entity = new DxfEntity
                {
                    Type = normalized,
                    X1 = ReadDouble(pairs, "10"),
                    Y1 = ReadDouble(pairs, "20"),
                    Height = Math.Max(1, Math.Abs(ReadDouble(pairs, "40"))),
                    Text = ReadString(pairs, "1")
                };
            }
            else if (normalized == "LWPOLYLINE" || normalized == "POLYLINE")
            {
                entity = ReadLightweightPolyline(pairs, normalized);
            }

            if (entity == null || !entity.IsRenderable)
            {
                AddSkipped(result, normalized);
                return;
            }

            result.Rendered.Add(entity);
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

            StringBuilder svg = new StringBuilder();
            svg.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ")
                .Append(Num(viewWidth)).Append(" ")
                .Append(Num(viewHeight)).Append("\" width=\"100%\" height=\"100%\" preserveAspectRatio=\"xMidYMid meet\">");
            svg.Append("<rect x=\"0\" y=\"0\" width=\"").Append(Num(viewWidth)).Append("\" height=\"").Append(Num(viewHeight))
                .Append("\" fill=\"white\"/>");
            svg.Append("<g stroke=\"#263238\" stroke-width=\"2\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\">");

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
                    Padding = padding
                }
            };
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
                NormalizedHeight = Math.Max(1, box.Height + padding * 2)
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
            SvgBuildMetrics metrics)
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
                    "symbolCode=" + result.SymbolCode + Environment.NewLine +
                    "success=" + result.Success + Environment.NewLine +
                    "dwgPath=" + result.DwgPath + Environment.NewLine +
                    "dxfPath=" + result.DxfPath + Environment.NewLine +
                    "svgPath=" + result.SvgPath + Environment.NewLine +
                    "cacheHit=" + cacheHit + Environment.NewLine +
                    "originalBoundingBox=" + FormatBoundingBox(originalBoundingBox) + Environment.NewLine +
                    "renderedBoundingBox=" + FormatBoundingBox(renderedBoundingBox) + Environment.NewLine +
                    "normalizedWidth=" + Num(metrics == null ? 0 : metrics.NormalizedWidth) + Environment.NewLine +
                    "normalizedHeight=" + Num(metrics == null ? 0 : metrics.NormalizedHeight) + Environment.NewLine +
                    "padding=" + Num(metrics == null ? 0 : metrics.Padding) + Environment.NewLine +
                    "ignoredForBoundingBoxTypes=VIEWPORT, INSERT, skipped entities, text outliers" + Environment.NewLine +
                    "boundingBox=" + FormatBoundingBox(result.BoundingBox) + Environment.NewLine +
                    "entityCount=" + result.EntityCount + Environment.NewLine +
                    "renderedEntityCount=" + result.RenderedEntityCount + Environment.NewLine +
                    "renderedEntityTypes=" + string.Join(", ", result.RenderedEntityTypes) + Environment.NewLine +
                    "skippedEntityCount=" + result.SkippedEntityCount + Environment.NewLine +
                    "skippedEntityTypes=" + string.Join(", ", result.SkippedEntityTypes) + Environment.NewLine +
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
            public int EntityCount { get; set; }
            public int SkippedCount { get; set; }
            public Dictionary<string, int> SkippedTypes { get; set; }
            public List<DxfEntity> Rendered { get; set; }
            public List<string> Warnings { get; set; }

            public DxfParseResult()
            {
                SkippedTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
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
