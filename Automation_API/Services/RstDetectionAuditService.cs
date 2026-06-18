using Automation_API.Comandos;
using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Automation_API.Services
{
    public class RstDetectionAuditService
    {
        private const string AuditFolderName = "RstDetectionAudit";
        private static readonly string[] DrawingExtensions = new[] { ".dxf", ".dwg", ".ewg" };

        public RstDetectionAuditResult Audit(RstDetectionAuditRequest request)
        {
            RstDetectionAuditResult result = new RstDetectionAuditResult();
            Stopwatch watch = Stopwatch.StartNew();
            request = request ?? new RstDetectionAuditRequest();
            result.Mode = string.IsNullOrWhiteSpace(request.Mode) ? "macro" : request.Mode.Trim().ToLowerInvariant();
            result.MacroId = request.MacroId;
            result.MacroName = request.MacroName ?? string.Empty;
            result.ApplicationDataFolder = ResolveApplicationDataFolder(request.ApplicationDataFolder);

            try
            {
                result.SourceDrawingPath = ResolveSourceDrawing(request, result);
                if (string.IsNullOrWhiteSpace(result.SourceDrawingPath) || !File.Exists(result.SourceDrawingPath))
                {
                    result.Success = false;
                    result.Message = "Drawing file not resolved for R/S/T audit.";
                    result.Warnings.Add(result.Message);
                    return result;
                }

                result.DxfPath = PrepareDxf(result.SourceDrawingPath, result);
                if (string.IsNullOrWhiteSpace(result.DxfPath) || !File.Exists(result.DxfPath))
                {
                    result.Success = false;
                    result.Message = "DXF not available for R/S/T audit.";
                    result.Warnings.Add(result.Message);
                    return result;
                }

                DxfAuditData data = DxfAuditParser.Parse(result.DxfPath, result.Warnings);
                result.SegmentCount = data.Segments.Count;
                result.TextEntityCount = data.Texts.Count;
                result.EntityTypeSummary = string.Join(", ", data.EntityTypes.OrderByDescending(p => p.Value).Select(p => p.Key + ":" + p.Value.ToString(CultureInfo.InvariantCulture)).ToArray());
                result.Logs.Add("source=" + result.SourceDrawingPath);
                result.Logs.Add("dxf=" + result.DxfPath);
                result.Logs.Add("entities=" + result.EntityTypeSummary);
                result.Logs.Add("segments=" + result.SegmentCount.ToString(CultureInfo.InvariantCulture));
                result.Logs.Add("texts=" + result.TextEntityCount.ToString(CultureInfo.InvariantCulture));

                result.Markers = BuildMarkers(data);
                result.MarkerCount = result.Markers.Count;
                result.AcceptedMarkerCount = result.Markers.Count(m => m.Accepted);
                result.SvgDataUrl = BuildSvg(data, result.Markers, result);
                if (request.IncludeOverlayDxf || true)
                {
                    result.AuditDxfPath = WriteAuditDxfOverlay(result.DxfPath, result.Markers, result);
                }

                result.Success = true;
                result.Message = result.AcceptedMarkerCount > 0
                    ? "R/S/T audit completed. Review highlighted markers before using them for any placement logic."
                    : "R/S/T audit completed, but no accepted R/S/T markers were found.";
                if (result.AcceptedMarkerCount == 0)
                {
                    result.Warnings.Add("No exact R/S/T/L1/L2/L3 markers were accepted. Review all text entities or add explicit anchor markers to the macro.");
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "R/S/T audit failed: " + ex.Message;
                result.Warnings.Add(result.Message);
            }
            finally
            {
                watch.Stop();
                result.Logs.Add("elapsedMs=" + watch.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
                WriteLog(result);
            }

            return result;
        }

        private string ResolveApplicationDataFolder(string provided)
        {
            if (!string.IsNullOrWhiteSpace(provided) && Directory.Exists(provided))
            {
                return provided;
            }

            string saved = AppPaths.GetSavedApplicationDataFolder();
            if (!string.IsNullOrWhiteSpace(saved) && Directory.Exists(saved))
            {
                return saved;
            }

            UserConfigurations configurations = new UserConfigurationsStore().Load();
            if (configurations != null && !string.IsNullOrWhiteSpace(configurations.ApplicationDataFolder) && Directory.Exists(configurations.ApplicationDataFolder))
            {
                return configurations.ApplicationDataFolder;
            }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SOLIDWORKS Electrical 2025");
        }

        private string ResolveSourceDrawing(RstDetectionAuditRequest request, RstDetectionAuditResult result)
        {
            string mode = result.Mode ?? "macro";
            if (mode == "page")
            {
                string pagePath = FirstNonEmpty(request.PageDwgPath, request.DrawingPath);
                result.Logs.Add("pageDrawingPath=" + (pagePath ?? string.Empty));
                return pagePath;
            }

            if (!string.IsNullOrWhiteSpace(request.DrawingPath) && File.Exists(request.DrawingPath))
            {
                return request.DrawingPath;
            }

            MacroFolderResolveResult resolved = new MacroFolderResolver(new UserConfigurationsStore()).Resolve(result.ApplicationDataFolder, request.MacroId);
            if (resolved == null || !resolved.Success)
            {
                result.Warnings.Add(resolved == null ? "Macro folder not resolved." : resolved.Message);
                return string.Empty;
            }

            result.Logs.Add("macroFolder=" + resolved.MacroFolder);
            List<string> drawings = Directory.GetFiles(resolved.MacroFolder, "*.*", SearchOption.AllDirectories)
                .Where(f => DrawingExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .OrderBy(f => ScoreMacroDrawing(f), StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (drawings.Count == 0)
            {
                result.Warnings.Add("No EWG/DWG/DXF drawing found in macro folder.");
                return string.Empty;
            }

            string preferred = drawings.FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), request.MacroId.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase));
            return preferred ?? drawings.First();
        }

        private static string ScoreMacroDrawing(string file)
        {
            string extension = Path.GetExtension(file).ToLowerInvariant();
            string score = extension == ".dxf" ? "0" : extension == ".ewg" ? "1" : "2";
            return score + "|" + file;
        }

        private string PrepareDxf(string sourceDrawingPath, RstDetectionAuditResult result)
        {
            if (string.Equals(Path.GetExtension(sourceDrawingPath), ".dxf", StringComparison.OrdinalIgnoreCase))
            {
                return sourceDrawingPath;
            }

            string oda = new OdaPathResolver().Resolve();
            if (string.IsNullOrWhiteSpace(oda) || !File.Exists(oda))
            {
                result.Warnings.Add("ODAFileConverter.exe not found. Cannot convert EWG/DWG to DXF for R/S/T audit.");
                return string.Empty;
            }

            string tempRoot = Path.Combine(GetAuditRoot(), "convert-" + Guid.NewGuid().ToString("N"));
            string warning;
            string log;
            string dxf = new OdaDxfConverter().ConvertToDxf(oda, sourceDrawingPath, tempRoot, out warning, out log);
            if (!string.IsNullOrWhiteSpace(warning))
            {
                result.Warnings.Add(warning);
            }
            if (!string.IsNullOrWhiteSpace(log))
            {
                result.Logs.Add(Summarize(log, 3000));
            }
            return dxf;
        }

        private List<RstDetectionMarker> BuildMarkers(DxfAuditData data)
        {
            List<RstDetectionMarker> markers = new List<RstDetectionMarker>();
            foreach (DxfTextItem text in data.Texts)
            {
                string normalized = NormalizeText(text.Value);
                string phase = ResolvePhase(normalized);
                bool accepted = !string.IsNullOrWhiteSpace(phase);
                double nearestDistance;
                string orientation;
                FindNearestSegment(text.X, text.Y, data.Segments, out nearestDistance, out orientation);

                double confidence = accepted ? 0.7 : 0.15;
                if (accepted && nearestDistance <= 5) confidence += 0.2;
                if (accepted && (orientation == "vertical" || orientation == "horizontal")) confidence += 0.05;
                if (confidence > 0.95) confidence = 0.95;

                markers.Add(new RstDetectionMarker
                {
                    Phase = accepted ? phase : string.Empty,
                    Text = text.Value,
                    NormalizedText = normalized,
                    EntityType = text.EntityType,
                    Layer = text.Layer,
                    BlockName = text.BlockName,
                    X = text.X,
                    Y = text.Y,
                    Rotation = text.Rotation,
                    Confidence = confidence,
                    Accepted = accepted,
                    Reason = accepted ? "exact phase marker" : "not a phase marker",
                    NearestSegmentDistance = nearestDistance,
                    NearestSegmentOrientation = orientation
                });
            }

            return markers
                .OrderByDescending(m => m.Accepted)
                .ThenBy(m => PhaseOrder(m.Phase))
                .ThenBy(m => m.Y)
                .ThenBy(m => m.X)
                .ToList();
        }

        private static int PhaseOrder(string phase)
        {
            switch ((phase ?? string.Empty).ToUpperInvariant())
            {
                case "R": return 1;
                case "S": return 2;
                case "T": return 3;
                case "L1": return 4;
                case "L2": return 5;
                case "L3": return 6;
                default: return 99;
            }
        }

        private static string NormalizeText(string text)
        {
            if (text == null) return string.Empty;
            string value = text.Replace("\\P", " ").Replace("%<", string.Empty).Replace(">%", string.Empty).Trim();
            value = Regex.Replace(value, "[^A-Za-z0-9_]+", "").ToUpperInvariant();
            return value;
        }

        private static string ResolvePhase(string normalized)
        {
            if (string.IsNullOrWhiteSpace(normalized)) return string.Empty;
            if (normalized == "R" || normalized == "S" || normalized == "T") return normalized;
            if (normalized == "L1") return "R";
            if (normalized == "L2") return "S";
            if (normalized == "L3") return "T";
            if (normalized == "BUS_R" || normalized == "ANCHOR_R" || normalized == "PHASE_R") return "R";
            if (normalized == "BUS_S" || normalized == "ANCHOR_S" || normalized == "PHASE_S") return "S";
            if (normalized == "BUS_T" || normalized == "ANCHOR_T" || normalized == "PHASE_T") return "T";
            return string.Empty;
        }

        private static void FindNearestSegment(double x, double y, List<DxfSegment> segments, out double nearestDistance, out string orientation)
        {
            nearestDistance = double.MaxValue;
            orientation = string.Empty;
            foreach (DxfSegment segment in segments)
            {
                double distance = DistancePointToSegment(x, y, segment.X1, segment.Y1, segment.X2, segment.Y2);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    orientation = segment.Orientation;
                }
            }
            if (nearestDistance == double.MaxValue)
            {
                nearestDistance = -1;
            }
        }

        private static double DistancePointToSegment(double px, double py, double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            double lengthSquared = dx * dx + dy * dy;
            if (lengthSquared <= 0.0000001)
            {
                double ox = px - x1;
                double oy = py - y1;
                return Math.Sqrt(ox * ox + oy * oy);
            }
            double t = ((px - x1) * dx + (py - y1) * dy) / lengthSquared;
            t = Math.Max(0, Math.Min(1, t));
            double cx = x1 + t * dx;
            double cy = y1 + t * dy;
            double ddx = px - cx;
            double ddy = py - cy;
            return Math.Sqrt(ddx * ddx + ddy * ddy);
        }

        private string BuildSvg(DxfAuditData data, List<RstDetectionMarker> markers, RstDetectionAuditResult result)
        {
            Bounds bounds = Bounds.From(data.Segments, markers);
            if (!bounds.IsValid)
            {
                bounds = new Bounds { MinX = 0, MinY = 0, MaxX = 100, MaxY = 100 };
            }
            bounds.Expand(Math.Max(10, Math.Max(bounds.Width, bounds.Height) * 0.05));
            double width = 900;
            double height = 560;
            double scale = Math.Min(width / Math.Max(1, bounds.Width), height / Math.Max(1, bounds.Height));
            if (scale <= 0 || double.IsNaN(scale) || double.IsInfinity(scale)) scale = 1;
            Func<double, double> sx = x => (x - bounds.MinX) * scale;
            Func<double, double> sy = y => height - ((y - bounds.MinY) * scale);
            double radius = Math.Max(4, Math.Min(18, 7));

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"560\" viewBox=\"0 0 900 560\">");
            sb.AppendLine("<rect x=\"0\" y=\"0\" width=\"900\" height=\"560\" fill=\"#f8fbff\"/>");
            sb.AppendLine("<g stroke=\"#b4bfcc\" stroke-width=\"1\" fill=\"none\" opacity=\"0.75\">");
            foreach (DxfSegment segment in data.Segments.Take(2500))
            {
                sb.Append("<line x1=\"").Append(F(sx(segment.X1))).Append("\" y1=\"").Append(F(sy(segment.Y1))).Append("\" x2=\"").Append(F(sx(segment.X2))).Append("\" y2=\"").Append(F(sy(segment.Y2))).AppendLine("\"/>");
            }
            sb.AppendLine("</g>");
            foreach (RstDetectionMarker marker in markers.Where(m => m.Accepted))
            {
                double x = sx(marker.X);
                double y = sy(marker.Y);
                string color = marker.Phase == "R" ? "#111827" : marker.Phase == "S" ? "#f97316" : "#7f1d1d";
                sb.Append("<circle cx=\"").Append(F(x)).Append("\" cy=\"").Append(F(y)).Append("\" r=\"").Append(F(radius)).Append("\" fill=\"none\" stroke=\"").Append(color).AppendLine("\" stroke-width=\"3\"/>");
                sb.Append("<rect x=\"").Append(F(x - radius * 1.5)).Append("\" y=\"").Append(F(y - radius * 1.5)).Append("\" width=\"").Append(F(radius * 3)).Append("\" height=\"").Append(F(radius * 3)).AppendLine("\" fill=\"none\" stroke=\"#22c55e\" stroke-width=\"1.5\" stroke-dasharray=\"4 3\"/>");
                sb.Append("<text x=\"").Append(F(x + radius + 4)).Append("\" y=\"").Append(F(y - radius - 4)).Append("\" font-family=\"Arial\" font-size=\"13\" fill=\"#0f172a\">").Append(EscapeXml(marker.Phase + " | " + marker.EntityType)).AppendLine("</text>");
            }
            foreach (RstDetectionMarker marker in markers.Where(m => !m.Accepted).Take(80))
            {
                double x = sx(marker.X);
                double y = sy(marker.Y);
                sb.Append("<circle cx=\"").Append(F(x)).Append("\" cy=\"").Append(F(y)).AppendLine("\" r=\"2\" fill=\"#94a3b8\" opacity=\"0.55\"/>");
            }
            sb.Append("<text x=\"12\" y=\"24\" font-family=\"Arial\" font-size=\"15\" font-weight=\"700\" fill=\"#0f172a\">")
                .Append(EscapeXml("R/S/T audit - " + result.Mode + " - accepted markers: " + markers.Count(m => m.Accepted).ToString(CultureInfo.InvariantCulture)))
                .AppendLine("</text>");
            sb.AppendLine("</svg>");
            string svg = sb.ToString();
            return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
        }

        private string WriteAuditDxfOverlay(string sourceDxf, List<RstDetectionMarker> markers, RstDetectionAuditResult result)
        {
            try
            {
                string output = Path.Combine(GetAuditRoot(), Path.GetFileNameWithoutExtension(sourceDxf) + "_rst_audit_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".dxf");
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                List<string> lines = File.ReadAllLines(sourceDxf).ToList();
                int insertIndex = FindEntitiesEndsecIndex(lines);
                if (insertIndex < 0)
                {
                    result.Warnings.Add("Could not inject audit overlay into DXF; ENTITIES ENDSEC not found.");
                    return string.Empty;
                }

                List<string> overlay = new List<string>();
                overlay.AddRange(BuildLayerTableHint());
                foreach (RstDetectionMarker marker in markers.Where(m => m.Accepted))
                {
                    overlay.AddRange(BuildCircleEntity(marker));
                    overlay.AddRange(BuildTextEntity(marker));
                }
                lines.InsertRange(insertIndex, overlay);
                File.WriteAllLines(output, lines.ToArray());
                return output;
            }
            catch (Exception ex)
            {
                result.Warnings.Add("Audit DXF generation failed: " + ex.Message);
                return string.Empty;
            }
        }

        private static int FindEntitiesEndsecIndex(List<string> lines)
        {
            bool inEntities = false;
            for (int i = 0; i < lines.Count - 1; i += 2)
            {
                string code = lines[i].Trim();
                string value = lines[i + 1].Trim();
                if (code == "2" && string.Equals(value, "ENTITIES", StringComparison.OrdinalIgnoreCase))
                {
                    inEntities = true;
                    continue;
                }
                if (inEntities && code == "0" && string.Equals(value, "ENDSEC", StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static IEnumerable<string> BuildLayerTableHint()
        {
            return new string[0];
        }

        private static IEnumerable<string> BuildCircleEntity(RstDetectionMarker marker)
        {
            double radius = 3.5;
            return new[]
            {
                "0", "CIRCLE", "8", "EXA_AUDIT_RST", "10", F(marker.X), "20", F(marker.Y), "30", "0", "40", F(radius), "62", "1"
            };
        }

        private static IEnumerable<string> BuildTextEntity(RstDetectionMarker marker)
        {
            return new[]
            {
                "0", "TEXT", "8", "EXA_AUDIT_RST", "10", F(marker.X + 4), "20", F(marker.Y + 4), "30", "0", "40", "2.5", "1", marker.Phase + " audit", "62", "1"
            };
        }

        private string GetAuditRoot()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API", AuditFolderName);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return string.Empty;
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string EscapeXml(string value)
        {
            return (value ?? string.Empty).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private static string Summarize(string value, int max)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            return value.Length <= max ? value : value.Substring(0, max) + "...";
        }

        private static void WriteLog(RstDetectionAuditResult result)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "rst-detection-audit.log");
                List<string> lines = new List<string>();
                lines.Add("==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ====");
                lines.Add("success=" + result.Success);
                lines.Add("mode=" + result.Mode);
                lines.Add("source=" + result.SourceDrawingPath);
                lines.Add("dxf=" + result.DxfPath);
                lines.Add("auditDxf=" + result.AuditDxfPath);
                lines.Add("entityTypes=" + result.EntityTypeSummary);
                lines.Add("markers=" + result.MarkerCount + "; accepted=" + result.AcceptedMarkerCount);
                foreach (RstDetectionMarker marker in result.Markers.Take(50))
                {
                    lines.Add("marker=" + marker.Phase + "; text=" + marker.Text + "; normalized=" + marker.NormalizedText + "; type=" + marker.EntityType + "; x=" + F(marker.X) + "; y=" + F(marker.Y) + "; accepted=" + marker.Accepted + "; nearest=" + F(marker.NearestSegmentDistance));
                }
                foreach (string warning in result.Warnings) lines.Add("warning=" + warning);
                foreach (string log in result.Logs) lines.Add("log=" + log);
                File.AppendAllLines(path, lines.ToArray());
            }
            catch
            {
            }
        }

        private class DxfAuditData
        {
            public List<DxfTextItem> Texts = new List<DxfTextItem>();
            public List<DxfSegment> Segments = new List<DxfSegment>();
            public Dictionary<string, int> EntityTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        private class DxfTextItem
        {
            public string Value;
            public string EntityType;
            public string Layer;
            public string BlockName;
            public double X;
            public double Y;
            public double Rotation;
        }

        private class DxfSegment
        {
            public double X1;
            public double Y1;
            public double X2;
            public double Y2;
            public string Orientation
            {
                get
                {
                    double dx = Math.Abs(X2 - X1);
                    double dy = Math.Abs(Y2 - Y1);
                    if (dx >= dy * 4) return "horizontal";
                    if (dy >= dx * 4) return "vertical";
                    return "diagonal";
                }
            }
        }

        private class DxfEntity
        {
            public string Type;
            public Dictionary<string, List<string>> Codes = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            public string Get(string code, string fallback = "")
            {
                List<string> values;
                return Codes.TryGetValue(code, out values) && values.Count > 0 ? values[0] : fallback;
            }
            public List<string> GetAll(string code)
            {
                List<string> values;
                return Codes.TryGetValue(code, out values) ? values : new List<string>();
            }
        }

        private class DxfBlock
        {
            public string Name;
            public double BaseX;
            public double BaseY;
            public List<DxfEntity> Entities = new List<DxfEntity>();
        }

        private class Transform2D
        {
            public double X;
            public double Y;
            public double ScaleX = 1;
            public double ScaleY = 1;
            public double RotationDegrees;
            public double BaseX;
            public double BaseY;
            public Tuple<double, double> Apply(double x, double y)
            {
                double localX = (x - BaseX) * ScaleX;
                double localY = (y - BaseY) * ScaleY;
                double a = RotationDegrees * Math.PI / 180.0;
                double cos = Math.Cos(a);
                double sin = Math.Sin(a);
                return Tuple.Create(X + localX * cos - localY * sin, Y + localX * sin + localY * cos);
            }
        }

        private static class DxfAuditParser
        {
            public static DxfAuditData Parse(string dxfPath, List<string> warnings)
            {
                List<Tuple<string, string>> pairs = ReadPairs(dxfPath);
                Dictionary<string, DxfBlock> blocks = ParseBlocks(pairs);
                List<DxfEntity> entities = ParseEntitiesSection(pairs);
                DxfAuditData data = new DxfAuditData();
                foreach (DxfEntity entity in entities)
                {
                    AddEntity(data, entity, blocks, new Transform2D(), null, 0, warnings);
                }
                return data;
            }

            private static List<Tuple<string, string>> ReadPairs(string path)
            {
                string[] lines = File.ReadAllLines(path);
                List<Tuple<string, string>> pairs = new List<Tuple<string, string>>();
                for (int i = 0; i < lines.Length - 1; i += 2)
                {
                    pairs.Add(Tuple.Create(lines[i].Trim(), lines[i + 1].Trim()));
                }
                return pairs;
            }

            private static List<DxfEntity> ParseEntitiesSection(List<Tuple<string, string>> pairs)
            {
                int start = -1;
                int end = -1;
                for (int i = 0; i < pairs.Count - 1; i++)
                {
                    if (pairs[i].Item1 == "0" && pairs[i].Item2 == "SECTION" && pairs[i + 1].Item1 == "2" && pairs[i + 1].Item2 == "ENTITIES")
                    {
                        start = i + 2;
                    }
                    if (start >= 0 && pairs[i].Item1 == "0" && pairs[i].Item2 == "ENDSEC")
                    {
                        end = i;
                        break;
                    }
                }
                return start >= 0 && end > start ? ParseEntities(pairs, start, end) : new List<DxfEntity>();
            }

            private static Dictionary<string, DxfBlock> ParseBlocks(List<Tuple<string, string>> pairs)
            {
                Dictionary<string, DxfBlock> blocks = new Dictionary<string, DxfBlock>(StringComparer.OrdinalIgnoreCase);
                int start = -1;
                int end = -1;
                for (int i = 0; i < pairs.Count - 1; i++)
                {
                    if (pairs[i].Item1 == "0" && pairs[i].Item2 == "SECTION" && pairs[i + 1].Item1 == "2" && pairs[i + 1].Item2 == "BLOCKS")
                    {
                        start = i + 2;
                    }
                    if (start >= 0 && pairs[i].Item1 == "0" && pairs[i].Item2 == "ENDSEC")
                    {
                        end = i;
                        break;
                    }
                }
                if (start < 0 || end <= start) return blocks;

                int index = start;
                while (index < end)
                {
                    if (pairs[index].Item1 == "0" && pairs[index].Item2 == "BLOCK")
                    {
                        int blockHeaderEnd = index + 1;
                        DxfBlock block = new DxfBlock();
                        while (blockHeaderEnd < end && !(pairs[blockHeaderEnd].Item1 == "0"))
                        {
                            if (pairs[blockHeaderEnd].Item1 == "2") block.Name = pairs[blockHeaderEnd].Item2;
                            if (pairs[blockHeaderEnd].Item1 == "10") block.BaseX = ParseDouble(pairs[blockHeaderEnd].Item2);
                            if (pairs[blockHeaderEnd].Item1 == "20") block.BaseY = ParseDouble(pairs[blockHeaderEnd].Item2);
                            blockHeaderEnd++;
                        }
                        int blockEnd = blockHeaderEnd;
                        while (blockEnd < end && !(pairs[blockEnd].Item1 == "0" && pairs[blockEnd].Item2 == "ENDBLK"))
                        {
                            blockEnd++;
                        }
                        block.Entities = ParseEntities(pairs, blockHeaderEnd, blockEnd);
                        if (!string.IsNullOrWhiteSpace(block.Name) && !blocks.ContainsKey(block.Name))
                        {
                            blocks.Add(block.Name, block);
                        }
                        index = blockEnd + 1;
                    }
                    else
                    {
                        index++;
                    }
                }
                return blocks;
            }

            private static List<DxfEntity> ParseEntities(List<Tuple<string, string>> pairs, int start, int end)
            {
                List<DxfEntity> entities = new List<DxfEntity>();
                DxfEntity current = null;
                for (int i = start; i < end; i++)
                {
                    string code = pairs[i].Item1;
                    string value = pairs[i].Item2;
                    if (code == "0")
                    {
                        if (current != null) entities.Add(current);
                        current = new DxfEntity { Type = value };
                    }
                    else if (current != null)
                    {
                        List<string> values;
                        if (!current.Codes.TryGetValue(code, out values))
                        {
                            values = new List<string>();
                            current.Codes[code] = values;
                        }
                        values.Add(value);
                    }
                }
                if (current != null) entities.Add(current);
                return entities;
            }

            private static void AddEntity(DxfAuditData data, DxfEntity entity, Dictionary<string, DxfBlock> blocks, Transform2D transform, string blockName, int depth, List<string> warnings)
            {
                if (entity == null || string.IsNullOrWhiteSpace(entity.Type)) return;
                Increment(data.EntityTypes, entity.Type);
                string type = entity.Type.ToUpperInvariant();
                if (type == "LINE")
                {
                    Tuple<double, double> a = transform.Apply(ParseDouble(entity.Get("10")), ParseDouble(entity.Get("20")));
                    Tuple<double, double> b = transform.Apply(ParseDouble(entity.Get("11")), ParseDouble(entity.Get("21")));
                    data.Segments.Add(new DxfSegment { X1 = a.Item1, Y1 = a.Item2, X2 = b.Item1, Y2 = b.Item2 });
                }
                else if (type == "LWPOLYLINE")
                {
                    AddPolylineSegments(data, entity, transform, false);
                }
                else if (type == "TEXT" || type == "MTEXT" || type == "ATTRIB" || type == "ATTDEF")
                {
                    Tuple<double, double> p = transform.Apply(ParseDouble(entity.Get("10")), ParseDouble(entity.Get("20")));
                    string value = string.Join("", entity.GetAll("1").Concat(entity.GetAll("3")).ToArray());
                    data.Texts.Add(new DxfTextItem
                    {
                        Value = value,
                        EntityType = type,
                        Layer = entity.Get("8"),
                        BlockName = blockName ?? string.Empty,
                        X = p.Item1,
                        Y = p.Item2,
                        Rotation = ParseDouble(entity.Get("50")) + transform.RotationDegrees
                    });
                }
                else if (type == "INSERT" && depth < 4)
                {
                    string name = entity.Get("2");
                    DxfBlock block;
                    if (!string.IsNullOrWhiteSpace(name) && blocks.TryGetValue(name, out block))
                    {
                        Transform2D child = new Transform2D
                        {
                            X = transform.Apply(ParseDouble(entity.Get("10")), ParseDouble(entity.Get("20"))).Item1,
                            Y = transform.Apply(ParseDouble(entity.Get("10")), ParseDouble(entity.Get("20"))).Item2,
                            ScaleX = ParseDouble(entity.Get("41", "1")) * transform.ScaleX,
                            ScaleY = ParseDouble(entity.Get("42", "1")) * transform.ScaleY,
                            RotationDegrees = ParseDouble(entity.Get("50")) + transform.RotationDegrees,
                            BaseX = block.BaseX,
                            BaseY = block.BaseY
                        };
                        foreach (DxfEntity childEntity in block.Entities)
                        {
                            AddEntity(data, childEntity, blocks, child, name, depth + 1, warnings);
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(name))
                    {
                        warnings.Add("INSERT block not found in DXF BLOCKS section: " + name);
                    }
                }
            }

            private static void AddPolylineSegments(DxfAuditData data, DxfEntity entity, Transform2D transform, bool closed)
            {
                List<string> xs = entity.GetAll("10");
                List<string> ys = entity.GetAll("20");
                int count = Math.Min(xs.Count, ys.Count);
                List<Tuple<double, double>> points = new List<Tuple<double, double>>();
                for (int i = 0; i < count; i++)
                {
                    points.Add(transform.Apply(ParseDouble(xs[i]), ParseDouble(ys[i])));
                }
                for (int i = 0; i < points.Count - 1; i++)
                {
                    data.Segments.Add(new DxfSegment { X1 = points[i].Item1, Y1 = points[i].Item2, X2 = points[i + 1].Item1, Y2 = points[i + 1].Item2 });
                }
                if (closed && points.Count > 2)
                {
                    data.Segments.Add(new DxfSegment { X1 = points[points.Count - 1].Item1, Y1 = points[points.Count - 1].Item2, X2 = points[0].Item1, Y2 = points[0].Item2 });
                }
            }

            private static void Increment(Dictionary<string, int> map, string key)
            {
                if (string.IsNullOrWhiteSpace(key)) return;
                int value;
                map.TryGetValue(key, out value);
                map[key] = value + 1;
            }

            private static double ParseDouble(string value)
            {
                double parsed;
                return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) ? parsed : 0;
            }
        }

        private class Bounds
        {
            public double MinX = double.MaxValue;
            public double MinY = double.MaxValue;
            public double MaxX = double.MinValue;
            public double MaxY = double.MinValue;
            public bool IsValid { get { return MinX < MaxX && MinY < MaxY; } }
            public double Width { get { return MaxX - MinX; } }
            public double Height { get { return MaxY - MinY; } }
            public void Include(double x, double y)
            {
                MinX = Math.Min(MinX, x);
                MinY = Math.Min(MinY, y);
                MaxX = Math.Max(MaxX, x);
                MaxY = Math.Max(MaxY, y);
            }
            public void Expand(double margin)
            {
                MinX -= margin;
                MinY -= margin;
                MaxX += margin;
                MaxY += margin;
            }
            public static Bounds From(List<DxfSegment> segments, List<RstDetectionMarker> markers)
            {
                Bounds b = new Bounds();
                foreach (DxfSegment segment in segments)
                {
                    b.Include(segment.X1, segment.Y1);
                    b.Include(segment.X2, segment.Y2);
                }
                foreach (RstDetectionMarker marker in markers)
                {
                    b.Include(marker.X, marker.Y);
                }
                return b;
            }
        }
    }
}
