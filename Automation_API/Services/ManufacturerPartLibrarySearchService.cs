using Automation_API.Domain;
using EwAPI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using LibraryRequest = Automation_API.Domain.ManufacturerPartSearchRequest;
using LibraryResult = Automation_API.Domain.ManufacturerPartSearchResult;

namespace Automation_API.Services
{
    public class ManufacturerPartLibrarySearchService
    {
        private readonly IEwApplicationX application;
        private static List<ManufacturerPartLibraryFacet> manufacturerFacetCache;
        private static List<ManufacturerPartLibraryFacet> classificationFacetCache;

        public ManufacturerPartLibrarySearchService(IEwApplicationX application)
        {
            this.application = application;
        }

        public ManufacturerPartLibraryResponse Search(LibraryRequest request)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            request = NormalizeRequest(request);
            ManufacturerPartLibraryResponse response = new ManufacturerPartLibraryResponse
            {
                Page = request.Page,
                PageSize = request.PageSize
            };
            CatalogConnectionInfo connectionInfo = null;

            try
            {
                connectionInfo = ReadConnectionInfo();
                if (!connectionInfo.IsValid)
                {
                    response.Success = false;
                    response.Message = "Could not query manufacturer part library.";
                    return response;
                }

                using (SqlConnection connection = new SqlConnection(BuildConnectionString(connectionInfo)))
                using (SqlCommand command = new SqlCommand(BuildSearchSql(), connection))
                {
                    command.CommandTimeout = 20;
                    AddSearchParameters(command, request);
                    connection.Open();

                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            response.Items.Add(ReadItem(reader));
                            response.TotalCount = SafeReadInt(reader, "TotalCount");
                        }
                    }
                }

