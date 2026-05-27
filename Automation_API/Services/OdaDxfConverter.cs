using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Automation_API.Services
{
    public class OdaDxfConverter
    {
        public string ConvertToDxf(string odaExePath, string drawingFile, string tempRoot, out string warning, out string log)
        {
            warning = string.Empty;
            log = string.Empty;

            if (string.IsNullOrWhiteSpace(odaExePath) || !File.Exists(odaExePath))
            {
                warning = "ODA File Converter not found or failed; insertion base could not be extracted.";
                return null;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(drawingFile) || !File.Exists(drawingFile))
                {
                    warning = "Drawing file not found; ODA conversion could not be executed.";
                    return null;
                }

                Directory.CreateDirectory(tempRoot);
                string inputFolder = Path.Combine(tempRoot, "oda-input");
                string outputFolder = Path.Combine(tempRoot, "oda-output");
                Directory.CreateDirectory(inputFolder);
                Directory.CreateDirectory(outputFolder);

                string preparedDwg = PrepareDwgInput(drawingFile, inputFolder);
                string[] preparedInputs = Directory.GetFiles(inputFolder, "*.dwg", SearchOption.TopDirectoryOnly);
                if (!Directory.Exists(inputFolder) || preparedInputs.Length == 0)
                {
                    warning = "No DWG file prepared for ODA conversion.";
                    log = BuildPreparationLog(drawingFile, preparedDwg, inputFolder, outputFolder);
                    return null;
                }

                string version = "ACAD2018";
                string type = "DXF";
                string recurse = "0";
                string audit = "1";
                string args = Quote(inputFolder) + " " + Quote(outputFolder) + " " + version + " " + type + " " + recurse + " " + audit;

                ProcessStartInfo start = new ProcessStartInfo
                {
                    FileName = odaExePath,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(odaExePath)
                };

                int? exitCode = null;
                string stdout = string.Empty;
                string stderr = string.Empty;
                using (Process process = Process.Start(start))
                {
                    Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
                    Task<string> stderrTask = process.StandardError.ReadToEndAsync();
                    bool exited = process.WaitForExit(60000);
                    if (!exited)
                    {
                        TryKill(process);
                        warning = "ODA conversion timed out; insertion base could not be extracted.";
                    }
                    else
                    {
                        exitCode = process.ExitCode;
                    }

                    stdout = ReadTaskSafely(stdoutTask);
                    stderr = ReadTaskSafely(stderrTask);
                }

                string[] generatedFiles = Directory.Exists(outputFolder)
                    ? Directory.GetFiles(outputFolder, "*.*", SearchOption.AllDirectories)
                    : new string[0];

                log = BuildConversionLog(drawingFile, preparedDwg, inputFolder, outputFolder, args, exitCode, stdout, stderr, generatedFiles);

                string expected = Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(preparedDwg) + ".dxf");
                if (File.Exists(expected))
                {
                    log += Environment.NewLine + "DXF found: " + expected;
                    return expected;
                }

                string fallback = generatedFiles
                    .Where(f => string.Equals(Path.GetExtension(f), ".dxf", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(fallback))
                {
                    log += Environment.NewLine + "DXF found: " + fallback;
                    return fallback;
                }

                if (string.IsNullOrWhiteSpace(warning))
                {
                    warning = "ODA conversion did not generate DXF. Input file was copied as DWG but no matching output was found.";
                }

                return null;
            }
            catch (Exception ex)
            {
                warning = "ODA File Converter not found or failed; insertion base could not be extracted. " + ex.Message;
                return null;
            }
        }

        private static string PrepareDwgInput(string drawingFile, string inputFolder)
        {
            string extension = Path.GetExtension(drawingFile);
            if (!string.Equals(extension, ".ewg", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            string preparedDwg = Path.Combine(inputFolder, Path.GetFileNameWithoutExtension(drawingFile) + ".dwg");
            File.Copy(drawingFile, preparedDwg, true);
            return preparedDwg;
        }

        private static string BuildPreparationLog(string originalFile, string preparedDwg, string inputFolder, string outputFolder)
        {
            return "ODA original drawing: " + originalFile
                + Environment.NewLine + "ODA prepared DWG: " + (preparedDwg ?? string.Empty)
                + Environment.NewLine + "ODA input folder: " + inputFolder
                + Environment.NewLine + "ODA output folder: " + outputFolder;
        }

        private static string BuildConversionLog(
            string originalFile,
            string preparedDwg,
            string inputFolder,
            string outputFolder,
            string args,
            int? exitCode,
            string stdout,
            string stderr,
            string[] generatedFiles)
        {
            string files = generatedFiles == null || generatedFiles.Length == 0
                ? "(none)"
                : string.Join(Environment.NewLine, generatedFiles);

            return BuildPreparationLog(originalFile, preparedDwg, inputFolder, outputFolder)
                + Environment.NewLine + "ODA arguments: " + args
                + Environment.NewLine + "ODA exit code: " + (exitCode.HasValue ? exitCode.Value.ToString() : "(timeout or unavailable)")
                + Environment.NewLine + "ODA stdout: " + (stdout ?? string.Empty)
                + Environment.NewLine + "ODA stderr: " + (stderr ?? string.Empty)
                + Environment.NewLine + "ODA output files:" + Environment.NewLine + files;
        }

        private static string ReadTaskSafely(Task<string> task)
        {
            try
            {
                if (task == null)
                {
                    return string.Empty;
                }

                if (!task.IsCompleted)
                {
                    task.Wait(1000);
                }

                return task.IsCompleted ? task.Result : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (process != null && !process.HasExited)
                {
                    process.Kill();
                }
            }
            catch
            {
            }
        }

        private static string Quote(string value)
        {
            return "\"" + value + "\"";
        }
    }
}
