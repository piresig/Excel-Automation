using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Automation_API.Services
{
    public class MacroVariableAnalysisResult
    {
        public bool Success { get; set; }
        public bool StructuredEwgAnalysisAvailable { get; set; }
        public string MacroFile { get; set; }
        public string DrawingFile { get; set; }
        public List<MacroVariableAssignment> Variables { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Logs { get; set; }

        public MacroVariableAnalysisResult()
        {
            MacroFile = string.Empty;
            DrawingFile = string.Empty;
            Variables = new List<MacroVariableAssignment>();
            Warnings = new List<string>();
            Logs = new List<string>();
        }
    }

    public class MacroVariableAnalyzer
    {
        private static readonly Regex CandidateRegex = new Regex("%[A-Za-z0-9_][A-Za-z0-9_.-]*%", RegexOptions.Compiled);
        private readonly Dictionary<string, MacroVariableAssignment> variables = new Dictionary<string, MacroVariableAssignment>(StringComparer.OrdinalIgnoreCase);

        public MacroVariableAnalysisResult Analyze(int macroId, string macroName)
        {
            MacroVariableAnalysisResult result = new MacroVariableAnalysisResult();
            try
            {
                UserConfigurationsStore configurationStore = new UserConfigurationsStore();
                UserConfigurations configurations = configurationStore.Load();
                if (string.IsNullOrWhiteSpace(configurations.ApplicationDataFolder))
                {
                    result.Success = false;
                    result.Warnings.Add("Application Data Folder nao configurada.");
                    return result;
                }

                MacroFolderResolveResult resolved = new MacroFolderResolver(configurationStore).Resolve(configurations.ApplicationDataFolder, macroId);
                if (!resolved.Success)
                {
                    result.Success = false;
                    result.Warnings.Add(resolved.Message);
                    return result;
                }

                result.MacroFile = resolved.MacroFolder;
                AnalyzeFolder(resolved.MacroFolder, resolved.DatabasePath, result);
                result.Variables = variables.Values
                    .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                result.Success = true;
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Warnings.Add("Macro variable analysis failed: " + ex.Message);
                return result;
            }
        }

        private void AnalyzeFolder(string macroFolder, string databasePath, MacroVariableAnalysisResult result)
        {
            if (!string.IsNullOrWhiteSpace(databasePath) && File.Exists(databasePath))
            {
                AnalyzeSqlite(databasePath, result);
            }

            List<string> drawings = Directory.Exists(macroFolder)
                ? Directory.GetFiles(macroFolder, "*.*", SearchOption.AllDirectories)
                    .Where(f => string.Equals(Path.GetExtension(f), ".ewg", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(Path.GetExtension(f), ".dwg", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList()
                : new List<string>();

            if (drawings.Count == 0)
            {
                result.StructuredEwgAnalysisAvailable = true;
                result.Logs.Add("No EWG/DWG drawings found in macro folder.");
                return;
            }

            string oda = new OdaPathResolver().Resolve();
            bool anyStructured = false;
            foreach (string drawing in drawings)
            {
                result.DrawingFile = drawing;
                string warning;
                string log;
                string tempRoot = Path.Combine(Path.GetTempPath(), "EXA_MacroVariables", Guid.NewGuid().ToString("N"));
                string dxf = new OdaDxfConverter().ConvertToDxf(oda, drawing, tempRoot, out warning, out log);
                if (!string.IsNullOrWhiteSpace(log))
                {
                    result.Logs.Add(log);
                }

                if (!string.IsNullOrWhiteSpace(dxf) && File.Exists(dxf))
                {
                    anyStructured = true;
                    AnalyzeDxfTextEntities(dxf, result);
                }
                else if (!string.IsNullOrWhiteSpace(warning))
                {
                    result.Warnings.Add(warning);
                }

                AnalyzeRawFile(drawing, result, Path.GetExtension(drawing).TrimStart('.').ToLowerInvariant() + "-raw");
            }

            result.StructuredEwgAnalysisAvailable = anyStructured;
            if (!anyStructured)
            {
                result.Warnings.Add("CRITICAL_EWG_STRUCTURED_ANALYSIS_NOT_AVAILABLE: EWG/DWG files were found, but no structured DXF output was produced. Visible drawing variables may have been missed.");
            }
        }

        private void AnalyzeSqlite(string databasePath, MacroVariableAnalysisResult result)
        {
            try
            {
                using (SQLiteConnection connection = new SQLiteConnection("Data Source=" + databasePath + ";Read Only=True;"))
                {
                    connection.Open();
                    foreach (string table in GetTables(connection))
                    {
                        using (SQLiteCommand command = new SQLiteCommand("select * from " + QuoteIdentifier(table), connection))
                        using (SQLiteDataReader reader = command.ExecuteReader())
                        {
                            int row = 0;
                            while (reader.Read())
                            {
                                row++;
                                for (int i = 0; i < reader.FieldCount; i++)
                                {
                                    if (reader.IsDBNull(i)) continue;
                                    string text = Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture);
                                    if (string.IsNullOrWhiteSpace(text)) continue;
                                    AddMatches(text, "sqlite", table + "." + reader.GetName(i) + " row=" + row.ToString(CultureInfo.InvariantCulture), string.Empty, string.Empty, string.Empty, 0);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("SQLite variable scan failed: " + ex.Message);
            }
        }

        private static List<string> GetTables(SQLiteConnection connection)
        {
            List<string> tables = new List<string>();
            using (SQLiteCommand command = new SQLiteCommand("select name from sqlite_master where type in ('table','view') and name not like 'sqlite_%' order by name", connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    tables.Add(reader.GetString(0));
                }
            }

            return tables;
        }

        private static string QuoteIdentifier(string name)
        {
            return "\"" + (name ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }

        private void AnalyzeDxfTextEntities(string dxfPath, MacroVariableAnalysisResult result)
        {
            try
            {
                string[] lines = File.ReadAllLines(dxfPath);
                string entityType = string.Empty;
                string handle = string.Empty;
                string layer = string.Empty;
                bool inTextEntity = false;

                for (int i = 0; i < lines.Length - 1; i += 2)
                {
                    string code = lines[i].Trim();
                    string value = lines[i + 1];
                    if (code == "0")
                    {
                        string nextType = value.Trim();
                        inTextEntity = nextType == "TEXT" || nextType == "MTEXT" || nextType == "ATTRIB" || nextType == "ATTDEF";
                        entityType = inTextEntity ? nextType : string.Empty;
                        handle = string.Empty;
                        layer = string.Empty;
                        continue;
                    }

                    if (!inTextEntity) continue;
                    if (code == "5") handle = value.Trim();
                    else if (code == "8") layer = value.Trim();
                    else if (code == "1" || code == "3")
                    {
                        AddMatches(value, "dxf-structured", Path.GetFileName(dxfPath), entityType, handle, layer, i + 2);
                    }
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("DXF variable scan failed: " + ex.Message);
            }
        }

        private void AnalyzeRawFile(string path, MacroVariableAnalysisResult result, string source)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                string ascii = ExtractAscii(bytes);
                AddMatches(ascii, source, Path.GetFileName(path), string.Empty, string.Empty, string.Empty, 0);
                string utf16 = Encoding.Unicode.GetString(bytes);
                AddMatches(utf16, source + "-utf16", Path.GetFileName(path), string.Empty, string.Empty, string.Empty, 0);
            }
            catch (Exception ex)
            {
                result.Warnings.Add("Raw drawing variable scan failed: " + ex.Message);
            }
        }

        private static string ExtractAscii(byte[] bytes)
        {
            StringBuilder builder = new StringBuilder();
            foreach (byte b in bytes)
            {
                if (b >= 32 && b <= 126) builder.Append((char)b);
                else builder.Append(' ');
            }
            return builder.ToString();
        }

        private void AddMatches(string text, string source, string location, string entityType, string handle, string layer, int line)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (Match match in CandidateRegex.Matches(text))
            {
                string variable = match.Value;
                if (!IsValidVariable(variable)) continue;
                AddVariable(new MacroVariableAssignment
                {
                    Name = variable,
                    Value = string.Empty,
                    Source = source,
                    EntityType = entityType,
                    Handle = handle,
                    Layer = layer,
                    Line = line,
                    Warning = string.IsNullOrWhiteSpace(location) ? string.Empty : location
                });
            }
        }

        private static bool IsValidVariable(string variable)
        {
            if (string.IsNullOrWhiteSpace(variable)) return false;
            if (variable.StartsWith("%%", StringComparison.Ordinal)) return false;
            if (variable.IndexOf("%<", StringComparison.Ordinal) >= 0 || variable.IndexOf(">%", StringComparison.Ordinal) >= 0) return false;
            if (string.Equals(variable, "%%WHITESPACE%%", StringComparison.OrdinalIgnoreCase)) return false;
            string inner = variable.Substring(1, variable.Length - 2);
            return inner.Any(char.IsLetterOrDigit);
        }

        private void AddVariable(MacroVariableAssignment assignment)
        {
            MacroVariableAssignment existing;
            if (!variables.TryGetValue(assignment.Name, out existing))
            {
                variables[assignment.Name] = assignment;
                return;
            }

            if (SourcePriority(assignment.Source) < SourcePriority(existing.Source))
            {
                assignment.Value = existing.Value;
                variables[assignment.Name] = assignment;
            }
        }

        private static int SourcePriority(string source)
        {
            if (string.Equals(source, "dxf-structured", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(source, "sqlite", StringComparison.OrdinalIgnoreCase)) return 1;
            if (!string.IsNullOrWhiteSpace(source) && source.IndexOf("raw", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            return 3;
        }
    }
}
