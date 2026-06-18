using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Automation_API.Services
{
    public class MacroDiagnosticService
    {
        public MacroDiagnosticResult Diagnose(int macroId)
        {
            MacroDiagnosticResult result = new MacroDiagnosticResult();
            result.MacroId = macroId;

            try
            {
                UserConfigurationsStore configurationStore = new UserConfigurationsStore();
                var configurations = configurationStore.Load();
                result.ApplicationDataFolder = configurations.ApplicationDataFolder ?? string.Empty;

                if (string.IsNullOrWhiteSpace(configurations.ApplicationDataFolder))
                {
                    result.Warnings.Add("Application Data Folder nao configurada.");
                    result.Preview.Status = "blocked";
                    result.Preview.Reason = "application data folder not configured";
                    return result;
                }

                MacroFolderResolveResult resolved = new MacroFolderResolver(configurationStore).Resolve(configurations.ApplicationDataFolder, macroId);
                result.MacroFolder = resolved.MacroFolder ?? string.Empty;
                result.DatabasePath = resolved.DatabasePath ?? string.Empty;
                result.MacroFolderFound = Directory.Exists(result.MacroFolder);
                result.SqliteFound = File.Exists(result.DatabasePath);

                if (!resolved.Success)
                {
                    result.Warnings.Add(resolved.Message);
                    result.Preview.Status = "blocked";
                    result.Preview.Reason = "macro folder not resolved";
                    return result;
                }

                CollectDrawings(result);
                if (result.SqliteFound)
                {
                    AnalyzeSqlite(result);
                }
                else
                {
                    result.Warnings.Add("Database/tew_macro_data.sqlite nao encontrado na macro.");
                }

                BuildPreviewDiagnosis(result);
                result.Success = true;
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Warnings.Add("Macro diagnostic failed: " + ex.Message);
                result.Preview.Status = "error";
                result.Preview.Reason = ex.Message;
                return result;
            }
        }

        private static void CollectDrawings(MacroDiagnosticResult result)
        {
            if (!Directory.Exists(result.MacroFolder))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(result.MacroFolder, "*.*", SearchOption.AllDirectories)
                .Where(f => IsDrawingExtension(Path.GetExtension(f)))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                result.Drawings.Add(new MacroDiagnosticDrawing
                {
                    FileName = Path.GetFileName(file),
                    Extension = Path.GetExtension(file),
                    RelativePath = MakeRelative(result.MacroFolder, file),
                    FullPath = file
                });
            }
        }

        private static bool IsDrawingExtension(string extension)
        {
            return string.Equals(extension, ".ewg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".dxf", StringComparison.OrdinalIgnoreCase);
        }

        private static void AnalyzeSqlite(MacroDiagnosticResult result)
        {
            try
            {
                using (SQLiteConnection connection = new SQLiteConnection("Data Source=" + result.DatabasePath + ";Read Only=True;"))
                {
                    connection.Open();
                    result.Tables = GetTables(connection);
                    foreach (string table in result.Tables)
                    {
                        result.Columns[table] = GetColumns(connection, table);
                    }

                    result.Symbols = ReadSymbols(connection);
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("SQLite diagnostic failed: " + ex.Message);
            }
        }

        private static List<MacroDiagnosticSymbol> ReadSymbols(SQLiteConnection connection)
        {
            List<MacroDiagnosticSymbol> symbols = new List<MacroDiagnosticSymbol>();
            List<string> symbolColumns = GetColumns(connection, "tew_symbol");
            List<string> componentColumns = GetColumns(connection, "tew_component");
            if (symbolColumns.Count == 0)
            {
                return symbols;
            }

            bool hasComponent = componentColumns.Count > 0
                && symbolColumns.Contains("sym_com_id")
                && componentColumns.Contains("com_id");

            string sql;
            if (hasComponent)
            {
                sql = "select s.sym_id, s.sym_com_id, s.sym_blockname, s.sym_posx, s.sym_posy, s.sym_handle, "
                    + "c.com_id, c.com_tag, c.com_value1, c.com_value2 "
                    + "from tew_symbol s left join tew_component c on c.com_id = s.sym_com_id order by s.sym_id";
            }
            else
            {
                sql = "select sym_id, sym_com_id, sym_blockname, sym_posx, sym_posy, sym_handle from tew_symbol order by sym_id";
            }

            using (SQLiteCommand command = new SQLiteCommand(sql, connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    symbols.Add(new MacroDiagnosticSymbol
                    {
                        SymbolId = ReadString(reader, "sym_id"),
                        ComponentId = FirstNonEmpty(ReadString(reader, "com_id"), ReadString(reader, "sym_com_id")),
                        ComponentTag = ReadString(reader, "com_tag"),
                        SymbolBlockName = ReadString(reader, "sym_blockname"),
                        SymbolHandle = ReadString(reader, "sym_handle"),
                        ComponentValue1 = ReadString(reader, "com_value1"),
                        ComponentValue2 = ReadString(reader, "com_value2"),
                        PosX = ReadNullableDouble(reader, "sym_posx"),
                        PosY = ReadNullableDouble(reader, "sym_posy")
                    });
                }
            }

            return symbols;
        }

        private static void BuildPreviewDiagnosis(MacroDiagnosticResult result)
        {
            result.Preview.MacroDrawingsFound = result.Drawings.Count;
            result.Preview.SymbolsFound = result.Symbols.Count;
            result.Preview.UniqueSymbolBlockNames = result.Symbols
                .Select(s => s.SymbolBlockName)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (result.Preview.UniqueSymbolBlockNames.Count == 0)
            {
                result.Preview.Status = "blocked";
                result.Preview.Reason = "no symbol block names found in tew_symbol";
                return;
            }

            result.Preview.Status = "pending-implementation";
            result.Preview.Reason = "symbol master file resolver and DXF to thumbnail generator not implemented";
            result.Preview.NextStep = "resolve each sym_blockname in the SWE symbol library before generating PNG/SVG previews";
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

        private static List<string> GetColumns(SQLiteConnection connection, string table)
        {
            List<string> columns = new List<string>();
            if (string.IsNullOrWhiteSpace(table))
            {
                return columns;
            }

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

        private static string QuoteIdentifier(string name)
        {
            return "\"" + (name ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }

        private static string ReadString(SQLiteDataReader reader, string column)
        {
            try
            {
                int index = reader.GetOrdinal(column);
                if (index < 0 || reader.IsDBNull(index))
                {
                    return string.Empty;
                }

                return Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture) ?? string.Empty;
            }
            catch (IndexOutOfRangeException)
            {
                return string.Empty;
            }
        }

        private static double? ReadNullableDouble(SQLiteDataReader reader, string column)
        {
            string text = ReadString(reader, column);
            double parsed;
            if (double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }

            return null;
        }

        private static string FirstNonEmpty(string first, string second)
        {
            return string.IsNullOrWhiteSpace(first) ? (second ?? string.Empty) : first;
        }

        private static string MakeRelative(string root, string path)
        {
            try
            {
                Uri rootUri = new Uri(AppendSeparator(root));
                Uri pathUri = new Uri(path);
                return Uri.UnescapeDataString(rootUri.MakeRelativeUri(pathUri).ToString()).Replace('/', Path.DirectorySeparatorChar);
            }
            catch
            {
                return path;
            }
        }

        private static string AppendSeparator(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                return path;
            }

            return path + Path.DirectorySeparatorChar;
        }
    }

    public class MacroDiagnosticResult
    {
        public bool Success { get; set; }
        public int MacroId { get; set; }
        public string ApplicationDataFolder { get; set; }
        public string MacroFolder { get; set; }
        public string DatabasePath { get; set; }
        public bool MacroFolderFound { get; set; }
        public bool SqliteFound { get; set; }
        public List<string> Tables { get; set; }
        public Dictionary<string, List<string>> Columns { get; set; }
        public List<MacroDiagnosticSymbol> Symbols { get; set; }
        public List<MacroDiagnosticDrawing> Drawings { get; set; }
        public MacroPreviewDiagnostic Preview { get; set; }
        public List<string> Warnings { get; set; }

        public MacroDiagnosticResult()
        {
            ApplicationDataFolder = string.Empty;
            MacroFolder = string.Empty;
            DatabasePath = string.Empty;
            Tables = new List<string>();
            Columns = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Symbols = new List<MacroDiagnosticSymbol>();
            Drawings = new List<MacroDiagnosticDrawing>();
            Preview = new MacroPreviewDiagnostic();
            Warnings = new List<string>();
        }
    }

    public class MacroDiagnosticSymbol
    {
        public string SymbolId { get; set; }
        public string ComponentId { get; set; }
        public string ComponentTag { get; set; }
        public string SymbolBlockName { get; set; }
        public string SymbolHandle { get; set; }
        public string ComponentValue1 { get; set; }
        public string ComponentValue2 { get; set; }
        public double? PosX { get; set; }
        public double? PosY { get; set; }
    }

    public class MacroDiagnosticDrawing
    {
        public string FileName { get; set; }
        public string Extension { get; set; }
        public string RelativePath { get; set; }
        public string FullPath { get; set; }
    }

    public class MacroPreviewDiagnostic
    {
        public string Status { get; set; }
        public string Reason { get; set; }
        public string NextStep { get; set; }
        public int MacroDrawingsFound { get; set; }
        public int SymbolsFound { get; set; }
        public List<string> UniqueSymbolBlockNames { get; set; }

        public MacroPreviewDiagnostic()
        {
            Status = string.Empty;
            Reason = string.Empty;
            NextStep = string.Empty;
            UniqueSymbolBlockNames = new List<string>();
        }
    }
}
