using Automation_API.Domain;
using System;
using System.IO;
using System.Web.Script.Serialization;

namespace Automation_API.Services
{
    public class MacroGeometryCacheStore
    {
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public string CacheFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API",
                    "MacroGeometryCache");
            }
        }

        public MacroGeometryResult TryLoad(string macroHash, string macroPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(macroHash))
                {
                    return null;
                }

                string path = GetCachePath(macroHash);
                if (!File.Exists(path))
                {
                    return null;
                }

                MacroGeometryResult result = serializer.Deserialize<MacroGeometryResult>(File.ReadAllText(path));
                if (result == null || !string.Equals(result.MacroHash, macroHash, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                result.FromCache = true;
                result.Logs.Add("Cache hit: " + path);
                return result;
            }
            catch
            {
                return null;
            }
        }

        public void Save(MacroGeometryResult result)
        {
            try
            {
                if (result == null || string.IsNullOrWhiteSpace(result.MacroHash))
                {
                    return;
                }

                Directory.CreateDirectory(CacheFolder);
                string json = serializer.Serialize(result);
                File.WriteAllText(GetCachePath(result.MacroHash), PrettyJson(json));
            }
            catch
            {
            }
        }

        public string GetCachePath(string macroHash)
        {
            return Path.Combine(CacheFolder, macroHash + ".json");
        }

        private static string PrettyJson(string json)
        {
            int indent = 0;
            bool quoted = false;
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\')) quoted = !quoted;
                if (!quoted && (ch == '{' || ch == '['))
                {
                    builder.Append(ch).AppendLine().Append(new string(' ', ++indent * 2));
                }
                else if (!quoted && (ch == '}' || ch == ']'))
                {
                    builder.AppendLine().Append(new string(' ', --indent * 2)).Append(ch);
                }
                else if (!quoted && ch == ',')
                {
                    builder.Append(ch).AppendLine().Append(new string(' ', indent * 2));
                }
                else if (!quoted && ch == ':')
                {
                    builder.Append(": ");
                }
                else
                {
                    builder.Append(ch);
                }
            }

            return builder.ToString();
        }
    }
}
