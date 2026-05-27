using System;
using System.IO;

namespace Automation_API.Services
{
    public class MacroFolderResolver
    {
        private readonly UserConfigurationsStore configurationsStore;

        public MacroFolderResolver(UserConfigurationsStore configurationsStore)
        {
            this.configurationsStore = configurationsStore ?? new UserConfigurationsStore();
        }

        public MacroFolderResolveResult Resolve(string applicationDataFolder, int macroId)
        {
            MacroFolderResolveResult result = new MacroFolderResolveResult
            {
                MacroId = macroId
            };

            if (macroId <= 0)
            {
                result.Message = "Macro ID invalido.";
                return result;
            }

            if (string.IsNullOrWhiteSpace(applicationDataFolder) || !Directory.Exists(applicationDataFolder))
            {
                result.Message = "Application Data Folder nao configurada ou inexistente.";
                return result;
            }

            string macroRoot = configurationsStore.ResolveMacroRoot(applicationDataFolder);
            result.MacroRoot = macroRoot;
            if (string.IsNullOrWhiteSpace(macroRoot))
            {
                result.Message = "Pasta de macros nao encontrada. Esperado: Macros, Macro ou macros.";
                return result;
            }

            string macroIdText = macroId.ToString();
            string direct = Path.Combine(macroRoot, macroIdText);
            if (IsValidMacroFolder(direct))
            {
                return Success(result, direct);
            }

            try
            {
                foreach (string folder in Directory.GetDirectories(macroRoot, macroIdText, SearchOption.AllDirectories))
                {
                    if (string.Equals(Path.GetFileName(folder), macroIdText, StringComparison.OrdinalIgnoreCase) && IsValidMacroFolder(folder))
                    {
                        return Success(result, folder);
                    }
                }
            }
            catch (Exception ex)
            {
                result.Message = "Falha ao procurar pasta da macro: " + ex.Message;
                return result;
            }

            result.Message = "Pasta do Macro ID " + macroIdText + " nao encontrada ou sem Database\\tew_macro_data.sqlite.";
            return result;
        }

        private static MacroFolderResolveResult Success(MacroFolderResolveResult result, string macroFolder)
        {
            result.Success = true;
            result.MacroFolder = macroFolder;
            result.DatabasePath = Path.Combine(macroFolder, "Database", "tew_macro_data.sqlite");
            result.Message = "Pasta da macro encontrada.";
            return result;
        }

        private static bool IsValidMacroFolder(string folder)
        {
            return Directory.Exists(folder) && File.Exists(Path.Combine(folder, "Database", "tew_macro_data.sqlite"));
        }
    }
}
