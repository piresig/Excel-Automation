using Automation_API.Domain;
using EwAPI;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Automation_API.Services
{
    public class ManufacturerPartCatalogService
    {
        private readonly IEwApplicationX application;

        public ManufacturerPartCatalogService(IEwApplicationX application)
        {
            this.application = application;
        }

        public ManufacturerPartSearchResult Search(ManufacturerPartSearchRequest request)
        {
            ManufacturerPartSearchResult result = new ManufacturerPartSearchResult();
            request = request ?? new ManufacturerPartSearchRequest();
            CatalogConnectionInfo connectionInfo = null;

            try
            {
                connectionInfo = ReadConnectionInfo();
                if (!connectionInfo.IsValid)
                {
                    result.Success = false;
                    result.Message = "Could not read SOLIDWORKS Electrical catalog connection information.";
                    WriteDebugLog("search", connectionInfo, result.Message, null);
                    return result;
                }

                using (SqlConnection connection = new SqlConnection(BuildConnectionString(connectionInfo)))
                using (SqlCommand command = new SqlCommand(BuildSearchSql(), connection))
                {
                    command.Parameters.AddWithValue("@Limit", NormalizeLimit(request.Limit));
                    command.Parameters.AddWithValue("@Query", Like(request.Query));
                    command.Parameters.AddWithValue("@Manufacturer", Like(request.Manufacturer));
                    command.Parameters.AddWithValue("@Classification", Like(request.Classification));

                    connection.Open();
                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            result.Items.Add(new ManufacturerPartCandidate
                            {
                                Reference = SafeRead(reader, "Reference"),
                                Manufacturer = SafeRead(reader, "Manufacturer"),
                                Description = SafeRead(reader, "Description"),
                                Classification = SafeRead(reader, "Classification"),
                                ClassificationPath = SafeRead(reader, "ClassificationPath"),
                                Category = SafeRead(reader, "Classification"),
                                Source = "tew_catalog"
                            });
                        }
                    }
                }

                result.Success = true;
                result.Message = result.Items.Count == 0
                    ? "No manufacturer parts found for the current filters."
                    : "Manufacturer parts loaded.";
                return result;
            }
            catch (SqlException ex)
            {
                result.Success = false;
                result.Message = "Could not query manufacturer parts catalog. SQL error: " + SanitizeSqlError(ex);
                WriteDebugLog("search", connectionInfo, result.Message, ex);
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Could not query manufacturer parts catalog. " + SanitizeSqlError(ex);
                WriteDebugLog("search", connectionInfo, result.Message, ex);
                return result;
            }
        }

        public ManufacturerCatalogConnectionTestResult TestConnection()
        {
            ManufacturerCatalogConnectionTestResult result = new ManufacturerCatalogConnectionTestResult
            {
                Database = "tew_catalog"
            };
            CatalogConnectionInfo connectionInfo = null;

            try
            {
                connectionInfo = ReadConnectionInfo();
                result.Host = connectionInfo.Host ?? string.Empty;
                result.UserProvided = !string.IsNullOrWhiteSpace(connectionInfo.User);

                if (!connectionInfo.IsValid)
                {
                    result.Success = false;
                    result.Message = "Could not read SOLIDWORKS Electrical catalog connection information.";
                    WriteDebugLog("test-connection", connectionInfo, result.Message, null);
                    return result;
                }

                using (SqlConnection connection = new SqlConnection(BuildConnectionString(connectionInfo)))
                using (SqlCommand command = new SqlCommand("SELECT TOP 1 cre_reference FROM [tew_catalog].[tew].[tew_catreference]", connection))
                {
                    connection.Open();
                    object value = command.ExecuteScalar();
                    result.Success = true;
                    result.Host = connectionInfo.Host ?? string.Empty;
                    result.UserProvided = !string.IsNullOrWhiteSpace(connectionInfo.User);
                    result.Message = value == null
                        ? "Connected to manufacturer parts catalog, but no references were returned."
                        : "Connected to manufacturer parts catalog.";
                    WriteDebugLog("test-connection", connectionInfo, result.Message, null);
                    return result;
                }
            }
            catch (SqlException ex)
            {
                result.Success = false;
                result.Host = connectionInfo == null ? string.Empty : connectionInfo.Host ?? string.Empty;
                result.UserProvided = connectionInfo != null && !string.IsNullOrWhiteSpace(connectionInfo.User);
                result.Message = "Could not query manufacturer parts catalog. SQL error: " + SanitizeSqlError(ex);
                WriteDebugLog("test-connection", connectionInfo, result.Message, ex);
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Host = connectionInfo == null ? string.Empty : connectionInfo.Host ?? string.Empty;
                result.UserProvided = connectionInfo != null && !string.IsNullOrWhiteSpace(connectionInfo.User);
                result.Message = "Could not query manufacturer parts catalog. " + SanitizeSqlError(ex);
                WriteDebugLog("test-connection", connectionInfo, result.Message, ex);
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
                InitialCatalog = "tew_catalog",
                UserID = info.User,
                Password = info.Password,
                IntegratedSecurity = false,
                ConnectTimeout = 8
            };

            return builder.ConnectionString;
        }

        private static string BuildSearchSql()
        {
            return @"
WITH NodeHierarchy AS (
    SELECT 
        n.nod_id AS NodeID,
        CAST(n.nod_id AS VARCHAR(MAX)) AS NodePath,
        CAST(t.tra_0 AS VARCHAR(MAX)) AS PathDescription
    FROM
        [tew_classification].[tew].[tew_node] AS n
    LEFT JOIN
        [tew_classification].[tew].[tew_translatedtext] AS t
    ON
        n.nod_id = t.tra_objectid
    WHERE
        t.tra_lan_strid = 'pt'

    UNION ALL

    SELECT
        nn.nnd_childid AS NodeID,
        CAST(p.NodePath + ' > ' + CAST(nn.nnd_childid AS VARCHAR(MAX)) AS VARCHAR(MAX)) AS NodePath,
        CAST(p.PathDescription + ' > ' + t.tra_0 AS VARCHAR(MAX)) AS PathDescription
    FROM
        [tew_classification].[tew].[tew_nodenode] AS nn
    INNER JOIN
        NodeHierarchy AS p
    ON
        nn.nnd_parentid = p.NodeID
    INNER JOIN
        [tew_classification].[tew].[tew_translatedtext] AS t
    ON
        nn.nnd_childid = t.tra_objectid
    WHERE
        t.tra_lan_strid = 'pt'
),
DistinctNodeHierarchy AS (
    SELECT
        NodeID,
        NodePath,
        PathDescription,
        ROW_NUMBER() OVER (PARTITION BY NodeID ORDER BY LEN(NodePath) DESC) AS rn
    FROM NodeHierarchy
),
DescricaoComFallback AS (
    SELECT
        dados.cre_uid,
        COALESCE(Descricao.trc_0, '') AS trc_0
    FROM
        [tew_catalog].[tew].[tew_catreference] AS dados
    LEFT JOIN
        [tew_catalog].[tew].[tew_trctranslatedtext] AS Descricao
    ON
        dados.cre_uid = Descricao.trc_cre_uid
    AND
        Descricao.trc_lan_strid = 'pt'
)
SELECT DISTINCT TOP (@Limit)
    dados.cre_reference AS Reference,
    dados.cre_manufacturer AS Manufacturer,
    DescricaoComFallback.trc_0 AS Description,
    Categoria.tra_0 AS Classification,
    dnh.NodePath AS NodePath,
    dnh.PathDescription AS ClassificationPath
FROM
    [tew_catalog].[tew].[tew_catreference] AS dados
LEFT JOIN
    DescricaoComFallback
ON
    dados.cre_uid = DescricaoComFallback.cre_uid
LEFT JOIN
    [tew_classification].[tew].[tew_node] AS IDCat
ON
    dados.cre_nod_clauid = IDCat.nod_clauid
LEFT JOIN
    [tew_classification].[tew].[tew_translatedtext] AS Categoria
ON
    IDCat.nod_id = Categoria.tra_objectid
LEFT JOIN
    DistinctNodeHierarchy AS dnh
ON
    IDCat.nod_id = dnh.NodeID
WHERE
    Categoria.tra_lan_strid = 'pt'
    AND dnh.rn = 1
    AND IDCat.nod_cla_id = 1
    AND (
        @Query = ''
        OR dados.cre_reference LIKE @Query
        OR dados.cre_manufacturer LIKE @Query
        OR DescricaoComFallback.trc_0 LIKE @Query
        OR Categoria.tra_0 LIKE @Query
        OR dnh.PathDescription LIKE @Query
    )
    AND (@Manufacturer = '' OR dados.cre_manufacturer LIKE @Manufacturer)
    AND (@Classification = '' OR Categoria.tra_0 LIKE @Classification OR dnh.PathDescription LIKE @Classification)
ORDER BY dnh.PathDescription ASC, dados.cre_manufacturer, dados.cre_reference
OPTION (MAXRECURSION 0)";
        }

        private static string Like(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : "%" + value.Trim() + "%";
        }

        private static int NormalizeLimit(int limit)
        {
            if (limit <= 0) return 100;
            return Math.Min(limit, 200);
        }

        private static string SafeRead(SqlDataReader reader, string name)
        {
            object value = reader[name];
            return value == DBNull.Value ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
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

        private static void WriteDebugLog(string action, CatalogConnectionInfo info, string message, Exception ex)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "manufacturer-catalog-debug.log");
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "action=" + (action ?? string.Empty) + Environment.NewLine +
                    "host=" + (info == null ? string.Empty : info.Host ?? string.Empty) + Environment.NewLine +
                    "database=tew_catalog" + Environment.NewLine +
                    "userProvided=" + (info != null && !string.IsNullOrWhiteSpace(info.User)).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "message=" + (message ?? string.Empty) + Environment.NewLine;

                if (ex != null)
                {
                    text += "exception=" + SanitizeSqlError(ex) + Environment.NewLine +
                            "stack=" + (ex.StackTrace ?? string.Empty) + Environment.NewLine;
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

    public class ManufacturerPartSearchRequest
    {
        public string Query { get; set; }
        public string Manufacturer { get; set; }
        public string Classification { get; set; }
        public int Limit { get; set; }
    }

    public class ManufacturerPartSearchResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public List<ManufacturerPartCandidate> Items { get; set; }
        public List<string> Warnings { get; set; }

        public ManufacturerPartSearchResult()
        {
            Message = string.Empty;
            Items = new List<ManufacturerPartCandidate>();
            Warnings = new List<string>();
        }
    }

    public class ManufacturerCatalogConnectionTestResult
    {
        public bool Success { get; set; }
        public string Host { get; set; }
        public string Database { get; set; }
        public bool UserProvided { get; set; }
        public string Message { get; set; }

        public ManufacturerCatalogConnectionTestResult()
        {
            Host = string.Empty;
            Database = "tew_catalog";
            Message = string.Empty;
        }
    }
}
