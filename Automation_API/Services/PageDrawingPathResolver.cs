using Automation_API.Comandos;
using Automation_API.Domain;
using EwAPI;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Data.SQLite;

namespace Automation_API.Services
{
    public class PageDrawingPathResolver
    {
        private const int MaxScanFiles = 4000;
        private const int MaxScanDepth = 7;
        private static readonly TimeSpan MaxScanElapsed = TimeSpan.FromSeconds(5);

        private static readonly string[] DiscoveryKeywords =
        {
            "Page", "Drawing", "Document", "File", "Path", "Scheme", "Location", "Book"
        };

        private readonly IEwApplicationX application;

        public PageDrawingPathResolver(IEwApplicationX application)
        {
            this.application = application;
        }

        public PageDrawingPathResolveResult Resolve(BusWireAlignmentRequest request)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            PageDrawingPathResolveResult result = new PageDrawingPathResolveResult();
            request = Normalize(request);
            result.PageId = request.PageId;
            result.PageName = request.PageName;
            result.PageTag = request.PageTag;

            try
            {
                if (TryUseProvidedPath(request.PageDwgPath, result, "payload"))
                {
                    return Finish(result, stopwatch);
                }

                if (TryResolveByApi(request, result))
                {
                    return Finish(result, stopwatch);
                }

                TryResolveByProjectDatabase(request, result);
                if (result.Success)
                {
                    return Finish(result, stopwatch);
                }

                if (TryResolveByControlledScan(request, result))
                {
                    return Finish(result, stopwatch);
                }

                result.Success = false;
                result.Source = "fallback";
                result.ErrorMessage = "Page drawing file not resolved.";
                if (result.Warnings.Count == 0)
                {
                    result.Warnings.Add("No DWG/EWG/DXF candidate matched the selected page.");
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ShortError(ex);
            }
            finally
            {
                Finish(result, stopwatch);
                LogResolve(request, result);
            }

            return result;
        }

