using Automation_API.Domain;
using EwAPI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Automation_API.Services
{
    public class ProjectRstSqlBusReader
    {
        private const string LogFileName = "project-rst-sql-bus-audit.log";
        private readonly IEwApplicationX application;

        public ProjectRstSqlBusReader(IEwApplicationX application)
        {
            this.application = application;
        }

        public ProjectRstSqlBusAuditResult Audit(ProjectRstSqlBusAuditRequest request)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            ProjectRstSqlBusAuditResult result = new ProjectRstSqlBusAuditResult();
            request = Normalize(request);
            result.ProjectId = request.ProjectId;
            result.PageMark = request.PageMark;
            result.PageFileType = request.PageFileType;
            result.PageFileId = ResolvePageFileId(request, out string pageFileIdSource);
            result.PageFileIdSource = pageFileIdSource;
            result.PageDwgPath = Safe(request.PageDwgPath);
            result.DatabaseName = request.ProjectId > 0
                ? "tew_project_data_" + request.ProjectId.ToString(CultureInfo.InvariantCulture)
                : string.Empty;

            try
            {
                if (request.ProjectId <= 0)
                {
                    result.Warnings.Add("ProjectId was not provided. Open/detect the current SWE project before running SQL R/S/T audit.");
                    result.Message = "Project SQL R/S/T audit could not run because ProjectId is missing.";
                    return result;
                }

                // Do not warn before the SQL fallback has a chance to resolve the page file.
                // The page can often be inferred from tew_file + tew_line R/S/T counts even when
                // the UI does not provide pageDwgPath/pageFileId.

                ConnectionInfo connectionInfo = ReadConnectionInfo();
                if (!connectionInfo.IsValid)
                {
                    result.Warnings.Add("Could not read SOLIDWORKS Electrical SQL connection information from IEwEnvironmentX.");
                    result.Message = "SQL connection information is unavailable.";
                    return result;
                }

                using (SqlConnection connection = new SqlConnection(BuildConnectionString(connectionInfo, result.DatabaseName)))
                {
                    connection.Open();
                    result.SqlConnectionAvailable = true;
                    result.SchemaSummary = ReadSchemaSummary(connection);
                    result.TablesAvailable = HasRequiredTables(connection);
                    if (!result.TablesAvailable)
                    {
                        result.Warnings.Add("Required tables tew_line and/or tew_equipotential were not found in " + result.DatabaseName + ".");
                        result.Message = "Project SQL R/S/T audit could not find required tables.";
                        return result;
                    }

                    if (result.PageFileId <= 0)
                    {
                        result.PageFileId = ResolvePageFileIdFromSql(connection, request, out pageFileIdSource, result.Warnings, result.Logs);
                        result.PageFileIdSource = pageFileIdSource;
                        if (result.PageFileId > 0)
                        {
                            result.Logs.Add("PageFileId resolved after SQL lookup: "
                                + result.PageFileId.ToString(CultureInfo.InvariantCulture)
                                + " source=" + Safe(result.PageFileIdSource));
                        }
                    }

                    if (result.PageFileId <= 0)
                    {
                        result.Warnings.Add("PageFileId could not be inferred from payload, pageDwgPath or tew_file. SQL audit returned all R/S/T rows for the project database.");
                    }

                    result.Segments = ReadSegments(connection, result.PageFileId, request.TargetPhases);
                }

                result.TotalRows = result.Segments.Count;
                result.Phases = BuildPhaseSummaries(result.Segments);
                result.SvgDataUrl = BuildSvgPreview(result.Segments);
                result.Success = true;
                result.Message = result.TotalRows == 0
                    ? "No R/S/T line rows were found in the selected project/page."
                    : "Project SQL R/S/T bus audit loaded electrical line rows from tew_line + tew_equipotential.";
                if (result.TotalRows == 0)
                {
                    result.Warnings.Add("No tew_line rows were returned for phases R/S/T" + (result.PageFileId > 0 ? " on lin_fil_id=" + result.PageFileId.ToString(CultureInfo.InvariantCulture) : string.Empty) + ".");
                }

                return result;
            }
            catch (SqlException ex)
            {
                result.Success = false;
                result.Message = "Project SQL R/S/T audit failed with SQL error.";
                result.Warnings.Add(SanitizeSqlError(ex));
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Project SQL R/S/T audit failed.";
                result.Warnings.Add(SanitizeSqlError(ex));
                return result;
            }
            finally
            {
                stopwatch.Stop();
                result.ElapsedMs = stopwatch.ElapsedMilliseconds;
                WriteLog(request, result);
            }
        }

        public List<ProjectRstSqlLineSegment> ReadNearMacroVerticalSegments(SqlBusMacroAnchorCalibrationRequest request, out string warning)
        {
            warning = string.Empty;
            request = request ?? new SqlBusMacroAnchorCalibrationRequest();
            if (request.ProjectId <= 0 || request.PageFileId <= 0)
            {
                warning = "ProjectId and PageFileId are required for near-macro SQL segment fallback.";
                return new List<ProjectRstSqlLineSegment>();
            }

            string databaseName = "tew_project_data_" + request.ProjectId.ToString(CultureInfo.InvariantCulture);
            ConnectionInfo connectionInfo = ReadConnectionInfo();
            if (!connectionInfo.IsValid)
            {
                warning = "Could not read SQL connection information for near-macro segment fallback.";
                return new List<ProjectRstSqlLineSegment>();
            }

            double xTolerance = request.XTolerance <= 0 ? 12 : request.XTolerance;
            double yTolerance = request.YTolerance <= 0 ? 30 : request.YTolerance;
            double verticalTolerance = request.VerticalTolerance <= 0 ? 0.75 : request.VerticalTolerance;
            double minVerticalLength = request.MinVerticalLength <= 0 ? 5 : request.MinVerticalLength;
            double width = request.MacroWidth > 0 ? request.MacroWidth : 20;
            double height = request.MacroHeight > 0 ? request.MacroHeight : 220;
            double minX = request.PositionX - xTolerance;
            double maxX = request.PositionX + width + xTolerance;
            double minY = request.PositionY - height - yTolerance;
            double maxY = request.PositionY + yTolerance;

            try
            {
                using (SqlConnection connection = new SqlConnection(BuildConnectionString(connectionInfo, databaseName)))
                {
                    connection.Open();
                    using (SqlCommand command = new SqlCommand(@"
SELECT
    l.lin_id,
    l.lin_fil_id,
    l.lin_mes_id,
    l.lin_handle,
    l.lin_ptstartx,
    l.lin_ptstarty,
    l.lin_ptendx,
    l.lin_ptendy,
    l.lin_lty_id,
    l.lin_equ_id,
    l.lin_linetype,
    l.lin_txtwire,
    e.equ_id,
    e.equ_text,
    e.equ_color,
    e.equ_sectionorgauge,
    lt.lty_name,
    lt.lty_color,
    lt.lty_wireformula,
    lt.lty_sectionorgauge
FROM dbo.tew_line AS l
LEFT JOIN dbo.tew_equipotential AS e
    ON e.equ_id = l.lin_equ_id
LEFT JOIN dbo.tew_linktype AS lt
    ON lt.lty_id = l.lin_lty_id
WHERE l.lin_fil_id = @PageFileId
  AND ABS(l.lin_ptendx - l.lin_ptstartx) <= @VerticalTolerance
  AND ABS(l.lin_ptendy - l.lin_ptstarty) >= @MinVerticalLength
  AND ((l.lin_ptstartx + l.lin_ptendx) / 2.0) BETWEEN @MinX AND @MaxX
  AND CASE WHEN l.lin_ptstarty < l.lin_ptendy THEN l.lin_ptstarty ELSE l.lin_ptendy END <= @MaxY
  AND CASE WHEN l.lin_ptstarty > l.lin_ptendy THEN l.lin_ptstarty ELSE l.lin_ptendy END >= @MinY
ORDER BY ((l.lin_ptstartx + l.lin_ptendx) / 2.0), l.lin_id;", connection))
                    {
                        command.CommandTimeout = 20;
                        command.Parameters.Add("@PageFileId", SqlDbType.Int).Value = request.PageFileId;
                        command.Parameters.Add("@VerticalTolerance", SqlDbType.Float).Value = verticalTolerance;
                        command.Parameters.Add("@MinVerticalLength", SqlDbType.Float).Value = minVerticalLength;
                        command.Parameters.Add("@MinX", SqlDbType.Float).Value = minX;
                        command.Parameters.Add("@MaxX", SqlDbType.Float).Value = maxX;
                        command.Parameters.Add("@MinY", SqlDbType.Float).Value = minY;
                        command.Parameters.Add("@MaxY", SqlDbType.Float).Value = maxY;

                        List<ProjectRstSqlLineSegment> segments = new List<ProjectRstSqlLineSegment>();
                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                segments.Add(ReadSegment(reader));
                            }
                        }
                        return segments;
                    }
                }
            }
            catch (Exception ex)
            {
                warning = "Near-macro SQL segment fallback failed: " + SanitizeSqlError(ex);
                return new List<ProjectRstSqlLineSegment>();
            }
        }

        private static ProjectRstSqlBusAuditRequest Normalize(ProjectRstSqlBusAuditRequest request)
        {
            request = request ?? new ProjectRstSqlBusAuditRequest();
            request.PageDwgPath = Safe(request.PageDwgPath);
            request.PageName = Safe(request.PageName);
            request.PageTag = Safe(request.PageTag);
            if (request.PageMark <= 0)
            {
                int parsed;
                if (int.TryParse(request.PageTag, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    request.PageMark = parsed;
                }
            }
            if (request.TargetPhases == null || request.TargetPhases.Count == 0)
            {
                request.TargetPhases = new List<string> { "R", "S", "T" };
            }
            request.TargetPhases = request.TargetPhases
                .Select(Safe)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return request;
        }

        private static int ResolvePageFileId(ProjectRstSqlBusAuditRequest request, out string source)
        {
            source = string.Empty;
            if (request.PageFileId > 0)
            {
                source = "payload.pageFileId";
                return request.PageFileId;
            }

            string path = Safe(request.PageDwgPath);
            if (string.IsNullOrWhiteSpace(path))
            {
                return 0;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            int value;
            if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0)
            {
                source = "pageDwgPath filename";
                return value;
            }

            Match match = Regex.Match(name, @"(\d+)");
            if (match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0)
            {
                source = "pageDwgPath numeric token";
                return value;
            }

            return 0;
        }

        private ConnectionInfo ReadConnectionInfo()
        {
            if (application == null)
            {
                return new ConnectionInfo();
            }

            try
            {
                EwErrorCode errorCode;
                IEwEnvironmentX environment = application.getEwEnvironment(out errorCode);
                if (environment == null || errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return new ConnectionInfo();
                }

                ConnectionInfo info = new ConnectionInfo();
                info.Host = environment.getHostname(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR) return new ConnectionInfo();
                info.User = environment.getUserID(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR) return new ConnectionInfo();
                info.Password = environment.getPassword(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR) return new ConnectionInfo();
                return info;
            }
            catch
            {
                return new ConnectionInfo();
            }
        }

        private static string BuildConnectionString(ConnectionInfo info, string databaseName)
        {
            SqlConnectionStringBuilder builder = new SqlConnectionStringBuilder
            {
                DataSource = info.Host,
                InitialCatalog = databaseName,
                UserID = info.User,
                Password = info.Password,
                IntegratedSecurity = false,
                ConnectTimeout = 8,
                PersistSecurityInfo = false
            };
            return builder.ConnectionString;
        }

        private static bool HasRequiredTables(SqlConnection connection)
        {
            using (SqlCommand command = new SqlCommand(@"
SELECT COUNT(*)
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME IN ('tew_line', 'tew_equipotential');", connection))
            {
                int count = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
                return count >= 2;
            }
        }

        private static string ReadSchemaSummary(SqlConnection connection)
        {
            List<string> rows = new List<string>();
            using (SqlCommand command = new SqlCommand(@"
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME IN ('tew_line', 'tew_equipotential', 'tew_wire', 'tew_linktype')
ORDER BY TABLE_NAME, ORDINAL_POSITION;", connection))
            using (SqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    rows.Add(SafeRead(reader, "TABLE_NAME") + "." + SafeRead(reader, "COLUMN_NAME") + ":" + SafeRead(reader, "DATA_TYPE"));
                }
            }
            return string.Join("; ", rows.Take(120).ToArray());
        }


        private static int ResolvePageFileIdFromSql(SqlConnection connection, ProjectRstSqlBusAuditRequest request, out string source, List<string> warnings, List<string> logs)
        {
            source = string.Empty;
            warnings = warnings ?? new List<string>();
            logs = logs ?? new List<string>();

            if (!TableExists(connection, "tew_file"))
            {
                warnings.Add("tew_file table was not found; pageFileId could not be inferred from SQL metadata.");
                return 0;
            }

            List<SqlColumnInfo> columns = ReadColumns(connection, "tew_file");
            if (!columns.Any(c => string.Equals(c.Name, "fil_id", StringComparison.OrdinalIgnoreCase)))
            {
                warnings.Add("tew_file.fil_id was not found; pageFileId could not be inferred from SQL metadata.");
                return 0;
            }

            List<string> filters = new List<string>();
            List<Action<SqlCommand>> binders = new List<Action<SqlCommand>>();
            int parameterIndex = 0;

            string tag = Safe(request.PageTag);
            string tagNoLeadingZero = tag.TrimStart('0');
            string markText = request.PageMark > 0 ? request.PageMark.ToString(CultureInfo.InvariantCulture) : string.Empty;
            string pageName = Safe(request.PageName);

            foreach (SqlColumnInfo column in columns)
            {
                if (string.Equals(column.Name, "fil_id", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string lower = column.Name.ToLowerInvariant();
                bool likelyPageIdentity = lower.Contains("tag") || lower.Contains("mark") || lower.Contains("title")
                    || lower.Contains("name") || lower.Contains("description") || lower.Contains("label")
                    || lower.Contains("file") || lower.Contains("path");

                if (!likelyPageIdentity)
                {
                    continue;
                }

                if (column.IsString)
                {
                    if (!string.IsNullOrWhiteSpace(tag))
                    {
                        string parameter = "@p" + parameterIndex++.ToString(CultureInfo.InvariantCulture);
                        filters.Add("CONVERT(nvarchar(4000), " + QuoteSqlIdentifier(column.Name) + ") = " + parameter);
                        string captured = tag;
                        binders.Add(cmd => cmd.Parameters.Add(parameter, SqlDbType.NVarChar, 4000).Value = captured);
                    }

                    if (!string.IsNullOrWhiteSpace(tagNoLeadingZero) && !string.Equals(tagNoLeadingZero, tag, StringComparison.OrdinalIgnoreCase))
                    {
                        string parameter = "@p" + parameterIndex++.ToString(CultureInfo.InvariantCulture);
                        filters.Add("CONVERT(nvarchar(4000), " + QuoteSqlIdentifier(column.Name) + ") = " + parameter);
                        string captured = tagNoLeadingZero;
                        binders.Add(cmd => cmd.Parameters.Add(parameter, SqlDbType.NVarChar, 4000).Value = captured);
                    }

                    if (!string.IsNullOrWhiteSpace(markText))
                    {
                        string parameter = "@p" + parameterIndex++.ToString(CultureInfo.InvariantCulture);
                        filters.Add("CONVERT(nvarchar(4000), " + QuoteSqlIdentifier(column.Name) + ") = " + parameter);
                        string captured = markText;
                        binders.Add(cmd => cmd.Parameters.Add(parameter, SqlDbType.NVarChar, 4000).Value = captured);
                    }

                    if (!string.IsNullOrWhiteSpace(pageName))
                    {
                        string parameter = "@p" + parameterIndex++.ToString(CultureInfo.InvariantCulture);
                        filters.Add("CONVERT(nvarchar(4000), " + QuoteSqlIdentifier(column.Name) + ") LIKE " + parameter);
                        string captured = "%" + pageName + "%";
                        binders.Add(cmd => cmd.Parameters.Add(parameter, SqlDbType.NVarChar, 4000).Value = captured);
                    }
                }
                else if (column.IsInteger && request.PageMark > 0)
                {
                    string parameter = "@p" + parameterIndex++.ToString(CultureInfo.InvariantCulture);
                    filters.Add(QuoteSqlIdentifier(column.Name) + " = " + parameter);
                    int captured = request.PageMark;
                    binders.Add(cmd => cmd.Parameters.Add(parameter, SqlDbType.Int).Value = captured);
                }
            }

            if (filters.Count == 0)
            {
                warnings.Add("No safe tew_file identity columns were found for page tag/mark/name inference.");
                return 0;
            }

            bool hasFileType = columns.Any(c => string.Equals(c.Name, "fil_filetype", StringComparison.OrdinalIgnoreCase));
            string fileTypeFilter = hasFileType && request.PageFileType >= 0 ? " AND (fil_filetype = @PageFileType OR @PageFileType < 0)" : string.Empty;
            string sql = "SELECT TOP 50 fil_id FROM dbo.tew_file WHERE (" + string.Join(" OR ", filters.ToArray()) + ")" + fileTypeFilter + " ORDER BY fil_id";

            List<int> candidates = new List<int>();
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandTimeout = 10;
                foreach (Action<SqlCommand> binder in binders)
                {
                    binder(command);
                }
                if (hasFileType && request.PageFileType >= 0)
                {
                    command.Parameters.Add("@PageFileType", SqlDbType.Int).Value = request.PageFileType;
                }

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int candidate = SafeReadInt(reader, "fil_id");
                        if (candidate > 0 && !candidates.Contains(candidate))
                        {
                            candidates.Add(candidate);
                        }
                    }
                }
            }

            if (candidates.Count == 0)
            {
                warnings.Add("tew_file lookup did not find a page file id for tag='" + tag + "', mark='" + request.PageMark.ToString(CultureInfo.InvariantCulture) + "', name='" + pageName + "'.");
                return 0;
            }

            int best = 0;
            int bestCount = -1;
            foreach (int candidate in candidates)
            {
                int count = CountRstSegmentsForPage(connection, candidate);
                logs.Add("tew_file candidate fil_id=" + candidate.ToString(CultureInfo.InvariantCulture) + " rstSegmentCount=" + count.ToString(CultureInfo.InvariantCulture));
                if (count > bestCount)
                {
                    best = candidate;
                    bestCount = count;
                }
            }

            if (best > 0)
            {
                source = "tew_file lookup" + (bestCount > 0 ? " + tew_line R/S/T count" : string.Empty);
                if (candidates.Count > 1)
                {
                    warnings.Add("Multiple tew_file candidates matched the selected page; using fil_id=" + best.ToString(CultureInfo.InvariantCulture) + " because it has the highest R/S/T segment count.");
                }
                return best;
            }

            return 0;
        }

        private static bool TableExists(SqlConnection connection, string tableName)
        {
            using (SqlCommand command = new SqlCommand(@"
SELECT COUNT(*)
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME = @TableName;", connection))
            {
                command.Parameters.Add("@TableName", SqlDbType.NVarChar, 128).Value = tableName;
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
            }
        }

        private static List<SqlColumnInfo> ReadColumns(SqlConnection connection, string tableName)
        {
            List<SqlColumnInfo> columns = new List<SqlColumnInfo>();
            using (SqlCommand command = new SqlCommand(@"
SELECT COLUMN_NAME, DATA_TYPE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo'
  AND TABLE_NAME = @TableName
ORDER BY ORDINAL_POSITION;", connection))
            {
                command.Parameters.Add("@TableName", SqlDbType.NVarChar, 128).Value = tableName;
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        columns.Add(new SqlColumnInfo
                        {
                            Name = SafeRead(reader, "COLUMN_NAME"),
                            DataType = SafeRead(reader, "DATA_TYPE")
                        });
                    }
                }
            }
            return columns;
        }

        private static int CountRstSegmentsForPage(SqlConnection connection, int pageFileId)
        {
            using (SqlCommand command = new SqlCommand(@"
SELECT COUNT(*)
FROM dbo.tew_line AS l
INNER JOIN dbo.tew_equipotential AS e
    ON e.equ_id = l.lin_equ_id
WHERE l.lin_fil_id = @PageFileId
  AND e.equ_text IN ('R', 'S', 'T');", connection))
            {
                command.Parameters.Add("@PageFileId", SqlDbType.Int).Value = pageFileId;
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static string QuoteSqlIdentifier(string name)
        {
            return "[" + Safe(name).Replace("]", "]]" ) + "]";
        }

        private static List<ProjectRstSqlLineSegment> ReadSegments(SqlConnection connection, int pageFileId, List<string> phases)
        {
            List<ProjectRstSqlLineSegment> segments = new List<ProjectRstSqlLineSegment>();
            using (SqlCommand command = new SqlCommand(BuildSegmentSql(pageFileId), connection))
            {
                command.CommandTimeout = 20;
                command.Parameters.Add("@PageFileId", SqlDbType.Int).Value = pageFileId;
                command.Parameters.Add("@R", SqlDbType.NVarChar, 20).Value = phases.Contains("R", StringComparer.OrdinalIgnoreCase) ? "R" : "__disabled__";
                command.Parameters.Add("@S", SqlDbType.NVarChar, 20).Value = phases.Contains("S", StringComparer.OrdinalIgnoreCase) ? "S" : "__disabled__";
                command.Parameters.Add("@T", SqlDbType.NVarChar, 20).Value = phases.Contains("T", StringComparer.OrdinalIgnoreCase) ? "T" : "__disabled__";

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        ProjectRstSqlLineSegment segment = ReadSegment(reader);
                        segments.Add(segment);
                    }
                }
            }
            return segments;
        }

        private static string BuildSegmentSql(int pageFileId)
        {
            string pageFilter = pageFileId > 0 ? "AND l.lin_fil_id = @PageFileId" : string.Empty;
            return @"
SELECT
    l.lin_id,
    l.lin_fil_id,
    l.lin_mes_id,
    l.lin_handle,
    l.lin_ptstartx,
    l.lin_ptstarty,
    l.lin_ptendx,
    l.lin_ptendy,
    l.lin_lty_id,
    l.lin_equ_id,
    l.lin_linetype,
    l.lin_txtwire,
    e.equ_id,
    e.equ_text,
    e.equ_color,
    e.equ_sectionorgauge,
    lt.lty_name,
    lt.lty_color,
    lt.lty_wireformula,
    lt.lty_sectionorgauge
FROM dbo.tew_line AS l
INNER JOIN dbo.tew_equipotential AS e
    ON e.equ_id = l.lin_equ_id
LEFT JOIN dbo.tew_linktype AS lt
    ON lt.lty_id = l.lin_lty_id
WHERE e.equ_text IN (@R, @S, @T)
" + pageFilter + @"
ORDER BY l.lin_fil_id,
         CASE e.equ_text WHEN 'R' THEN 1 WHEN 'S' THEN 2 WHEN 'T' THEN 3 ELSE 9 END,
         l.lin_id;";
        }

        private static ProjectRstSqlLineSegment ReadSegment(SqlDataReader reader)
        {
            double x1 = SafeReadDouble(reader, "lin_ptstartx");
            double y1 = SafeReadDouble(reader, "lin_ptstarty");
            double x2 = SafeReadDouble(reader, "lin_ptendx");
            double y2 = SafeReadDouble(reader, "lin_ptendy");
            double dx = Math.Abs(x2 - x1);
            double dy = Math.Abs(y2 - y1);

            return new ProjectRstSqlLineSegment
            {
                LineId = SafeReadInt(reader, "lin_id"),
                PageFileId = SafeReadInt(reader, "lin_fil_id"),
                MesId = SafeReadInt(reader, "lin_mes_id"),
                Handle = SafeRead(reader, "lin_handle"),
                StartX = x1,
                StartY = y1,
                EndX = x2,
                EndY = y2,
                LinkTypeId = SafeReadInt(reader, "lin_lty_id"),
                EquipotentialId = SafeReadInt(reader, "equ_id"),
                Phase = SafeRead(reader, "equ_text"),
                Color = SafeRead(reader, "equ_color"),
                SectionOrGauge = SafeRead(reader, "equ_sectionorgauge"),
                LinkTypeName = SafeRead(reader, "lty_name"),
                WireText = SafeRead(reader, "lin_txtwire"),
                IsHorizontal = dy <= 0.5 && dx > 0.001,
                IsVertical = dx <= 0.5 && dy > 0.001,
                Length = Math.Sqrt(dx * dx + dy * dy)
            };
        }

        private static List<ProjectRstSqlPhaseSummary> BuildPhaseSummaries(List<ProjectRstSqlLineSegment> segments)
        {
            List<ProjectRstSqlPhaseSummary> summaries = new List<ProjectRstSqlPhaseSummary>();
            foreach (IGrouping<string, ProjectRstSqlLineSegment> group in segments.GroupBy(s => Safe(s.Phase).ToUpperInvariant()).OrderBy(g => PhaseOrder(g.Key)))
            {
                ProjectRstSqlLineSegment first = group.FirstOrDefault();
                ProjectRstSqlLineSegment main = group
                    .Where(s => s.IsHorizontal)
                    .OrderByDescending(s => s.Length)
                    .FirstOrDefault();

                ProjectRstSqlPhaseSummary summary = new ProjectRstSqlPhaseSummary
                {
                    Phase = group.Key,
                    EquipotentialId = first == null ? 0 : first.EquipotentialId,
                    Color = first == null ? string.Empty : first.Color,
                    SectionOrGauge = first == null ? string.Empty : first.SectionOrGauge,
                    LinkTypeName = first == null ? string.Empty : first.LinkTypeName,
                    SegmentCount = group.Count(),
                    HorizontalCount = group.Count(s => s.IsHorizontal),
                    VerticalCount = group.Count(s => s.IsVertical),
                    HasMainHorizontal = main != null,
                    MainHorizontalY = main == null ? 0 : (main.StartY + main.EndY) / 2.0,
                    MainHorizontalXMin = main == null ? 0 : Math.Min(main.StartX, main.EndX),
                    MainHorizontalXMax = main == null ? 0 : Math.Max(main.StartX, main.EndX)
                };
                summaries.Add(summary);
            }
            return summaries;
        }

        private static string BuildSvgPreview(List<ProjectRstSqlLineSegment> segments)
        {
            if (segments == null || segments.Count == 0)
            {
                return string.Empty;
            }

            double minX = segments.Min(s => Math.Min(s.StartX, s.EndX));
            double maxX = segments.Max(s => Math.Max(s.StartX, s.EndX));
            double minY = segments.Min(s => Math.Min(s.StartY, s.EndY));
            double maxY = segments.Max(s => Math.Max(s.StartY, s.EndY));
            double width = Math.Max(1, maxX - minX);
            double height = Math.Max(1, maxY - minY);
            double pad = Math.Max(10, Math.Max(width, height) * 0.05);
            double viewMinX = minX - pad;
            double viewMinY = minY - pad;
            double viewWidth = width + pad * 2;
            double viewHeight = height + pad * 2;

            StringBuilder svg = new StringBuilder();
            svg.Append("<svg xmlns='http://www.w3.org/2000/svg' viewBox='")
                .Append(Format(viewMinX)).Append(" ")
                .Append(Format(viewMinY)).Append(" ")
                .Append(Format(viewWidth)).Append(" ")
                .Append(Format(viewHeight)).Append("'>");
            svg.Append("<rect x='").Append(Format(viewMinX)).Append("' y='").Append(Format(viewMinY)).Append("' width='").Append(Format(viewWidth)).Append("' height='").Append(Format(viewHeight)).Append("' fill='#f8fbff' stroke='#cbd5e1' stroke-width='0.4'/>");

            foreach (ProjectRstSqlLineSegment segment in segments.OrderBy(s => PhaseOrder(s.Phase)).ThenByDescending(s => s.IsHorizontal).ThenBy(s => s.LineId))
            {
                string color = PhaseColor(segment.Phase, segment.Color);
                svg.Append("<line x1='").Append(Format(segment.StartX)).Append("' y1='").Append(Format(segment.StartY))
                    .Append("' x2='").Append(Format(segment.EndX)).Append("' y2='").Append(Format(segment.EndY))
                    .Append("' stroke='").Append(color).Append("' stroke-width='1.4' stroke-linecap='round'/>");
                if (segment.IsHorizontal)
                {
                    double labelX = Math.Min(segment.StartX, segment.EndX) + 1;
                    double labelY = ((segment.StartY + segment.EndY) / 2.0) - 1;
                    svg.Append("<text x='").Append(Format(labelX)).Append("' y='").Append(Format(labelY))
                        .Append("' font-size='3.5' fill='").Append(color).Append("'>")
                        .Append(EscapeXml(segment.Phase)).Append("</text>");
                }
            }

            svg.Append("</svg>");
            string raw = svg.ToString();
            return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
        }

        private static int PhaseOrder(string phase)
        {
            phase = Safe(phase).ToUpperInvariant();
            if (phase == "R") return 1;
            if (phase == "S") return 2;
            if (phase == "T") return 3;
            return 9;
        }

        private static string PhaseColor(string phase, string colorCode)
        {
            phase = Safe(phase).ToUpperInvariant();
            if (phase == "R") return "#111827";
            if (phase == "S") return "#f97316";
            if (phase == "T") return "#7f1d1d";
            colorCode = Safe(colorCode).ToUpperInvariant();
            if (colorCode == "BK") return "#111827";
            if (colorCode == "OG") return "#f97316";
            if (colorCode == "BN") return "#7f1d1d";
            return "#2563eb";
        }

        private static string SafeRead(SqlDataReader reader, string column)
        {
            try
            {
                object value = reader[column];
                return value == null || value == DBNull.Value ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static int SafeReadInt(SqlDataReader reader, string column)
        {
            int value;
            return int.TryParse(SafeRead(reader, column), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        private static double SafeReadDouble(SqlDataReader reader, string column)
        {
            double value;
            return double.TryParse(SafeRead(reader, column).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string Format(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string EscapeXml(string value)
        {
            return Safe(value).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
        }

        private static string SanitizeSqlError(Exception ex)
        {
            if (ex == null)
            {
                return string.Empty;
            }
            return Regex.Replace(ex.Message ?? string.Empty, @"Password\s*=\s*[^;]+", "Password=***", RegexOptions.IgnoreCase);
        }

        private static void WriteLog(ProjectRstSqlBusAuditRequest request, ProjectRstSqlBusAuditResult result)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, LogFileName);
                File.AppendAllText(path,
                    "--- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ---" + Environment.NewLine
                    + "projectId=" + (request == null ? 0 : request.ProjectId).ToString(CultureInfo.InvariantCulture) + Environment.NewLine
                    + "pageFileId=" + (result == null ? 0 : result.PageFileId).ToString(CultureInfo.InvariantCulture) + Environment.NewLine
                    + "pageFileIdSource=" + (result == null ? string.Empty : Safe(result.PageFileIdSource)) + Environment.NewLine
                    + "pageMark=" + (request == null ? 0 : request.PageMark).ToString(CultureInfo.InvariantCulture) + Environment.NewLine
                    + "pageDwgPath=" + (request == null ? string.Empty : Safe(request.PageDwgPath)) + Environment.NewLine
                    + "database=" + (result == null ? string.Empty : Safe(result.DatabaseName)) + Environment.NewLine
                    + "success=" + (result != null && result.Success).ToString(CultureInfo.InvariantCulture) + Environment.NewLine
                    + "rows=" + (result == null ? 0 : result.TotalRows).ToString(CultureInfo.InvariantCulture) + Environment.NewLine
                    + "warnings=" + (result == null || result.Warnings == null ? string.Empty : string.Join(" | ", result.Warnings.ToArray())) + Environment.NewLine,
                    Encoding.UTF8);
            }
            catch
            {
            }
        }

        private class SqlColumnInfo
        {
            public string Name { get; set; }
            public string DataType { get; set; }
            public bool IsString
            {
                get
                {
                    string value = Safe(DataType).ToLowerInvariant();
                    return value.Contains("char") || value.Contains("text") || value.Contains("xml");
                }
            }
            public bool IsInteger
            {
                get
                {
                    string value = Safe(DataType).ToLowerInvariant();
                    return value == "int" || value == "bigint" || value == "smallint" || value == "tinyint";
                }
            }
        }

        private class ConnectionInfo
        {
            public string Host { get; set; }
            public string User { get; set; }
            public string Password { get; set; }
            public bool IsValid
            {
                get { return !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(User); }
            }
        }
    }
}
