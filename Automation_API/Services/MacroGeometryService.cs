using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Automation_API.Services
{
    public class MacroGeometryService
    {
        private readonly UserConfigurationsStore configurationsStore;
        private readonly MacroFolderResolver folderResolver;
        private readonly MacroGeometryCacheStore cache;
        private readonly MacroGeometryAnalyzer analyzer;

        public MacroGeometryService()
        {
            configurationsStore = new UserConfigurationsStore();
            folderResolver = new MacroFolderResolver(configurationsStore);
            cache = new MacroGeometryCacheStore();
            analyzer = new MacroGeometryAnalyzer();
        }

        public MacroGeometryResult GetGeometryByMacroId(int macroId, string macroName = null)
        {
            UserConfigurations configurations = configurationsStore.Load();
            if (string.IsNullOrWhiteSpace(configurations.ApplicationDataFolder))
            {
                return new MacroGeometryResult
                {
                    Success = false,
                    Message = "Application Data Folder nao configurada."
                };
            }

            MacroFolderResolveResult resolved = folderResolver.Resolve(configurations.ApplicationDataFolder, macroId);
            if (!resolved.Success)
            {
                return new MacroGeometryResult
                {
                    Success = false,
                    Message = resolved.Message
                };
            }

            string macroHash = CalculateMacroHash(resolved.MacroFolder);
            MacroGeometryResult cached = cache.TryLoad(macroHash, resolved.MacroFolder);
            if (cached != null)
            {
                cached.Message = "Geometria carregada do cache.";
                return cached;
            }

            MacroGeometryResult analyzed = analyzer.Analyze(macroId, macroName, resolved.MacroFolder, resolved.DatabasePath);
            analyzed.MacroHash = macroHash;
            analyzed.MacroPath = resolved.MacroFolder;
            analyzed.Logs.Add("Macro hash calculated: " + macroHash);
            if (analyzed.Success)
            {
                analyzed.FromCache = false;
                analyzed.Logs.Add("Cache miss. Saving geometry cache.");
                cache.Save(analyzed);
            }

            return analyzed;
        }

        private static string CalculateMacroHash(string macroPath)
        {
            using (SHA256 sha = SHA256.Create())
            {
                if (File.Exists(macroPath))
                {
                    return HashBytes(sha.ComputeHash(File.ReadAllBytes(macroPath)));
                }

                List<string> files = Directory.GetFiles(macroPath, "*.*", SearchOption.AllDirectories)
                    .Where(f =>
                        string.Equals(Path.GetFileName(f), "tew_macro_data.sqlite", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Path.GetExtension(f), ".ewg", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Path.GetExtension(f), ".dwg", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                using (MemoryStream stream = new MemoryStream())
                {
                    foreach (string file in files)
                    {
                        byte[] name = System.Text.Encoding.UTF8.GetBytes(file.Substring(macroPath.Length).ToLowerInvariant());
                        byte[] content = File.ReadAllBytes(file);
                        stream.Write(name, 0, name.Length);
                        stream.Write(content, 0, content.Length);
                    }
                    return HashBytes(sha.ComputeHash(stream.ToArray()));
                }
            }
        }

        private static string HashBytes(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