        public PageDrawingApiDiscoveryResult DiscoverApi()
        {
            PageDrawingApiDiscoveryResult result = new PageDrawingApiDiscoveryResult();
            try
            {
                Assembly assembly = typeof(IEwApplicationX).Assembly;
                result.AssemblyPath = assembly.Location ?? string.Empty;
                result.AssemblyVersion = assembly.GetName().Version == null ? string.Empty : assembly.GetName().Version.ToString();

                List<Type> types = AppDomain.CurrentDomain.GetAssemblies()
                    .SelectMany(SafeGetTypes)
                    .Where(IsRelevantType)
                    .OrderByDescending(TypeScore)
                    .ThenBy(t => t.FullName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (Type type in types)
                {
                    foreach (MemberInfo member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (!(member is MethodInfo) && !(member is PropertyInfo))
                        {
                            continue;
                        }

                        if (!IsRelevantMember(member))
                        {
                            continue;
                        }

                        MethodInfo method = member as MethodInfo;
                        PropertyInfo property = member as PropertyInfo;
                        result.Items.Add(new PageDrawingApiDiscoveryItem
                        {
                            TypeName = type.FullName,
                            MemberName = member.Name,
                            MemberKind = method == null ? "property" : "method",
                            Signature = method == null ? property.PropertyType.FullName + " " + property.Name : FormatSignature(method),
                            ReturnType = method == null ? property.PropertyType.FullName : method.ReturnType.FullName,
                            Parameters = method == null ? string.Empty : string.Join(", ", method.GetParameters().Select(FormatParameter).ToArray()),
                            Score = TypeScore(type) + MemberScore(member),
                            Notes = IsSafeGetterName(member.Name) ? "safe getter candidate" : string.Empty
                        });
                    }
                }

                result.Success = true;
                result.Message = "Page drawing API discovery completed.";
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Page drawing API discovery failed: " + ShortError(ex);
            }
            finally
            {
                LogDiscovery(result);
            }

            return result;
        }

        private bool TryResolveByApi(BusWireAlignmentRequest request, PageDrawingPathResolveResult result)
        {
            if (application == null)
            {
                result.Warnings.Add("SWE application object unavailable for API path resolution.");
                return false;
            }

            List<object> objects = new List<object>();
            AddObject(objects, application);
            AddObject(objects, TryInvokeGetter(application, "getEwDocumentCurrent"));
            AddObject(objects, TryInvokeGetter(application, "getEwProjectCurrent"));

            foreach (object item in objects)
            {
                string path = TryGetPathFromObject(item);
                if (TryUseProvidedPath(path, result, "api"))
                {
                    return true;
                }
            }

            result.Warnings.Add("No safe page drawing path getter returned a readable file.");
            return false;
        }

        private void TryResolveByProjectDatabase(BusWireAlignmentRequest request, PageDrawingPathResolveResult result)
        {
            List<string> tokens = BuildMatchTokens(request);
            if (tokens.Count == 0)
            {
                result.Warnings.Add("Project database lookup skipped; page id/tag/name missing.");
                return;
            }

            List<string> roots = BuildScanRoots(request.ApplicationDataFolder);
            int scanned = 0;
            foreach (string databasePath in SafeEnumerateDatabaseFiles(roots))
            {
                scanned++;
                if (scanned > 12)
                {
                    result.Warnings.Add("Project database lookup stopped at safety limit.");
                    return;
                }

                if (TryResolveFromSqliteDatabase(databasePath, tokens, result))
                {
                    result.Source = "project-database";
                    return;
                }
            }

            result.Warnings.Add("Project database lookup did not find a page drawing path.");
        }

        private bool TryResolveByControlledScan(BusWireAlignmentRequest request, PageDrawingPathResolveResult result)
        {
            List<string> roots = BuildScanRoots(request.ApplicationDataFolder);
            List<string> tokens = BuildMatchTokens(request);
            if (tokens.Count == 0)
            {
                result.Warnings.Add("Page id/tag/name missing; controlled scan has no reliable match token.");
                return false;
            }

            Stopwatch scanWatch = Stopwatch.StartNew();
            int scanned = 0;
            List<ScoredPath> matches = new List<ScoredPath>();
            foreach (string root in roots)
            {
                if (!Directory.Exists(root))
                {
                    result.Candidates.Add("scan-root missing: " + root);
                    continue;
                }

                foreach (string file in SafeEnumerateDrawingFiles(root, scanWatch))
                {
                    scanned++;
                    if (scanned > MaxScanFiles || scanWatch.Elapsed > MaxScanElapsed)
                    {
                        result.Warnings.Add("Project-folder scan stopped at safety limit.");
                        break;
                    }

                    int score = ScorePath(file, tokens, request);
                    if (score <= 0)
                    {
                        continue;
                    }

                    matches.Add(new ScoredPath { Path = file, Score = score });
                }
            }

            foreach (ScoredPath match in matches.OrderByDescending(m => m.Score).ThenByDescending(m => SafeLastWrite(m.Path)).Take(20))
            {
                result.Candidates.Add("score=" + match.Score.ToString(CultureInfo.InvariantCulture) + " " + match.Path);
            }

            ScoredPath selected = matches
                .OrderByDescending(m => m.Score)
                .ThenByDescending(m => SafeLastWrite(m.Path))
                .FirstOrDefault();
            if (selected == null)
            {
                return false;
            }

            result.Success = true;
            result.ResolvedPath = selected.Path;
            result.FileType = NormalizeExtension(selected.Path);
            result.Source = "project-folder-scan";
            return true;
        }

        private static bool TryUseProvidedPath(string path, PageDrawingPathResolveResult result, string source)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string cleaned = path.Trim().Trim('"');
            result.Candidates.Add(source + ": " + cleaned + " exists=" + File.Exists(cleaned).ToString(CultureInfo.InvariantCulture));
            if (!File.Exists(cleaned))
            {
                return false;
            }

            result.Success = true;
            result.ResolvedPath = cleaned;
            result.FileType = NormalizeExtension(cleaned);
            result.Source = source;
            return true;
        }

        private string TryGetPathFromObject(object source)
        {
            if (source == null)
            {
                return string.Empty;
            }

            foreach (string getter in new[]
            {
                "getFilePath", "getPath", "getDrawingPath", "getDocumentPath", "getLocation",
                "getFullPath", "getFileName", "getName"
            })
            {
                object value = TryInvokeGetter(source, getter);
                string path = value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
                if (LooksLikeDrawingPath(path))
                {
                    return path;
                }
            }

            return string.Empty;
        }

