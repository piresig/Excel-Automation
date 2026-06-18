using Automation_API.Comandos;
using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Automation_API.Services
{
    public class SymbolPreviewDiagnosticService
    {
        private const string LogFileName = "symbol-preview-diagnostic.log";

        public SymbolPreviewDiagnosticResult DiagnoseSymbolPreview(string symbolCode)
        {
            SymbolPreviewDiagnosticResult result = new SymbolPreviewDiagnosticResult();
            result.SymbolCode = CleanSymbolCode(symbolCode);

            try
            {
                result.Logs.Add("Starting symbol preview diagnostic.");
                if (string.IsNullOrWhiteSpace(result.SymbolCode))
                {
                    result.ErrorMessage = "symbolCode was not provided.";
                    result.Warnings.Add(result.ErrorMessage);
                    WriteLog(result);
                    return result;
                }

                ResolveApplicationDataFolder(result);
                ResolveDrawing(result);
                ProbeOda(result);
                ConvertDrawing(result);
                ReadDxf(result);

                result.Success = result.DwgExists && result.OdaAvailable && result.ConversionSuccess && result.ReaderSuccess;
                if (!result.Success && string.IsNullOrWhiteSpace(result.ErrorMessage))
                {
                    result.ErrorMessage = BuildFailureMessage(result);
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
                result.Warnings.Add("Symbol preview diagnostic failed: " + ex.Message);
            }
            finally
            {
                WriteLog(result);
            }

            return result;
        }

        private static void ResolveApplicationDataFolder(SymbolPreviewDiagnosticResult result)
        {
            List<string> candidates = new List<string>();
            AddCandidate(candidates, AppPaths.GetSavedApplicationDataFolder());

            try
            {
                UserConfigurations configurations = new UserConfigurationsStore().Load();
                AddCandidate(candidates, configurations == null ? null : configurations.ApplicationDataFolder);
            }
            catch (Exception ex)
            {
                result.Warnings.Add("User configuration load failed: " + ex.Message);
            }

            AddCandidate(candidates, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "SOLIDWORKS Electrical 2025"));

            foreach (string candidate in candidates)
            {
                result.Logs.Add("ApplicationDataFolder candidate: " + candidate + " exists=" + Directory.Exists(candidate));
                if (Directory.Exists(candidate))
                {
                    result.ApplicationDataFolder = candidate;
                    result.BlockFolder = Path.Combine(candidate, "Block");
                    result.Logs.Add("ApplicationDataFolder resolved: " + result.ApplicationDataFolder);
                    return;
                }
            }

            result.ApplicationDataFolder = candidates.FirstOrDefault() ?? string.Empty;
            result.BlockFolder = string.IsNullOrWhiteSpace(result.ApplicationDataFolder)
                ? string.Empty
                : Path.Combine(result.ApplicationDataFolder, "Block");
            result.Warnings.Add("Application Data Folder not found.");
        }

        private static void ResolveDrawing(SymbolPreviewDiagnosticResult result)
        {
            if (string.IsNullOrWhiteSpace(result.BlockFolder))
            {
                result.Warnings.Add("Block folder could not be resolved.");
                return;
            }

            string[] extensions = { ".dwg", ".DWG", ".ewg", ".EWG" };
            foreach (string extension in extensions)
            {
                string candidate = Path.Combine(result.BlockFolder, result.SymbolCode + extension);
                result.Logs.Add("Drawing candidate: " + candidate + " exists=" + File.Exists(candidate));
                if (!File.Exists(candidate))
                {
                    continue;
                }

                result.ExpectedDwgPath = candidate;
                result.SelectedDwgPath = candidate;
                result.DwgExists = true;
                FileInfo file = new FileInfo(candidate);
                result.DwgFileSize = file.Length;
                result.DwgLastWriteTime = file.LastWriteTime;
                result.Logs.Add("Drawing resolved: " + candidate);
                return;
            }

            result.ExpectedDwgPath = Path.Combine(result.BlockFolder, result.SymbolCode + ".dwg");
            result.SelectedDwgPath = string.Empty;
            result.DwgExists = false;
            result.Warnings.Add("Symbol DWG/EWG not found.");
        }

        private static void ProbeOda(SymbolPreviewDiagnosticResult result)
        {
            Stopwatch watch = Stopwatch.StartNew();
            string oda = new OdaPathResolver().Resolve();
            watch.Stop();

            result.OdaExecutablePath = oda ?? string.Empty;
            result.SelectedOdaPath = result.OdaExecutablePath;
            result.OdaAvailable = !string.IsNullOrWhiteSpace(oda) && File.Exists(oda);
            if (!result.OdaAvailable)
            {
                result.OdaVersionOrProbeResult = "ODA File Converter not found.";
                result.Warnings.Add(result.OdaVersionOrProbeResult);
                result.Logs.Add("ODA probe elapsedMs=" + watch.ElapsedMilliseconds);
                return;
            }

            FileInfo file = new FileInfo(oda);
            result.OdaVersionOrProbeResult = "found; size=" + file.Length.ToString(CultureInfo.InvariantCulture)
                + "; lastWriteTime=" + file.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            result.Logs.Add("ODA File Converter found: " + oda);
            result.Logs.Add("ODA probe result: " + result.OdaVersionOrProbeResult);
        }

        private static void ConvertDrawing(SymbolPreviewDiagnosticResult result)
        {
            if (!result.DwgExists || !result.OdaAvailable)
            {
                result.ConversionSuccess = false;
                result.ConversionMessage = "Conversion skipped because DWG/EWG or ODA is unavailable.";
                result.Logs.Add(result.ConversionMessage);
                return;
            }

            string conversionRoot = Path.Combine(Path.GetTempPath(), "Automation_API_SymbolPreview_" + result.SymbolCode + "_" + Guid.NewGuid().ToString("N"));
            string warning;
            string log;
            Stopwatch watch = Stopwatch.StartNew();
            string dxf = new OdaDxfConverter().ConvertToDxf(result.OdaExecutablePath, result.ExpectedDwgPath, conversionRoot, out warning, out log);
            watch.Stop();

            result.ConversionElapsedMs = watch.ElapsedMilliseconds;
            result.DxfOutputPath = dxf ?? string.Empty;
            result.ConversionSuccess = !string.IsNullOrWhiteSpace(dxf) && File.Exists(dxf);
            result.ConversionMessage = result.ConversionSuccess ? "ODA conversion generated DXF." : "ODA conversion did not generate DXF.";
            if (!string.IsNullOrWhiteSpace(warning))
            {
                result.Warnings.Add(warning);
                result.ConversionMessage += " " + warning;
            }

            if (!string.IsNullOrWhiteSpace(log))
            {
                result.Logs.Add(Summarize(log, 4000));
            }

            UpdateDxfFileInfo(result);
        }

        private static void ReadDxf(SymbolPreviewDiagnosticResult result)
        {
            if (!result.ConversionSuccess || string.IsNullOrWhiteSpace(result.DxfOutputPath) || !File.Exists(result.DxfOutputPath))
            {
                result.ReaderSuccess = false;
                result.Warnings.Add("DXF reader skipped because conversion output is unavailable.");
                return;
            }

            Stopwatch watch = Stopwatch.StartNew();
            try
            {
                DxfGeometryInfo info = new DxfGeometryReader().Read(result.DxfOutputPath);
                result.Warnings.AddRange(info.Warnings);
                result.BoundingBox = ToBoundingBox(info.PageLimits);
                result.GeometrySource = result.BoundingBox.IsKnown ? info.PageLimits.Source : "DXF reader";

                EntityScan scan = ScanEntities(result.DxfOutputPath);
                result.EntityCount = scan.EntityCount;
                result.EntityTypes = scan.EntityTypes;
                result.SampleEntities = scan.SampleEntities;
                result.Warnings.AddRange(scan.Warnings);

                result.ReaderSuccess = result.BoundingBox.IsKnown || result.EntityCount >= 0;
                if (!result.BoundingBox.IsKnown)
                {
                    result.Warnings.Add("Current DXF reader did not expose a valid bounding box for this symbol.");
                }
            }
            catch (Exception ex)
            {
                result.ReaderSuccess = false;
                result.ErrorMessage = "DXF reader failed: " + ex.Message;
                result.Warnings.Add(result.ErrorMessage);
            }
            finally
            {
                watch.Stop();
                result.ReaderElapsedMs = watch.ElapsedMilliseconds;
            }
        }

        private static EntityScan ScanEntities(string dxfPath)
        {
            EntityScan scan = new EntityScan();
            string[] lines = File.ReadAllLines(dxfPath);
            bool inEntities = false;
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                string value = lines[i + 1].Trim();

                if (code == "0" && string.Equals(value, "SECTION", StringComparison.OrdinalIgnoreCase))
                {
                    string section = TryReadPairValue(lines, i + 2, "2");
                    inEntities = string.Equals(section, "ENTITIES", StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                if (code == "0" && string.Equals(value, "ENDSEC", StringComparison.OrdinalIgnoreCase))
                {
                    inEntities = false;
                    continue;
                }

                if (!inEntities || code != "0" || string.Equals(value, "SEQEND", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string type = value;
                if (!counts.ContainsKey(type))
                {
                    counts[type] = 0;
                }

                counts[type]++;
                if (scan.SampleEntities.Count < 12)
                {
                    string layer = TryReadEntityLayer(lines, i + 2);
                    scan.SampleEntities.Add(string.IsNullOrWhiteSpace(layer) ? type : type + " layer=" + layer);
                }
            }

            scan.EntityCount = counts.Values.Sum();
            scan.EntityTypes = counts
                .OrderByDescending(item => item.Value)
                .ThenBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .Select(item => new SymbolPreviewEntityTypeCount { Type = item.Key, Count = item.Value })
                .ToList();

            if (scan.EntityCount == 0)
            {
                scan.Warnings.Add("No drawable entities found in DXF ENTITIES section.");
            }

            return scan;
        }

        private static string TryReadEntityLayer(string[] lines, int start)
        {
            for (int i = start; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                if (code == "0")
                {
                    return string.Empty;
                }

                if (code == "8")
                {
                    return lines[i + 1].Trim();
                }
            }

            return string.Empty;
        }

        private static string TryReadPairValue(string[] lines, int start, string expectedCode)
        {
            for (int i = start; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                if (code == "0")
                {
                    return string.Empty;
                }

                if (code == expectedCode)
                {
                    return lines[i + 1].Trim();
                }
            }

            return string.Empty;
        }

        private static BoundingBoxInfo ToBoundingBox(PageLimitsInfo limits)
        {
            if (limits == null || !limits.IsKnown)
            {
                return new BoundingBoxInfo { Source = "DXF", IsKnown = false };
            }

            return new BoundingBoxInfo
            {
                MinX = limits.MinX,
                MinY = limits.MinY,
                MaxX = limits.MaxX,
                MaxY = limits.MaxY,
                Source = limits.Source,
                IsKnown = true
            };
        }

        private static void UpdateDxfFileInfo(SymbolPreviewDiagnosticResult result)
        {
            result.DxfExists = !string.IsNullOrWhiteSpace(result.DxfOutputPath) && File.Exists(result.DxfOutputPath);
            if (!result.DxfExists)
            {
                return;
            }

            FileInfo file = new FileInfo(result.DxfOutputPath);
            result.DxfFileSize = file.Length;
            result.DxfLastWriteTime = file.LastWriteTime;
        }

        private static string BuildFailureMessage(SymbolPreviewDiagnosticResult result)
        {
            if (!result.DwgExists)
            {
                return "Symbol DWG/EWG not found.";
            }

            if (!result.OdaAvailable)
            {
                return "ODA File Converter not found.";
            }

            if (!result.ConversionSuccess)
            {
                return "ODA conversion failed.";
            }

            if (!result.ReaderSuccess)
            {
                return "DXF reader failed or found no usable geometry.";
            }

            return "Symbol preview diagnostic finished with warnings.";
        }

        private static void WriteLog(SymbolPreviewDiagnosticResult result)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);

                string path = Path.Combine(folder, LogFileName);
                List<string> lines = new List<string>
                {
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----",
                    "success=" + result.Success,
                    "symbolCode=" + result.SymbolCode,
                    "applicationDataFolder=" + result.ApplicationDataFolder,
                    "blockFolder=" + result.BlockFolder,
                    "expectedDwgPath=" + result.ExpectedDwgPath,
                    "selectedDwgPath=" + result.SelectedDwgPath,
                    "dwgExists=" + result.DwgExists,
                    "dwgFileSize=" + result.DwgFileSize,
                    "dwgLastWriteTime=" + FormatDate(result.DwgLastWriteTime),
                    "odaAvailable=" + result.OdaAvailable,
                    "odaExecutablePath=" + result.OdaExecutablePath,
                    "selectedOdaPath=" + result.SelectedOdaPath,
                    "odaVersionOrProbeResult=" + result.OdaVersionOrProbeResult,
                    "dxfOutputPath=" + result.DxfOutputPath,
                    "dxfExists=" + result.DxfExists,
                    "dxfFileSize=" + result.DxfFileSize,
                    "dxfLastWriteTime=" + FormatDate(result.DxfLastWriteTime),
                    "conversionSuccess=" + result.ConversionSuccess,
                    "conversionElapsedMs=" + result.ConversionElapsedMs,
                    "conversionMessage=" + result.ConversionMessage,
                    "readerSuccess=" + result.ReaderSuccess,
                    "readerElapsedMs=" + result.ReaderElapsedMs,
                    "entityCount=" + result.EntityCount,
                    "entityTypes=" + string.Join(", ", result.EntityTypes.Select(item => item.Type + ":" + item.Count)),
                    "sampleEntities=" + string.Join(" | ", result.SampleEntities),
                    "boundingBox=" + FormatBoundingBox(result.BoundingBox),
                    "geometrySource=" + result.GeometrySource,
                    "warnings=" + string.Join(" | ", result.Warnings),
                    "errorMessage=" + result.ErrorMessage,
                    "logs=" + string.Join(Environment.NewLine, result.Logs.Select(line => "  " + line)),
                    string.Empty
                };

                File.AppendAllText(path, string.Join(Environment.NewLine, lines));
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

            return box.MinX.ToString(CultureInfo.InvariantCulture) + ","
                + box.MinY.ToString(CultureInfo.InvariantCulture) + " - "
                + box.MaxX.ToString(CultureInfo.InvariantCulture) + ","
                + box.MaxY.ToString(CultureInfo.InvariantCulture)
                + " source=" + box.Source;
        }

        private static string FormatDate(DateTime? date)
        {
            return date.HasValue ? date.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : string.Empty;
        }

        private static string Summarize(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            {
                return value ?? string.Empty;
            }

            return value.Substring(0, maxLength) + "... (truncated)";
        }

        private static void AddCandidate(List<string> candidates, string value)
        {
            if (!string.IsNullOrWhiteSpace(value) && !candidates.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                candidates.Add(value);
            }
        }

        private static string CleanSymbolCode(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private class EntityScan
        {
            public int EntityCount { get; set; }
            public List<SymbolPreviewEntityTypeCount> EntityTypes { get; set; }
            public List<string> SampleEntities { get; set; }
            public List<string> Warnings { get; set; }

            public EntityScan()
            {
                EntityTypes = new List<SymbolPreviewEntityTypeCount>();
                SampleEntities = new List<string>();
                Warnings = new List<string>();
            }
        }
    }
}
