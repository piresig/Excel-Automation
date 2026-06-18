using EwAPI;
using System;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Automation_API.Services
{
    public class SweSymbolMetadataService
    {
        private readonly IEwApplicationX application;

        public SweSymbolMetadataService(IEwApplicationX application)
        {
            this.application = application;
        }

        public SymbolDisplayInfo GetSymbolDisplayInfo(string macroName)
        {
            SymbolDisplayInfo result = new SymbolDisplayInfo
            {
                MacroName = Safe(macroName),
                TechnicalCode = Safe(macroName)
            };

            if (string.IsNullOrWhiteSpace(result.TechnicalCode))
            {
                result.Message = "Symbol code was not provided.";
                return result;
            }

            CatalogConnectionInfo connectionInfo = null;
            try
            {
                connectionInfo = ReadConnectionInfo();
                if (!connectionInfo.IsValid)
                {
                    result.Message = "Could not read SOLIDWORKS Electrical app data connection information.";
                    WriteDebugLog("lookup", connectionInfo, result, result.Message, null);
                    return result;
                }

                using (SqlConnection connection = new SqlConnection(BuildConnectionString(connectionInfo)))
                using (SqlCommand command = new SqlCommand(BuildSql(), connection))
                {
                    command.Parameters.AddWithValue("@MacroName", result.TechnicalCode);
                    connection.Open();
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            result.Message = "Symbol metadata not found in tew_app_data.";
                            WriteDebugLog("lookup", connectionInfo, result, result.Message, null);
                            return result;
                        }

                        result.BloId = SafeReadInt(reader, "blo_id");
                        result.BloFilename = SafeRead(reader, "blo_filename");
                        result.Brand = SafeRead(reader, "MarcaOuBiblioteca");

                        string componentTitle = SafeRead(reader, "TituloComponentePT");
                        string blockTitle = SafeRead(reader, "TituloBlocoPT");
                        string reference = SafeRead(reader, "blo_reference");
                        if (!string.IsNullOrWhiteSpace(componentTitle))
                        {
                            result.TranslatedTitle = componentTitle;
                            result.TitleSource = "tew_element";
                        }
                        else if (!string.IsNullOrWhiteSpace(blockTitle))
                        {
                            result.TranslatedTitle = blockTitle;
                            result.TitleSource = "tew_block";
                        }
                        else if (!string.IsNullOrWhiteSpace(reference))
                        {
                            result.TranslatedTitle = reference;
                            result.TitleSource = "blo_reference";
                        }
                        else
                        {
                            result.TranslatedTitle = result.BloFilename;
                            result.TitleSource = "blo_filename";
                        }

                        result.DisplayTitle = BuildDisplayTitle(result.Brand, result.TranslatedTitle, result.TechnicalCode);
                        result.Success = !string.IsNullOrWhiteSpace(result.DisplayTitle);
                        result.Message = result.Success ? "Symbol metadata loaded." : "Symbol metadata was empty.";
                    }
                }

                WriteDebugLog("lookup", connectionInfo, result, result.Message, null);
                return result;
            }
            catch (SqlException ex)
            {
                result.Success = false;
                result.Message = "Could not query SWE symbol metadata. SQL error: " + SanitizeSqlError(ex);
                WriteDebugLog("lookup", connectionInfo, result, result.Message, ex);
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Could not query SWE symbol metadata. " + SanitizeSqlError(ex);
                WriteDebugLog("lookup", connectionInfo, result, result.Message, ex);
                return result;
            }
        }

        private CatalogConnectionInfo ReadConnectionInfo()
        {
            if (application == null)
            {
                return new CatalogConnectionInfo();
            }

            try
            {
                EwErrorCode errorCode;
                IEwEnvironmentX environment = application.getEwEnvironment(out errorCode);
                if (environment == null || errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return new CatalogConnectionInfo();
                }

                CatalogConnectionInfo info = new CatalogConnectionInfo();
                info.Host = environment.getHostname(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR) return new CatalogConnectionInfo();
                info.User = environment.getUserID(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR) return new CatalogConnectionInfo();
                info.Password = environment.getPassword(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR) return new CatalogConnectionInfo();
                return info;
            }
            catch
            {
                return new CatalogConnectionInfo();
            }
        }

        private static string BuildConnectionString(CatalogConnectionInfo info)
        {
            SqlConnectionStringBuilder builder = new SqlConnectionStringBuilder
            {
                DataSource = info.Host,
                InitialCatalog = "tew_app_data",
                UserID = info.User,
                Password = info.Password,
                IntegratedSecurity = false,
                ConnectTimeout = 8
            };

            return builder.ConnectionString;
        }

        private static string BuildSql()
        {
            return @"
SELECT TOP 1
    b.blo_id,
    b.blo_filename,
    b.blo_manufacturer,
    b.blo_lib_name,
    b.blo_reference,
    tb.tra_0 AS TituloBlocoPT,
    e.ele_id,
    e.ele_keycode,
    e.ele_blockname,
    te.tra_0 AS TituloComponentePT,
    COALESCE(te.tra_0, tb.tra_0, b.blo_reference, b.blo_filename) AS TituloFinalPT,
    COALESCE(
        NULLIF(b.blo_manufacturer, ''),
        NULLIF(b.blo_lib_name, ''),
        b.blo_filename
    ) AS MarcaOuBiblioteca
FROM tew.tew_block b
LEFT JOIN tew.tew_translatedtext tb
    ON tb.tra_objectid = b.blo_id
   AND tb.tra_lan_strid = 'pt'
LEFT JOIN tew.tew_element e
    ON e.ele_blockname = b.blo_filename
LEFT JOIN tew.tew_translatedtext te
    ON te.tra_objectid = e.ele_id
   AND te.tra_objectno = -1
   AND te.tra_lan_strid = 'pt'
WHERE b.blo_filename = @MacroName";
        }

        private static string BuildDisplayTitle(string brand, string title, string fallback)
        {
            string safeBrand = Safe(brand);
            string safeTitle = Safe(title);
            if (!string.IsNullOrWhiteSpace(safeBrand) && !string.IsNullOrWhiteSpace(safeTitle))
            {
                return safeBrand + " - " + safeTitle;
            }

            return string.IsNullOrWhiteSpace(safeTitle) ? Safe(fallback) : safeTitle;
        }

        private static string SafeRead(SqlDataReader reader, string name)
        {
            object value = reader[name];
            return value == DBNull.Value ? string.Empty : Safe(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        private static int SafeReadInt(SqlDataReader reader, string name)
        {
            object value = reader[name];
            if (value == DBNull.Value || value == null)
            {
                return 0;
            }

            int parsed;
            return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : 0;
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string SanitizeSqlError(Exception ex)
        {
            if (ex == null)
            {
                return string.Empty;
            }

            string message = ex.Message ?? string.Empty;
            message = Regex.Replace(message, "(?i)(password|pwd)\\s*=\\s*[^;\\s]+", "$1=<hidden>");
            message = Regex.Replace(message, "(?i)(user id|uid)\\s*=\\s*[^;\\s]+", "$1=<hidden>");

            SqlException sql = ex as SqlException;
            if (sql != null)
            {
                return "Number " + sql.Number.ToString(CultureInfo.InvariantCulture)
                    + ", Class " + sql.Class.ToString(CultureInfo.InvariantCulture)
                    + ", State " + sql.State.ToString(CultureInfo.InvariantCulture)
                    + ". " + message;
            }

            return message;
        }

        private static void WriteDebugLog(string action, CatalogConnectionInfo info, SymbolDisplayInfo result, string message, Exception ex)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "symbol-metadata-debug.log");
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "action=" + (action ?? string.Empty) + Environment.NewLine +
                    "host=" + (info == null ? string.Empty : info.Host ?? string.Empty) + Environment.NewLine +
                    "database=tew_app_data" + Environment.NewLine +
                    "userProvided=" + (info != null && !string.IsNullOrWhiteSpace(info.User)).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "macroName=" + (result == null ? string.Empty : result.MacroName) + Environment.NewLine +
                    "symbolCode=" + (result == null ? string.Empty : result.TechnicalCode) + Environment.NewLine +
                    "bloId=" + (result == null ? string.Empty : result.BloId.ToString(CultureInfo.InvariantCulture)) + Environment.NewLine +
                    "bloFilename=" + (result == null ? string.Empty : result.BloFilename) + Environment.NewLine +
                    "brand=" + (result == null ? string.Empty : result.Brand) + Environment.NewLine +
                    "translatedTitle=" + (result == null ? string.Empty : result.TranslatedTitle) + Environment.NewLine +
                    "displayTitle=" + (result == null ? string.Empty : result.DisplayTitle) + Environment.NewLine +
                    "titleSource=" + (result == null ? string.Empty : result.TitleSource) + Environment.NewLine +
                    "message=" + (message ?? string.Empty) + Environment.NewLine;

                if (ex != null)
                {
                    text += "error=" + SanitizeSqlError(ex) + Environment.NewLine;
                }

                File.AppendAllText(path, text);
            }
            catch
            {
            }
        }

        private class CatalogConnectionInfo
        {
            public string Host { get; set; }
            public string User { get; set; }
            public string Password { get; set; }

            public bool IsValid
            {
                get
                {
                    return !string.IsNullOrWhiteSpace(Host)
                        && !string.IsNullOrWhiteSpace(User)
                        && !string.IsNullOrWhiteSpace(Password);
                }
            }
        }
    }

    public class SymbolDisplayInfo
    {
        public string MacroName { get; set; }
        public string TechnicalCode { get; set; }
        public string Brand { get; set; }
        public string TranslatedTitle { get; set; }
        public string DisplayTitle { get; set; }
        public string TitleSource { get; set; }
        public int BloId { get; set; }
        public string BloFilename { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }

        public SymbolDisplayInfo()
        {
            MacroName = string.Empty;
            TechnicalCode = string.Empty;
            Brand = string.Empty;
            TranslatedTitle = string.Empty;
            DisplayTitle = string.Empty;
            TitleSource = string.Empty;
            BloFilename = string.Empty;
            Message = string.Empty;
        }
    }
}
