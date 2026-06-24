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
        private static readonly Regex CandidateRegex = new Regex(@"%[\p{L}0-9_][\p{L}0-9_.-]*%", RegexOptions.Compiled);
        private readonly Dictionary<string, MacroVariableAssignment> variables = new Dictionary<string, MacroVariableAssignment>(StringComparer.OrdinalIgnoreCase);
        private readonly List<SymbolComponentInfo> symbolComponents = new List<SymbolComponentInfo>();
        private readonly Dictionary<string, SymbolComponentInfo> variableComponentHints = new Dictionary<string, SymbolComponentInfo>(StringComparer.OrdinalIgnoreCase);

        public MacroVariableAnalysisResult Analyze(int macroId, string macroName)
        {
            MacroVariableAnalysisResult result = new MacroVariableAnalysisResult();
            variables.Clear();
            symbolComponents.Clear();
            variableComponentHints.Clear();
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
                    AnalyzeComponentSymbolVariableRows(connection, result);
                    AnalyzeBuildOfMaterialVariableRows(connection, result);
                    foreach (string table in GetTables(connection))
                    {
                        using (SQLiteCommand command = new SQLiteCommand("select * from " + QuoteIdentifier(table), connection))
                        using (SQLiteDataReader reader = command.ExecuteReader())
                        {
                            int row = 0;
                            while (reader.Read())
                            {
                                row++;
                                Dictionary<string, string> rowValues = ReadRowValues(reader);
                                string componentTag = FindBestRowValue(rowValues, "tag", "mark", "designation", "designacao", "designação", "equip", "symboltag", "componenttag");
                                string componentName = FindBestRowValue(rowValues, "name", "nom", "description", "descricao", "descrição", "symbol", "component", "libelle", "label");
                                for (int i = 0; i < reader.FieldCount; i++)
                                {
                                    if (reader.IsDBNull(i)) continue;
                                    string text = Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture);
                                    if (string.IsNullOrWhiteSpace(text)) continue;
                                    AddMatches(text, "sqlite", table + "." + reader.GetName(i) + " row=" + row.ToString(CultureInfo.InvariantCulture), string.Empty, string.Empty, string.Empty, 0, componentTag, componentName, string.Empty);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("SQLite variable scan failed: " + ex.Message);
                AnalyzeRawFile(databasePath, result, "sqlite-raw-fallback");
            }
        }

        private void AnalyzeComponentSymbolVariableRows(SQLiteConnection connection, MacroVariableAnalysisResult result)
        {
            try
            {
                List<string> tables = GetTables(connection);
                if (!tables.Contains("tew_symbol", StringComparer.OrdinalIgnoreCase)
                    || !tables.Contains("tew_component", StringComparer.OrdinalIgnoreCase))
                {
                    return;
                }

                List<string> symbolColumns = GetColumns(connection, "tew_symbol");
                List<string> componentColumns = GetColumns(connection, "tew_component");
                if (!symbolColumns.Contains("sym_com_id", StringComparer.OrdinalIgnoreCase)
                    || !symbolColumns.Contains("sym_blockname", StringComparer.OrdinalIgnoreCase)
                    || !componentColumns.Contains("com_id", StringComparer.OrdinalIgnoreCase))
                {
                    return;
                }

                List<string> componentValueColumns = componentColumns
                    .Where(c => c.StartsWith("com_value", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(c, "com_tag", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(c, "com_tagroot", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(c, "com_tagpath", StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                string selectComponentValues = string.Join(", ", componentValueColumns.Select(c => "c." + QuoteIdentifier(c)));
                string sql = "select s.sym_id, s.sym_blockname, s.sym_handle, s.sym_posx, s.sym_posy, c.com_id, c.com_tagroot, c.com_tagorderno"
                    + (string.IsNullOrWhiteSpace(selectComponentValues) ? string.Empty : ", " + selectComponentValues)
                    + " from tew_symbol s left join tew_component c on c.com_id = s.sym_com_id order by s.sym_id";

                using (SQLiteCommand command = new SQLiteCommand(sql, connection))
                using (SQLiteDataReader reader = command.ExecuteReader())
                {
                    int row = 0;
                    while (reader.Read())
                    {
                        row++;
                        string rawComponentTag = ReadString(reader, "com_tag");
                        string componentTagRoot = ReadString(reader, "com_tagroot");
                        string componentTagOrder = ReadString(reader, "com_tagorderno");
                        string componentTag = ResolveComponentTag(rawComponentTag, componentTagRoot, componentTagOrder, string.Empty);
                        string symbolBlockName = CleanComponentIdentity(ReadString(reader, "sym_blockname"));
                        string symbolHandle = ReadString(reader, "sym_handle");
                        double posX = ReadDouble(reader, "sym_posx");
                        double posY = ReadDouble(reader, "sym_posy");
                        string locationBase = "tew_symbol/tew_component row=" + row.ToString(CultureInfo.InvariantCulture);

                        if (!string.IsNullOrWhiteSpace(componentTag) || !string.IsNullOrWhiteSpace(symbolBlockName))
                        {
                            symbolComponents.Add(new SymbolComponentInfo
                            {
                                ComponentTag = componentTag,
                                ComponentName = symbolBlockName,
                                Handle = symbolHandle,
                                X = posX,
                                Y = posY
                            });
                        }

                        foreach (string column in componentValueColumns)
                        {
                            string value = ReadString(reader, column);
                            if (string.IsNullOrWhiteSpace(value))
                            {
                                continue;
                            }

                                                        string valueComponentTag = ResolveComponentTag(rawComponentTag, componentTagRoot, componentTagOrder, value);
                            RememberVariableComponentHints(value, valueComponentTag, symbolBlockName, symbolHandle, posX, posY);
                            AddMatches(value, "sqlite-component", locationBase + " " + column, string.Empty, symbolHandle, string.Empty, 0, valueComponentTag, symbolBlockName, string.Empty);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("SQLite component-symbol scan failed: " + ex.Message);
            }
        }

        private void AnalyzeBuildOfMaterialVariableRows(SQLiteConnection connection, MacroVariableAnalysisResult result)
        {
            try
            {
                List<string> tables = GetTables(connection);
                if (!tables.Contains("tew_buildofmaterial", StringComparer.OrdinalIgnoreCase)
                    || !tables.Contains("tew_component", StringComparer.OrdinalIgnoreCase))
                {
                    return;
                }

                List<string> bomColumns = GetColumns(connection, "tew_buildofmaterial");
                List<string> componentColumns = GetColumns(connection, "tew_component");
                List<string> symbolColumns = tables.Contains("tew_symbol", StringComparer.OrdinalIgnoreCase)
                    ? GetColumns(connection, "tew_symbol")
                    : new List<string>();

                if (!bomColumns.Contains("bom_objectid", StringComparer.OrdinalIgnoreCase)
                    || !componentColumns.Contains("com_id", StringComparer.OrdinalIgnoreCase))
                {
                    return;
                }

                List<string> variableColumns = new List<string>();
                foreach (string candidate in new[] { "bom_manufacturer", "bom_reference", "bom_value1", "bom_value2", "bom_value3", "bom_value4", "bom_value5", "bom_value6", "bom_value7" })
                {
                    if (bomColumns.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                    {
                        variableColumns.Add(candidate);
                    }
                }

                if (variableColumns.Count == 0)
                {
                    return;
                }

                string selectVariables = string.Join(", ", variableColumns.Select(c => "b." + QuoteIdentifier(c)));
                string selectSymbol = symbolColumns.Contains("sym_blockname", StringComparer.OrdinalIgnoreCase)
                    ? ", s.sym_blockname, s.sym_handle, s.sym_posx, s.sym_posy"
                    : ", '' as sym_blockname, '' as sym_handle, 0 as sym_posx, 0 as sym_posy";
                string joinSymbol = symbolColumns.Contains("sym_com_id", StringComparer.OrdinalIgnoreCase)
                    ? " left join tew_symbol s on s.sym_com_id = c.com_id"
                    : string.Empty;

                string sql = "select b.bom_id, b.bom_objectid, c.com_tag, c.com_tagroot, c.com_tagorderno"
                    + selectSymbol
                    + ", " + selectVariables
                    + " from tew_buildofmaterial b left join tew_component c on c.com_id = b.bom_objectid"
                    + joinSymbol
                    + " order by b.bom_id";

                using (SQLiteCommand command = new SQLiteCommand(sql, connection))
                using (SQLiteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string rawComponentTag = ReadString(reader, "com_tag");
                        string componentTagRoot = ReadString(reader, "com_tagroot");
                        string componentTagOrder = ReadString(reader, "com_tagorderno");
                        string symbolBlockName = CleanComponentIdentity(ReadString(reader, "sym_blockname"));
                        string symbolHandle = ReadString(reader, "sym_handle");
                        double posX = ReadDouble(reader, "sym_posx");
                        double posY = ReadDouble(reader, "sym_posy");
                        string locationBase = "tew_buildofmaterial bom_id=" + ReadString(reader, "bom_id");

                        foreach (string column in variableColumns)
                        {
                            string value = ReadString(reader, column);
                            if (string.IsNullOrWhiteSpace(value))
                            {
                                continue;
                            }

                            string componentTag = ResolveComponentTag(rawComponentTag, componentTagRoot, componentTagOrder, value);
                            RememberVariableComponentHints(value, componentTag, symbolBlockName, symbolHandle, posX, posY);
                            AddMatches(value, "sqlite-bom", locationBase + " " + column, string.Empty, symbolHandle, string.Empty, 0, componentTag, symbolBlockName, string.Empty);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("SQLite BOM variable scan failed: " + ex.Message);
            }
        }

        private static List<string> GetColumns(SQLiteConnection connection, string table)
        {
            List<string> columns = new List<string>();
            using (SQLiteCommand command = new SQLiteCommand("pragma table_info(" + QuoteIdentifier(table) + ")", connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    columns.Add(Convert.ToString(reader["name"], CultureInfo.InvariantCulture));
                }
            }

            return columns;
        }

        private static string ReadString(SQLiteDataReader reader, string column)
        {
            try
            {
                int ordinal = reader.GetOrdinal(column);
                if (ordinal < 0 || reader.IsDBNull(ordinal))
                {
                    return string.Empty;
                }

                return Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static double ReadDouble(SQLiteDataReader reader, string column)
        {
            try
            {
                int ordinal = reader.GetOrdinal(column);
                if (ordinal < 0 || reader.IsDBNull(ordinal))
                {
                    return 0;
                }

                return Convert.ToDouble(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
            }
            catch
            {
                return 0;
            }
        }

        private static string ResolveComponentTag(string rawTag, string rawRoot, string rawOrder, string variableText)
        {
            string tag = CleanComponentIdentity(rawTag);
            if (!string.IsNullOrWhiteSpace(tag))
            {
                return tag;
            }

            string root = CleanComponentIdentity(rawRoot);
            if (string.IsNullOrWhiteSpace(root))
            {
                return string.Empty;
            }

            int index = ExtractTrailingIndexFromVariable(variableText);
            if (index <= 0)
            {
                int.TryParse((rawOrder ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out index);
            }

            return index > 0 ? root + index.ToString(CultureInfo.InvariantCulture) : root;
        }

        private static int ExtractTrailingIndexFromVariable(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return 0;
            }

            foreach (Match match in CandidateRegex.Matches(text))
            {
                string inner = RemoveDiacritics(match.Value.Trim('%')).ToUpperInvariant();
                Match number = Regex.Match(inner, @"(\d+)$");
                if (number.Success && int.TryParse(number.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
                {
                    return index;
                }
            }

            return 0;
        }

        private static string CleanComponentIdentity(string value)
        {
            string text = (value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            if (CandidateRegex.IsMatch(text))
            {
                return string.Empty;
            }

            return text.Length > 120 ? text.Substring(0, 120).Trim() : text;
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
                double? x = null;
                double? y = null;
                int lineNumber = 0;
                List<string> textParts = new List<string>();

                Action flushEntity = () =>
                {
                    if (!inTextEntity || textParts.Count == 0)
                    {
                        return;
                    }

                    string text = string.Join(" ", textParts.Where(part => !string.IsNullOrWhiteSpace(part)));
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        return;
                    }

                    SymbolComponentInfo nearest = ResolveNearestSymbolComponent(x, y, handle);
                    AddMatches(
                        text,
                        "dxf-structured",
                        Path.GetFileName(dxfPath),
                        entityType,
                        handle,
                        layer,
                        lineNumber,
                        nearest == null ? string.Empty : nearest.ComponentTag,
                        nearest == null ? string.Empty : nearest.ComponentName,
                        string.Empty);
                };

                for (int i = 0; i < lines.Length - 1; i += 2)
                {
                    string code = lines[i].Trim();
                    string value = lines[i + 1];
                    if (code == "0")
                    {
                        flushEntity();
                        string nextType = value.Trim();
                        inTextEntity = nextType == "TEXT" || nextType == "MTEXT" || nextType == "ATTRIB" || nextType == "ATTDEF";
                        entityType = inTextEntity ? nextType : string.Empty;
                        handle = string.Empty;
                        layer = string.Empty;
                        x = null;
                        y = null;
                        lineNumber = i + 2;
                        textParts.Clear();
                        continue;
                    }

                    if (!inTextEntity) continue;
                    if (code == "5") handle = value.Trim();
                    else if (code == "8") layer = value.Trim();
                    else if (code == "10") x = ParseDxfDouble(value);
                    else if (code == "20") y = ParseDxfDouble(value);
                    else if (code == "1" || code == "3") textParts.Add(value);
                }

                flushEntity();
            }
            catch (Exception ex)
            {
                result.Warnings.Add("DXF variable scan failed: " + ex.Message);
            }
        }

        private static double? ParseDxfDouble(string value)
        {
            if (double.TryParse((value ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                return parsed;
            }

            return null;
        }

        private SymbolComponentInfo ResolveNearestSymbolComponent(double? x, double? y, string handle)
        {
            if (!string.IsNullOrWhiteSpace(handle))
            {
                SymbolComponentInfo byHandle = symbolComponents.FirstOrDefault(symbol =>
                    !string.IsNullOrWhiteSpace(symbol.Handle)
                    && string.Equals(symbol.Handle, handle, StringComparison.OrdinalIgnoreCase));
                if (byHandle != null)
                {
                    return byHandle;
                }
            }

            if (!x.HasValue || !y.HasValue || symbolComponents.Count == 0)
            {
                return null;
            }

            SymbolComponentInfo best = null;
            double bestDistance = double.MaxValue;
            foreach (SymbolComponentInfo symbol in symbolComponents)
            {
                double dx = symbol.X - x.Value;
                double dy = symbol.Y - y.Value;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance < bestDistance)
                {
                    best = symbol;
                    bestDistance = distance;
                }
            }

            // Text attributes can be offset from the insertion point inside the
            // symbol block. Keep the threshold permissive, but avoid assigning
            // unrelated page/title-block text to a component.
            return bestDistance <= 80 ? best : null;
        }

        private void AnalyzeRawFile(string path, MacroVariableAnalysisResult result, string source)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                string ascii = ExtractAscii(bytes);
                AddMatches(ascii, source, Path.GetFileName(path), string.Empty, string.Empty, string.Empty, 0, string.Empty, string.Empty, string.Empty);
                string utf16 = Encoding.Unicode.GetString(bytes);
                AddMatches(utf16, source + "-utf16", Path.GetFileName(path), string.Empty, string.Empty, string.Empty, 0, string.Empty, string.Empty, string.Empty);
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

        private static Dictionary<string, string> ReadRowValues(SQLiteDataReader reader)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (reader.IsDBNull(i))
                {
                    continue;
                }

                string value = Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    values[reader.GetName(i)] = value.Trim();
                }
            }

            return values;
        }

        private static string FindBestRowValue(Dictionary<string, string> rowValues, params string[] tokens)
        {
            if (rowValues == null || rowValues.Count == 0)
            {
                return string.Empty;
            }

            foreach (KeyValuePair<string, string> pair in rowValues)
            {
                string name = RemoveDiacritics(pair.Key ?? string.Empty).ToLowerInvariant();
                if (tokens.Any(token => name.IndexOf(RemoveDiacritics(token ?? string.Empty).ToLowerInvariant(), StringComparison.OrdinalIgnoreCase) >= 0)
                    && IsFriendlyMetadataValue(pair.Value))
                {
                    return pair.Value.Trim();
                }
            }

            return string.Empty;
        }

        private static bool IsFriendlyMetadataValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string text = value.Trim();
            if (CandidateRegex.IsMatch(text))
            {
                return false;
            }

            return text.Length <= 120;
        }

        private static string RemoveDiacritics(string value)
        {
            string normalized = (value ?? string.Empty).Normalize(NormalizationForm.FormD);
            StringBuilder builder = new StringBuilder();
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        private void RememberVariableComponentHints(string text, string componentTag, string componentName, string handle, double x, double y)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            string cleanTag = CleanComponentIdentity(componentTag);
            string cleanName = CleanComponentIdentity(componentName);
            if (string.IsNullOrWhiteSpace(cleanTag) && string.IsNullOrWhiteSpace(cleanName))
            {
                return;
            }

            foreach (Match match in CandidateRegex.Matches(text))
            {
                string variableName = match.Value;
                if (!IsValidVariable(variableName))
                {
                    continue;
                }

                SymbolComponentInfo hint = new SymbolComponentInfo
                {
                    ComponentTag = cleanTag,
                    ComponentName = cleanName,
                    Handle = handle ?? string.Empty,
                    X = x,
                    Y = y
                };

                SymbolComponentInfo existingHint;
                if (!variableComponentHints.TryGetValue(variableName, out existingHint)
                    || IsBetterComponentHint(hint, existingHint, variableName))
                {
                    variableComponentHints[variableName] = hint;
                }

                MacroVariableAssignment existingVariable;
                if (variables.TryGetValue(variableName, out existingVariable))
                {
                    existingVariable.ComponentTag = FirstNonEmpty(existingVariable.ComponentTag, cleanTag);
                    existingVariable.ComponentName = FirstNonEmpty(existingVariable.ComponentName, cleanName);
                }
            }
        }

        private static bool IsBetterComponentHint(SymbolComponentInfo candidate, SymbolComponentInfo current, string variableName)
        {
            if (current == null)
            {
                return true;
            }

            string candidateTag = candidate == null ? string.Empty : candidate.ComponentTag;
            string currentTag = current.ComponentTag;
            if (string.IsNullOrWhiteSpace(currentTag) && !string.IsNullOrWhiteSpace(candidateTag))
            {
                return true;
            }

            int variableIndex = ExtractTrailingIndexFromVariable(variableName);
            if (variableIndex > 0)
            {
                string candidateDigits = ExtractTrailingDigits(candidateTag);
                string currentDigits = ExtractTrailingDigits(currentTag);
                if (candidateDigits == variableIndex.ToString(CultureInfo.InvariantCulture)
                    && currentDigits != variableIndex.ToString(CultureInfo.InvariantCulture))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ExtractTrailingDigits(string value)
        {
            Match match = Regex.Match(value ?? string.Empty, @"(\d+)$");
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private void AddMatches(string text, string source, string location, string entityType, string handle, string layer, int line, string componentTag, string componentName, string previewPath)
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
                    ComponentTag = componentTag ?? string.Empty,
                    ComponentName = componentName ?? string.Empty,
                    PreviewPath = previewPath ?? string.Empty,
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
            if (string.Equals(variable, "%WHITESPACE%", StringComparison.OrdinalIgnoreCase)) return false;

            // Only export/edit variables with a safe identifier. This prevents raw
            // EWG/DWG binary scans from creating bogus variables from UTF-16 noise.
            if (!CandidateRegex.IsMatch(variable) || CandidateRegex.Match(variable).Value != variable) return false;

            string inner = variable.Substring(1, variable.Length - 2);
            return inner.Any(char.IsLetterOrDigit);
        }

        private void AddVariable(MacroVariableAssignment assignment)
        {
            if (assignment != null)
            {
                SymbolComponentInfo hint;
                if (variableComponentHints.TryGetValue(assignment.Name ?? string.Empty, out hint))
                {
                    assignment.ComponentTag = FirstNonEmpty(assignment.ComponentTag, hint.ComponentTag);
                    assignment.ComponentName = FirstNonEmpty(assignment.ComponentName, hint.ComponentName);
                }
            }

            MacroVariableAssignment existing;
            if (!variables.TryGetValue(assignment.Name, out existing))
            {
                variables[assignment.Name] = assignment;
                return;
            }

            if (SourcePriority(assignment.Source) < SourcePriority(existing.Source))
            {
                assignment.ComponentTag = FirstNonEmpty(assignment.ComponentTag, existing.ComponentTag);
                assignment.ComponentName = FirstNonEmpty(assignment.ComponentName, existing.ComponentName);
                assignment.PreviewPath = FirstNonEmpty(assignment.PreviewPath, existing.PreviewPath);
                assignment.Value = existing.Value;
                variables[assignment.Name] = assignment;
                return;
            }

            existing.ComponentTag = FirstNonEmpty(existing.ComponentTag, assignment.ComponentTag);
            existing.ComponentName = FirstNonEmpty(existing.ComponentName, assignment.ComponentName);
            existing.PreviewPath = FirstNonEmpty(existing.PreviewPath, assignment.PreviewPath);
        }

        private static string FirstNonEmpty(string current, string next)
        {
            return string.IsNullOrWhiteSpace(current) ? (next ?? string.Empty).Trim() : current;
        }

        private static int SourcePriority(string source)
        {
            if (string.Equals(source, "dxf-structured", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(source, "sqlite-component", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(source, "sqlite-bom", StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(source, "sqlite", StringComparison.OrdinalIgnoreCase)) return 1;
            if (!string.IsNullOrWhiteSpace(source) && source.IndexOf("raw", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            return 3;
        }
        private class SymbolComponentInfo
        {
            public string ComponentTag { get; set; }
            public string ComponentName { get; set; }
            public string Handle { get; set; }
            public double X { get; set; }
            public double Y { get; set; }

            public SymbolComponentInfo()
            {
                ComponentTag = string.Empty;
                ComponentName = string.Empty;
                Handle = string.Empty;
            }
        }

    }
}
