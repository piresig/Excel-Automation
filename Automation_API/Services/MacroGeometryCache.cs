using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Automation_API.Services
{
    public class MacroGeometryCache
    {
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public string CacheFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
            }
        }

        public string CacheFilePath
        {
            get { return Path.Combine(CacheFolder, "macro_geometry_cache.json"); }
        }

        public MacroGeometry TryGet(int macroId, string databasePath)
        {
            try
            {
                FileInfo info = new FileInfo(databasePath);
                if (!info.Exists)
                {
                    return null;
                }

                MacroCacheEntry entry = LoadEntries()
                    .FirstOrDefault(e =>
                        e.MacroId == macroId &&
                        string.Equals(e.DatabasePath, databasePath, StringComparison.OrdinalIgnoreCase) &&
                        e.DatabaseSize == info.Length &&
                        e.DatabaseLastWriteTimeUtc == info.LastWriteTimeUtc &&
                        e.Geometry != null);

                if (entry == null)
                {
                    return null;
                }

                entry.Geometry.Source = "cache";
                return entry.Geometry;
            }
            catch
            {
                return null;
            }
        }

        public void Save(int macroId, string macroFolder, string databasePath, MacroGeometry geometry)
        {
            try
            {
                FileInfo info = new FileInfo(databasePath);
                if (!info.Exists || geometry == null)
                {
                    return;
                }

                List<MacroCacheEntry> entries = LoadEntries()
                    .Where(e => !(e.MacroId == macroId && string.Equals(e.DatabasePath, databasePath, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                entries.Add(new MacroCacheEntry
                {
                    MacroId = macroId,
                    MacroFolder = macroFolder,
                    DatabasePath = databasePath,
                    DatabaseSize = info.Length,
                    DatabaseLastWriteTimeUtc = info.LastWriteTimeUtc,
                    Geometry = geometry,
                    AnalyzedAtUtc = DateTime.UtcNow
                });

                Directory.CreateDirectory(CacheFolder);
                File.WriteAllText(CacheFilePath, serializer.Serialize(entries));
            }
            catch
            {
            }
        }

        private List<MacroCacheEntry> LoadEntries()
        {
            try
            {
                if (!File.Exists(CacheFilePath))
                {
                    return new List<MacroCacheEntry>();
                }

                return serializer.Deserialize<List<MacroCacheEntry>>(File.ReadAllText(CacheFilePath)) ?? new List<MacroCacheEntry>();
            }
            catch
            {
                return new List<MacroCacheEntry>();
            }
        }
    }
}
