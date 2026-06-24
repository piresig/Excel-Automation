using Automation_API.Domain;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Automation_API.Services
{
    public class MacroGeometryAnalyzer
    {
        public MacroGeometryResult Analyze(int macroId, string macroName, string macroPath, string databasePath)
        {
            MacroGeometryResult result = new MacroGeometryResult
            {
                MacroPath = macroPath,
                Source = "analysis",
                Message = "Analise iniciada."
            };
            result.Logs.Add("Starting macro geometry analysis.");

            string workingFolder = null;
            string analyzedFolder = macroPath;

            try
            {
                if (File.Exists(macroPath) && string.Equals(Path.GetExtension(macroPath), ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    workingFolder = Path.Combine(Path.GetTempPath(), "Automation_API_Macro_" + Guid.NewGuid().ToString("N"));
                    ZipFile.ExtractToDirectory(macroPath, workingFolder);
                    analyzedFolder = workingFolder;
                    result.Logs.Add("Macro ZIP extracted to: " + workingFolder);
                }

                if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
                {
                    databasePath = Directory.Exists(analyzedFolder)
                        ? Directory.GetFiles(analyzedFolder, "tew_macro_data.sqlite", SearchOption.AllDirectories).FirstOrDefault()
                        : null;
                }

                ReadSqlite(macroId, macroName, analyzedFolder, databasePath, result);
                ReadDrawing(analyzedFolder, result);
                ComputeOffsets(result);

                result.Success = result.BoundingBox.IsKnown;
                result.Message = result.Success
                    ? "Geometria analisada com sucesso."
                    : "Geometria analisada com warnings; bounding box nao foi obtida.";
            }
            catch (Exception ex)
            {
                result.Warnings.Add("Macro geometry analysis failed: " + ex.Message);
                result.Message = "Falha ao analisar geometria da macro.";
            }
            finally
            {
                TryDelete(workingFolder);
            }

            return result;
        }

        private static void ReadSqlite(int macroId, string macroName, string macroFolder, string databasePath, MacroGeometryResult result)
        {
            if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            {
                result.Warnings.Add("tew_macro_data.sqlite not found; bounding box could not be extracted from SQLite.");
                return;
            }

            try
            {
                result.Logs.Add("Reading SQLite geometry: " + databasePath);
                SqliteMacroGeometryReader reader = new SqliteMacroGeometryReader();
                BoundingBoxInfo box = reader.ReadBoundingBox(databasePath, result.Warnings);
                result.BoundingBox = box;
                if (box.IsKnown)
                {
                    result.Logs.Add("SQLite bounding box calculated: " + box.MinX + "," + box.MinY + " - " + box.MaxX + "," + box.MaxY);
                    double? gridWidth;
                    double? gridHeight;
                    reader.ReadSourceGrid(databasePath, out gridWidth, out gridHeight);
                    result.Geometry = new MacroGeometry
                    {
                        MacroId = macroId,
                        MacroName = macroName ?? string.Empty,
                        MacroFolder = macroFolder,
                        DatabasePath = databasePath,
                        MinX = box.MinX,
                        MinY = box.MinY,
                        MaxX = box.MaxX,
                        MaxY = box.MaxY,
                        SourcePageGridWidth = gridWidth,
                        SourcePageGridHeight = gridHeight,
                        Source = "sqlite"
                    };
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("SQLite failed; bounding box could not be extracted. " + ex.Message);
                result.Warnings.Add("bounding box could not be extracted because SQLite native dependency failed.");
                result.Logs.Add(BuildSQLiteNativeDiagnostic(databasePath));
                result.BoundingBox = new BoundingBoxInfo { Source = "SQLITE", IsKnown = false };
            }
        }

        private static string BuildSQLiteNativeDiagnostic(string databasePath)
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory ?? string.Empty;
            string assemblyLocation = Assembly.GetExecutingAssembly().Location ?? string.Empty;
            string assemblyDirectory = string.IsNullOrWhiteSpace(assemblyLocation) ? string.Empty : Path.GetDirectoryName(assemblyLocation);
            string[] candidates = new[]
            {
                Path.Combine(baseDirectory, "SQLite.Interop.dll"),
                Path.Combine(baseDirectory, "x64", "SQLite.Interop.dll"),
                Path.Combine(baseDirectory, "x86", "SQLite.Interop.dll"),
                string.IsNullOrWhiteSpace(assemblyDirectory) ? string.Empty : Path.Combine(assemblyDirectory, "SQLite.Interop.dll"),
                string.IsNullOrWhiteSpace(assemblyDirectory) ? string.Empty : Path.Combine(assemblyDirectory, "x64", "SQLite.Interop.dll"),
                string.IsNullOrWhiteSpace(assemblyDirectory) ? string.Empty : Path.Combine(assemblyDirectory, "x86", "SQLite.Interop.dll")
            };

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("SQLite native dependency diagnostic:");
            builder.AppendLine("Environment.Is64BitProcess=" + Environment.Is64BitProcess);
            builder.AppendLine("AppDomain.CurrentDomain.BaseDirectory=" + baseDirectory);
            builder.AppendLine("Assembly location=" + assemblyLocation);
            builder.AppendLine("Macro SQLite database=" + (databasePath ?? string.Empty));
            builder.AppendLine("PATH=" + (Environment.GetEnvironmentVariable("PATH") ?? string.Empty));
            builder.AppendLine("SQLite.Interop.dll candidate paths:");
            foreach (string candidate in candidates.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                builder.AppendLine(" - " + candidate + " exists=" + File.Exists(candidate));
            }

            return builder.ToString();
        }

        private static void ReadDrawing(string macroFolder, MacroGeometryResult result)
        {
            if (string.IsNullOrWhiteSpace(macroFolder) || !Directory.Exists(macroFolder))
            {
                result.Warnings.Add("Macro folder not found; drawing file could not be located.");
                return;
            }

            string drawingsFolder = Path.Combine(macroFolder, "Drawings");
            string drawing = Directory.Exists(drawingsFolder)
                ? Directory.GetFiles(drawingsFolder, "*.*", SearchOption.AllDirectories)
                    .FirstOrDefault(f => IsDrawing(f))
                : Directory.GetFiles(macroFolder, "*.*", SearchOption.AllDirectories)
                    .FirstOrDefault(f => IsDrawing(f));

            result.DrawingFile = drawing;
            if (string.IsNullOrWhiteSpace(drawing))
            {
                result.Warnings.Add("EWG/DWG drawing file not found.");
                return;
            }

            result.Logs.Add("Drawing file found: " + drawing);
            string oda = new OdaPathResolver().Resolve();
            if (string.IsNullOrWhiteSpace(oda))
            {
                result.Warnings.Add("ODA File Converter not found or failed; insertion base could not be extracted.");
                return;
            }

            result.Logs.Add("ODA File Converter found: " + oda);
            string conversionRoot = Path.Combine(Path.GetTempPath(), "Automation_API_ODA_" + Guid.NewGuid().ToString("N"));
            string warning;
            string log;
            string dxf = null;
            try
            {
                dxf = new OdaDxfConverter().ConvertToDxf(oda, drawing, conversionRoot, out warning, out log);
                if (!string.IsNullOrWhiteSpace(log))
                {
                    result.Logs.Add(log);
                }

                if (!string.IsNullOrWhiteSpace(warning))
                {
                    result.Warnings.Add(warning);
                }

                if (string.IsNullOrWhiteSpace(dxf))
                {
                    return;
                }

                result.Logs.Add("DXF generated: " + dxf);
                DxfGeometryInfo dxfInfo = new DxfGeometryReader().Read(dxf);
                result.Warnings.AddRange(dxfInfo.Warnings);
                result.InsertionBase = dxfInfo.InsertionBase;
                result.PageLimits = dxfInfo.PageLimits;
                if (result.InsertionBase.IsKnown)
                {
                    result.Logs.Add("$INSBASE found: " + result.InsertionBase.X + "," + result.InsertionBase.Y + "," + result.InsertionBase.Z);
                }

                if (result.PageLimits.IsKnown)
                {
                    result.Logs.Add("Page limits found: " + result.PageLimits.MinX + "," + result.PageLimits.MinY + " - " + result.PageLimits.MaxX + "," + result.PageLimits.MaxY);
                }
            }
            finally
            {
                TryDelete(conversionRoot);
            }
        }

        private static void ComputeOffsets(MacroGeometryResult result)
        {
            if (!result.BoundingBox.IsKnown || !result.InsertionBase.IsKnown)
            {
                result.OffsetFromInsertion = new OffsetFromInsertionInfo { IsKnown = false };
                return;
            }

            double minX = result.BoundingBox.MinX - result.InsertionBase.X;
            double minY = result.BoundingBox.MinY - result.InsertionBase.Y;
            double maxX = result.BoundingBox.MaxX - result.InsertionBase.X;
            double maxY = result.BoundingBox.MaxY - result.InsertionBase.Y;
            result.OffsetFromInsertion = new OffsetFromInsertionInfo
            {
                MinX = minX,
                MinY = minY,
                MaxX = maxX,
                MaxY = maxY,
                CenterX = (minX + maxX) / 2.0,
                CenterY = (minY + maxY) / 2.0,
                IsKnown = true
            };
            result.Logs.Add("Offsets from insertion calculated.");
        }

        private static bool IsDrawing(string file)
        {
            string extension = Path.GetExtension(file);
            return string.Equals(extension, ".ewg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase);
        }

        private static void TryDelete(string folder)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            catch
            {
            }
        }
    }
}