                response.Success = true;
                response.Message = response.Items.Count == 0
                    ? "No manufacturer parts found for the current filters."
                    : "Manufacturer parts loaded.";
                return response;
            }
            catch (Exception ex)
            {
                response.Success = false;
                response.Message = "Could not query manufacturer part library.";
                WriteLog("search", request, response, ex);
                return response;
            }
            finally
            {
                stopwatch.Stop();
                response.ElapsedMs = stopwatch.ElapsedMilliseconds;
                WriteLog("search", request, response, null);
            }
        }

        public ManufacturerPartLibraryResponse GetFacets(LibraryRequest request)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            request = NormalizeRequest(request);
            ManufacturerPartLibraryResponse response = new ManufacturerPartLibraryResponse
            {
                Page = request.Page,
                PageSize = request.PageSize
            };

            try
            {
                if (manufacturerFacetCache != null && classificationFacetCache != null)
                {
                    response.Success = true;
                    response.Manufacturers = manufacturerFacetCache;
                    response.Classifications = classificationFacetCache;
                    response.Message = "Manufacturer part library facets loaded.";
                    return response;
                }

                CatalogConnectionInfo connectionInfo = ReadConnectionInfo();
                if (!connectionInfo.IsValid)
                {
                    response.Success = false;
                    response.Message = "Could not query manufacturer part library.";
                    return response;
                }

                using (SqlConnection connection = new SqlConnection(BuildConnectionString(connectionInfo)))
                using (SqlCommand command = new SqlCommand(BuildFacetSql(), connection))
                {
                    command.CommandTimeout = 20;
                    command.Parameters.Add("@SearchText", SqlDbType.NVarChar, 200).Value = Safe(request.SearchText);
                    command.Parameters.Add("@LikeSearchText", SqlDbType.NVarChar, 220).Value = Like(request.SearchText);
                    connection.Open();

                    using (SqlDataReader reader = command.ExecuteReader())
                    {
                        response.Manufacturers = ReadFacets(reader);
                        if (reader.NextResult())
                        {
                            response.Classifications = ReadFacets(reader);
                        }
                    }
                }

                manufacturerFacetCache = response.Manufacturers;
                classificationFacetCache = response.Classifications;
                response.Success = true;
                response.Message = "Manufacturer part library facets loaded.";
                return response;
            }
            catch (Exception ex)
            {
                response.Success = false;
                response.Message = "Could not query manufacturer part library.";
                WriteLog("facets", request, response, ex);
                return response;
            }
            finally
            {
                stopwatch.Stop();
                response.ElapsedMs = stopwatch.ElapsedMilliseconds;
                WriteLog("facets", request, response, null);
            }
        }

        public LibraryResult Apply(LibraryResult item)
        {
            if (item == null)
            {
                return new LibraryResult();
            }

            item.Source = "TEW_CATALOG";
            item.Manufacturer = Safe(item.Manufacturer);
            item.Reference = Safe(item.Reference);
            item.Description = Safe(item.Description);
            item.Classification = Safe(item.Classification);
            item.ClassificationPath = Safe(item.ClassificationPath);
            return item;
        }

        private static LibraryRequest NormalizeRequest(LibraryRequest request)
        {
            request = request ?? new LibraryRequest();
            request.SearchText = Safe(request.SearchText);
            request.Manufacturer = Safe(request.Manufacturer);
            request.ClassificationPath = Safe(request.ClassificationPath);
            request.TechnicalCode = Safe(request.TechnicalCode);
            request.DisplayName = Safe(request.DisplayName);
            request.Voltage = Safe(request.Voltage);
            request.Current = Safe(request.Current);
            if (request.Page <= 0) request.Page = 1;
            if (request.PageSize <= 0) request.PageSize = 30;
            request.PageSize = Math.Min(Math.Max(request.PageSize, 10), 100);
            return request;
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
                ConnectTimeout = 8,
                PersistSecurityInfo = false
            };

            return builder.ConnectionString;
        }

        private static string BuildBaseCteSql()
        {
            return @"
WITH NodeHierarchy AS (
    SELECT
        n.nod_id AS NodeID,
        CAST(n.nod_id AS VARCHAR(MAX)) AS NodePath,
        CAST(t.tra_0 AS VARCHAR(MAX)) AS PathDescription
    FROM [tew_classification].[tew].[tew_node] AS n
    LEFT JOIN [tew_classification].[tew].[tew_translatedtext] AS t
        ON n.nod_id = t.tra_objectid
    WHERE t.tra_lan_strid = 'pt'

    UNION ALL

    SELECT
        nn.nnd_childid AS NodeID,
        CAST(p.NodePath + ' > ' + CAST(nn.nnd_childid AS VARCHAR(MAX)) AS VARCHAR(MAX)) AS NodePath,
        CAST(p.PathDescription + ' > ' + t.tra_0 AS VARCHAR(MAX)) AS PathDescription
    FROM [tew_classification].[tew].[tew_nodenode] AS nn
    INNER JOIN NodeHierarchy AS p
        ON nn.nnd_parentid = p.NodeID
    INNER JOIN [tew_classification].[tew].[tew_translatedtext] AS t
        ON nn.nnd_childid = t.tra_objectid
    WHERE t.tra_lan_strid = 'pt'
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
    FROM [tew_catalog].[tew].[tew_catreference] AS dados
    LEFT JOIN [tew_catalog].[tew].[tew_trctranslatedtext] AS Descricao
        ON dados.cre_uid = Descricao.trc_cre_uid
       AND Descricao.trc_lan_strid = 'pt'
),
CatalogRows AS (
    SELECT DISTINCT
        dados.cre_reference AS Reference,
        dados.cre_manufacturer AS Manufacturer,
        DescricaoComFallback.trc_0 AS Description,
        Categoria.tra_0 AS Classification,
        dnh.PathDescription AS ClassificationPath
    FROM [tew_catalog].[tew].[tew_catreference] AS dados
    LEFT JOIN DescricaoComFallback
        ON dados.cre_uid = DescricaoComFallback.cre_uid
    LEFT JOIN [tew_classification].[tew].[tew_node] AS IDCat
        ON dados.cre_nod_clauid = IDCat.nod_clauid
    LEFT JOIN [tew_classification].[tew].[tew_translatedtext] AS Categoria
        ON IDCat.nod_id = Categoria.tra_objectid
    LEFT JOIN DistinctNodeHierarchy AS dnh
        ON IDCat.nod_id = dnh.NodeID
    WHERE Categoria.tra_lan_strid = 'pt'
      AND dnh.rn = 1
      AND IDCat.nod_cla_id = 1
)";
        }

        private static string BuildSearchSql()
        {
            return BuildBaseCteSql() + @"
, FilteredRows AS (
    SELECT
        Reference,
        Manufacturer,
        Description,
        Classification,
        ClassificationPath,
        CASE
            WHEN @SearchText <> '' AND Reference COLLATE Latin1_General_CI_AI = @SearchText COLLATE Latin1_General_CI_AI THEN 50
            WHEN @SearchText <> '' AND Reference COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI THEN 50
            ELSE 0
        END
        + CASE WHEN @SearchText <> '' AND Description COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI THEN 30 ELSE 0 END
        + CASE WHEN @DisplayName <> '' AND (
                Classification COLLATE Latin1_General_CI_AI LIKE @LikeDisplayName COLLATE Latin1_General_CI_AI
                OR ClassificationPath COLLATE Latin1_General_CI_AI LIKE @LikeDisplayName COLLATE Latin1_General_CI_AI
            ) THEN 25 ELSE 0 END
        + CASE WHEN @Manufacturer <> '' AND Manufacturer COLLATE Latin1_General_CI_AI LIKE @LikeManufacturer COLLATE Latin1_General_CI_AI THEN 10 ELSE 0 END
        AS Score
    FROM CatalogRows
    WHERE (
            @SearchText = ''
            OR Reference COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI
            OR Manufacturer COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI
            OR Description COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI
            OR Classification COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI
            OR ClassificationPath COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI
        )
      AND (@Manufacturer = '' OR Manufacturer COLLATE Latin1_General_CI_AI LIKE @LikeManufacturer COLLATE Latin1_General_CI_AI)
      AND (@ClassificationPath = '' OR Classification COLLATE Latin1_General_CI_AI LIKE @LikeClassificationPath COLLATE Latin1_General_CI_AI OR ClassificationPath COLLATE Latin1_General_CI_AI LIKE @LikeClassificationPath COLLATE Latin1_General_CI_AI)
)
SELECT
    Manufacturer,
    Reference,
    Description,
    Classification,
    ClassificationPath,
    Score,
    COUNT(1) OVER() AS TotalCount
FROM FilteredRows
ORDER BY Score DESC, ClassificationPath ASC, Manufacturer ASC, Reference ASC
OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
OPTION (MAXRECURSION 0);";
        }

        private static string BuildFacetSql()
        {
            return BuildBaseCteSql() + @"
SELECT TOP 80 Manufacturer AS Value, COUNT(1) AS Count
FROM CatalogRows
WHERE Manufacturer <> ''
  AND (@SearchText = '' OR Reference COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI OR Description COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI)
GROUP BY Manufacturer
ORDER BY COUNT(1) DESC, Manufacturer ASC
OPTION (MAXRECURSION 0);

" + BuildBaseCteSql() + @"
SELECT TOP 120 ClassificationPath AS Value, COUNT(1) AS Count
FROM CatalogRows
WHERE ClassificationPath <> ''
  AND (@SearchText = '' OR Reference COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI OR Description COLLATE Latin1_General_CI_AI LIKE @LikeSearchText COLLATE Latin1_General_CI_AI)
GROUP BY ClassificationPath
ORDER BY ClassificationPath ASC
OPTION (MAXRECURSION 0);";
        }

        private static void AddSearchParameters(SqlCommand command, LibraryRequest request)
        {
            command.Parameters.Add("@SearchText", SqlDbType.NVarChar, 200).Value = Safe(request.SearchText);
            command.Parameters.Add("@LikeSearchText", SqlDbType.NVarChar, 220).Value = Like(request.SearchText);
            command.Parameters.Add("@Manufacturer", SqlDbType.NVarChar, 200).Value = Safe(request.Manufacturer);
            command.Parameters.Add("@LikeManufacturer", SqlDbType.NVarChar, 220).Value = Like(request.Manufacturer);
            command.Parameters.Add("@ClassificationPath", SqlDbType.NVarChar, 300).Value = Safe(request.ClassificationPath);
            command.Parameters.Add("@LikeClassificationPath", SqlDbType.NVarChar, 320).Value = Like(request.ClassificationPath);
            command.Parameters.Add("@DisplayName", SqlDbType.NVarChar, 300).Value = Safe(request.DisplayName);
            command.Parameters.Add("@LikeDisplayName", SqlDbType.NVarChar, 320).Value = Like(request.DisplayName);
            command.Parameters.Add("@Offset", SqlDbType.Int).Value = (request.Page - 1) * request.PageSize;
            command.Parameters.Add("@PageSize", SqlDbType.Int).Value = request.PageSize;
        }

        private static LibraryResult ReadItem(SqlDataReader reader)
        {
            LibraryResult item = new LibraryResult
            {
                Manufacturer = SafeRead(reader, "Manufacturer"),
                Reference = SafeRead(reader, "Reference"),
                Description = SafeRead(reader, "Description"),
                Classification = SafeRead(reader, "Classification"),
                ClassificationPath = SafeRead(reader, "ClassificationPath"),
                Score = SafeReadInt(reader, "Score")
            };

            if (item.Score >= 50) item.ScoreReasons.Add("reference match");
            if (item.Score >= 30) item.ScoreReasons.Add("description/classification match");
            item.Source = "TEW_CATALOG";
            return item;
        }

        private static List<ManufacturerPartLibraryFacet> ReadFacets(SqlDataReader reader)
        {
            List<ManufacturerPartLibraryFacet> facets = new List<ManufacturerPartLibraryFacet>();
            while (reader.Read())
            {
                facets.Add(new ManufacturerPartLibraryFacet
                {
                    Value = SafeRead(reader, "Value"),
                    Count = SafeReadInt(reader, "Count")
                });
            }
            return facets;
        }

        private static string Like(string value)
        {
            value = Safe(value);
            return value.Length == 0 ? string.Empty : "%" + value + "%";
        }

        private static string Safe(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string SafeRead(SqlDataReader reader, string name)
        {
            object value = reader[name];
            return value == DBNull.Value ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static int SafeReadInt(SqlDataReader reader, string name)
        {
            object value = reader[name];
            if (value == DBNull.Value) return 0;
            return Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }

        private static string SanitizeSqlError(Exception ex)
        {
            if (ex == null) return string.Empty;
            string message = ex.Message ?? string.Empty;
            message = Regex.Replace(message, "(?i)(password|pwd)\\s*=\\s*[^;\\s]+", "$1=<hidden>");
            message = Regex.Replace(message, "(?i)(user id|uid)\\s*=\\s*[^;\\s]+", "$1=<hidden>");
            SqlException sql = ex as SqlException;
            if (sql != null)
            {
                return "SQL " + sql.Number.ToString(CultureInfo.InvariantCulture) + ": " + message;
            }

            return message;
        }

        private static void WriteLog(string action, LibraryRequest request, ManufacturerPartLibraryResponse response, Exception ex)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "manufacturer-part-library-search.log");
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "action=" + Safe(action) + Environment.NewLine +
                    "searchText=" + Safe(request == null ? string.Empty : request.SearchText) + Environment.NewLine +
                    "manufacturer=" + Safe(request == null ? string.Empty : request.Manufacturer) + Environment.NewLine +
                    "classificationPath=" + Safe(request == null ? string.Empty : request.ClassificationPath) + Environment.NewLine +
                    "page=" + (request == null ? 0 : request.Page).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "pageSize=" + (request == null ? 0 : request.PageSize).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "resultCount=" + (response == null || response.Items == null ? 0 : response.Items.Count).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "totalCount=" + (response == null ? 0 : response.TotalCount).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "elapsedMs=" + (response == null ? 0 : response.ElapsedMs).ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "message=" + Safe(response == null ? string.Empty : response.Message) + Environment.NewLine;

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
}