        private static object TryInvokeGetter(object source, string name)
        {
            if (source == null || string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            try
            {
                MethodInfo method = source.GetType().GetMethods()
                    .FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)
                        && (m.GetParameters().Length == 0
                            || (m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsByRef)));
                if (method == null)
                {
                    return null;
                }

                ParameterInfo[] parameters = method.GetParameters();
                object[] args = parameters.Length == 0
                    ? new object[0]
                    : new object[] { GetDefaultValue(parameters[0].ParameterType.GetElementType() ?? parameters[0].ParameterType) };
                return method.Invoke(source, args);
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerable<string> SafeEnumerateDrawingFiles(string root, Stopwatch stopwatch)
        {
            Queue<Tuple<string, int>> pending = new Queue<Tuple<string, int>>();
            pending.Enqueue(Tuple.Create(root, 0));
            while (pending.Count > 0 && stopwatch.Elapsed <= MaxScanElapsed)
            {
                Tuple<string, int> current = pending.Dequeue();
                string[] files = new string[0];
                string[] directories = new string[0];
                try
                {
                    files = Directory.GetFiles(current.Item1, "*.*", SearchOption.TopDirectoryOnly);
                }
                catch
                {
                }

                foreach (string file in files)
                {
                    string extension = Path.GetExtension(file);
                    if (string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(extension, ".ewg", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(extension, ".dxf", StringComparison.OrdinalIgnoreCase))
                    {
                        yield return file;
                    }
                }

                if (current.Item2 >= MaxScanDepth)
                {
                    continue;
                }

                try
                {
                    directories = Directory.GetDirectories(current.Item1);
                }
                catch
                {
                }

                foreach (string directory in directories)
                {
                    pending.Enqueue(Tuple.Create(directory, current.Item2 + 1));
                }
            }
        }

        private static IEnumerable<string> SafeEnumerateDatabaseFiles(List<string> roots)
        {
            HashSet<string> yielded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Stopwatch stopwatch = Stopwatch.StartNew();
            foreach (string root in roots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                {
                    continue;
                }

                Queue<Tuple<string, int>> pending = new Queue<Tuple<string, int>>();
                pending.Enqueue(Tuple.Create(root, 0));
                while (pending.Count > 0 && stopwatch.Elapsed <= MaxScanElapsed)
                {
                    Tuple<string, int> current = pending.Dequeue();
                    string[] files = new string[0];
                    string[] directories = new string[0];
                    try
                    {
                        files = Directory.GetFiles(current.Item1, "*.*", SearchOption.TopDirectoryOnly);
                    }
                    catch
                    {
                    }

                    foreach (string file in files)
                    {
                        string extension = Path.GetExtension(file);
                        if ((string.Equals(extension, ".sqlite", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(extension, ".db", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(extension, ".sdb", StringComparison.OrdinalIgnoreCase))
                            && yielded.Add(file))
                        {
                            yield return file;
                        }
                    }

                    if (current.Item2 >= MaxScanDepth)
                    {
                        continue;
                    }

                    try
                    {
                        directories = Directory.GetDirectories(current.Item1);
                    }
                    catch
                    {
                    }

                    foreach (string directory in directories)
                    {
                        pending.Enqueue(Tuple.Create(directory, current.Item2 + 1));
                    }
                }
            }
        }

        private static bool TryResolveFromSqliteDatabase(string databasePath, List<string> tokens, PageDrawingPathResolveResult result)
        {
            if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            {
                return false;
            }

            try
            {
                using (SQLiteConnection connection = new SQLiteConnection("Data Source=" + databasePath + ";Read Only=True;"))
                {
                    connection.Open();
                    foreach (string table in ReadCandidateTables(connection))
                    {
                        List<string> columns = ReadColumns(connection, table);
                        List<string> useful = columns.Where(IsDatabaseCandidateColumn).Take(16).ToList();
                        if (useful.Count == 0)
                        {
                            continue;
                        }

                        string sql = "SELECT " + string.Join(",", useful.Select(QuoteIdentifier).ToArray()) + " FROM " + QuoteIdentifier(table) + " LIMIT 500";
                        using (SQLiteCommand command = new SQLiteCommand(sql, connection))
                        using (SQLiteDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                List<string> values = new List<string>();
                                for (int i = 0; i < reader.FieldCount; i++)
                                {
                                    values.Add(reader.IsDBNull(i) ? string.Empty : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture));
                                }

                                string rowText = NormalizeToken(string.Join(" ", values.ToArray()));
                                if (!tokens.Any(t => rowText.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0))
                                {
                                    continue;
                                }

                                foreach (string value in values)
                                {
                                    string path = ExtractExistingDrawingPath(value, databasePath);
                                    if (!string.IsNullOrWhiteSpace(path))
                                    {
                                        result.Success = true;
                                        result.ResolvedPath = path;
                                        result.FileType = NormalizeExtension(path);
                                        result.Candidates.Add("project-database: " + Path.GetFileName(databasePath) + " table=" + table + " path=" + path);
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.Candidates.Add("project-database skipped: " + Path.GetFileName(databasePath) + " " + ShortError(ex));
            }

            return false;
        }

        private static List<string> ReadCandidateTables(SQLiteConnection connection)
        {
            List<string> tables = new List<string>();
            using (SQLiteCommand command = new SQLiteCommand("SELECT name FROM sqlite_master WHERE type='table'", connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    string name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
                    string normalized = name ?? string.Empty;
                    if (normalized.IndexOf("page", StringComparison.OrdinalIgnoreCase) >= 0
                        || normalized.IndexOf("drawing", StringComparison.OrdinalIgnoreCase) >= 0
                        || normalized.IndexOf("document", StringComparison.OrdinalIgnoreCase) >= 0
                        || normalized.IndexOf("file", StringComparison.OrdinalIgnoreCase) >= 0
                        || normalized.IndexOf("scheme", StringComparison.OrdinalIgnoreCase) >= 0
                        || normalized.IndexOf("fol", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        tables.Add(name);
                    }
                }
            }

            return tables.Take(30).ToList();
        }

        private static List<string> ReadColumns(SQLiteConnection connection, string table)
        {
            List<string> columns = new List<string>();
            using (SQLiteCommand command = new SQLiteCommand("PRAGMA table_info(" + QuoteIdentifier(table) + ")", connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    columns.Add(reader.IsDBNull(1) ? string.Empty : reader.GetString(1));
                }
            }

            return columns.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
        }

        private static bool IsDatabaseCandidateColumn(string column)
        {
            if (string.IsNullOrWhiteSpace(column))
            {
                return false;
            }

            return column.IndexOf("path", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("file", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("name", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("tag", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("mark", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("description", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("dwg", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("ewg", StringComparison.OrdinalIgnoreCase) >= 0
                || column.IndexOf("dxf", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ExtractExistingDrawingPath(string value, string databasePath)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            string cleaned = value.Trim().Trim('"');
            List<string> candidates = new List<string> { cleaned };
            if (!Path.IsPathRooted(cleaned))
            {
                candidates.Add(Path.Combine(Path.GetDirectoryName(databasePath) ?? string.Empty, cleaned));
            }

            foreach (string candidate in candidates)
            {
                if (LooksLikeDrawingPath(candidate) && File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private static string QuoteIdentifier(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }

        private static List<string> BuildScanRoots(string applicationDataFolder)
        {
            List<string> roots = new List<string>();
            AddRoot(roots, applicationDataFolder);
            AddRoot(roots, Path.Combine(applicationDataFolder ?? string.Empty, "Project"));
            AddRoot(roots, Path.Combine(applicationDataFolder ?? string.Empty, "Projects"));
            AddRoot(roots, Path.Combine(applicationDataFolder ?? string.Empty, "Drawing"));
            AddRoot(roots, Path.Combine(applicationDataFolder ?? string.Empty, "Drawings"));
            AddRoot(roots, AppPaths.GetSavedApplicationDataFolder());
            AddRoot(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SOLIDWORKS Electrical 2025"));
            return roots;
        }

        private static void AddRoot(List<string> roots, string value)
        {
            if (!string.IsNullOrWhiteSpace(value) && !roots.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(value);
            }
        }

        private static List<string> BuildMatchTokens(BusWireAlignmentRequest request)
        {
            List<string> tokens = new List<string>();
            AddToken(tokens, request.PageTag);
            AddToken(tokens, request.PageName);
            if (request.PageId > 0)
            {
                AddToken(tokens, request.PageId.ToString(CultureInfo.InvariantCulture));
                AddToken(tokens, request.PageId.ToString("000", CultureInfo.InvariantCulture));
            }

            return tokens;
        }

        private static void AddToken(List<string> tokens, string value)
        {
            string normalized = NormalizeToken(value);
            if (!string.IsNullOrWhiteSpace(normalized) && normalized.Length >= 2 && !tokens.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                tokens.Add(normalized);
            }
        }

        private static int ScorePath(string path, List<string> tokens, BusWireAlignmentRequest request)
        {
            string file = NormalizeToken(Path.GetFileNameWithoutExtension(path));
            string parent = NormalizeToken(Path.GetDirectoryName(path));
            int score = 0;
            foreach (string token in tokens)
            {
                if (string.Equals(file, token, StringComparison.OrdinalIgnoreCase))
                {
                    score += 100;
                }
                else if (file.StartsWith(token, StringComparison.OrdinalIgnoreCase) || file.EndsWith(token, StringComparison.OrdinalIgnoreCase))
                {
                    score += 60;
                }
                else if (file.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    score += 35;
                }
                else if (parent.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    score += 12;
                }
            }

            string ext = Path.GetExtension(path);
            if (string.Equals(ext, ".ewg", StringComparison.OrdinalIgnoreCase)) score += 4;
            if (string.Equals(ext, ".dwg", StringComparison.OrdinalIgnoreCase)) score += 3;
            if (request.PageFileType > 0 && parent.IndexOf(request.PageFileType.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase) >= 0) score += 2;
            return score;
        }

        private static BusWireAlignmentRequest Normalize(BusWireAlignmentRequest request)
        {
            request = request ?? new BusWireAlignmentRequest();
            request.PageName = Safe(request.PageName);
            request.PageTag = Safe(request.PageTag);
            request.PageDwgPath = Safe(request.PageDwgPath);
            request.ApplicationDataFolder = Safe(request.ApplicationDataFolder);
            return request;
        }

        private static PageDrawingPathResolveResult Finish(PageDrawingPathResolveResult result, Stopwatch stopwatch)
        {
            if (stopwatch != null && stopwatch.IsRunning)
            {
                stopwatch.Stop();
            }

            if (stopwatch != null)
            {
                result.ElapsedMs = stopwatch.ElapsedMilliseconds;
            }

            return result;
        }

        private static string NormalizeExtension(string path)
        {
            return (Path.GetExtension(path) ?? string.Empty).TrimStart('.').ToUpperInvariant();
        }

        private static bool LooksLikeDrawingPath(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string extension = Path.GetExtension(value.Trim().Trim('"'));
            return string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".ewg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".dxf", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return Regex.Replace(value, "[^A-Za-z0-9]+", string.Empty);
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static DateTime SafeLastWrite(string path)
        {
            try
            {
                return File.GetLastWriteTimeUtc(path);
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        private static object GetDefaultValue(Type type)
        {
            return type != null && type.IsValueType ? Activator.CreateInstance(type) : null;
        }

        private static void AddObject(List<object> objects, object value)
        {
            if (value != null && !objects.Contains(value))
            {
                objects.Add(value);
            }
        }

        private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null);
            }
            catch
            {
                return new Type[0];
            }
        }

        private static bool IsRelevantType(Type type)
        {
            if (type == null || string.IsNullOrWhiteSpace(type.FullName))
            {
                return false;
            }

            string name = type.FullName;
            return DiscoveryKeywords.Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                || string.Equals(type.Name, "IEwProjectPageX", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type.Name, "IEwProjectDrawingX", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type.Name, "IEwProjectDocumentX", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type.Name, "IEwProjectBookX", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type.Name, "IEwProjectX", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsRelevantMember(MemberInfo member)
        {
            string name = member == null ? string.Empty : member.Name;
            return DiscoveryKeywords.Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static int TypeScore(Type type)
        {
            if (type == null)
            {
                return 0;
            }

            int score = 0;
            foreach (string keyword in DiscoveryKeywords)
            {
                if (type.FullName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    score += 5;
                }
            }

            if (type.Name.StartsWith("IEwProject", StringComparison.OrdinalIgnoreCase)) score += 20;
            if (type.Name.IndexOf("Page", StringComparison.OrdinalIgnoreCase) >= 0) score += 12;
            if (type.Name.IndexOf("Drawing", StringComparison.OrdinalIgnoreCase) >= 0) score += 12;
            return score;
        }

        private static int MemberScore(MemberInfo member)
        {
            if (member == null)
            {
                return 0;
            }

            int score = 0;
            foreach (string keyword in DiscoveryKeywords)
            {
                if (member.Name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    score += 4;
                }
            }

            if (IsSafeGetterName(member.Name)) score += 20;
            if (member.Name.IndexOf("Path", StringComparison.OrdinalIgnoreCase) >= 0) score += 20;
            return score;
        }

        private static bool IsSafeGetterName(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && (name.StartsWith("get", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("is", StringComparison.OrdinalIgnoreCase));
        }

        private static string FormatSignature(MethodInfo method)
        {
            return method.ReturnType.FullName + " " + method.Name + "("
                + string.Join(", ", method.GetParameters().Select(FormatParameter).ToArray()) + ")";
        }

        private static string FormatParameter(ParameterInfo parameter)
        {
            string direction = parameter.IsOut ? "out " : parameter.ParameterType.IsByRef ? "ref " : string.Empty;
            Type type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType() : parameter.ParameterType;
            return direction + (type == null ? string.Empty : type.Name) + " " + parameter.Name;
        }

        private static string ShortError(Exception ex)
        {
            return ex == null ? string.Empty : ex.GetType().Name + ": " + ex.Message;
        }

        private static void LogResolve(BusWireAlignmentRequest request, PageDrawingPathResolveResult result)
        {
            try
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "] page drawing resolve");
                builder.AppendLine("pageId=" + request.PageId.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("pageName=" + request.PageName);
                builder.AppendLine("pageTag=" + request.PageTag);
                builder.AppendLine("success=" + result.Success.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("resolvedPath=" + result.ResolvedPath);
                builder.AppendLine("fileType=" + result.FileType);
                builder.AppendLine("source=" + result.Source);
                builder.AppendLine("elapsedMs=" + result.ElapsedMs.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("warnings=" + string.Join(" | ", result.Warnings.ToArray()));
                builder.AppendLine("errorMessage=" + result.ErrorMessage);
                foreach (string candidate in result.Candidates)
                {
                    builder.AppendLine("candidate=" + candidate);
                }

                AppendLog(builder.ToString());
            }
            catch
            {
            }
        }

        private static void LogDiscovery(PageDrawingApiDiscoveryResult result)
        {
            try
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "] page drawing API discovery");
                builder.AppendLine("assemblyPath=" + result.AssemblyPath);
                builder.AppendLine("assemblyVersion=" + result.AssemblyVersion);
                builder.AppendLine("success=" + result.Success.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("message=" + result.Message);
                foreach (PageDrawingApiDiscoveryItem item in result.Items.Take(300))
                {
                    builder.AppendLine(item.TypeName + " :: " + item.MemberName + " :: " + item.Signature);
                }

                AppendLog(builder.ToString());
            }
            catch
            {
            }
        }

        private static void AppendLog(string text)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "page-drawing-path-resolver.log"), text + Environment.NewLine, Encoding.UTF8);
        }

        private class ScoredPath
        {
            public string Path { get; set; }
            public int Score { get; set; }
        }
    }

    public class PageDrawingApiDiscoveryResult
    {
        public bool Success { get; set; }
        public string AssemblyPath { get; set; }
        public string AssemblyVersion { get; set; }
        public List<PageDrawingApiDiscoveryItem> Items { get; set; }
        public string Message { get; set; }

        public PageDrawingApiDiscoveryResult()
        {
            AssemblyPath = string.Empty;
            AssemblyVersion = string.Empty;
            Items = new List<PageDrawingApiDiscoveryItem>();
            Message = string.Empty;
        }
    }

    public class PageDrawingApiDiscoveryItem
    {
        public string TypeName { get; set; }
        public string MemberName { get; set; }
        public string MemberKind { get; set; }
        public string Signature { get; set; }
        public string ReturnType { get; set; }
        public string Parameters { get; set; }
        public int Score { get; set; }
        public string Notes { get; set; }

        public PageDrawingApiDiscoveryItem()
        {
            TypeName = string.Empty;
            MemberName = string.Empty;
            MemberKind = string.Empty;
            Signature = string.Empty;
            ReturnType = string.Empty;
            Parameters = string.Empty;
            Notes = string.Empty;
        }
    }
}
