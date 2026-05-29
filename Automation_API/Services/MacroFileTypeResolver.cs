using Automation_API.Domain;
using System;
using System.Data.SQLite;
using System.Globalization;
using System.IO;

namespace Automation_API.Services
{
    public class MacroFileTypeResolver
    {
        private readonly UserConfigurationsStore configurationsStore;
        private readonly MacroFolderResolver folderResolver;

        public MacroFileTypeResolver()
            : this(new UserConfigurationsStore())
        {
        }

        public MacroFileTypeResolver(UserConfigurationsStore configurationsStore)
        {
            this.configurationsStore = configurationsStore ?? new UserConfigurationsStore();
            folderResolver = new MacroFolderResolver(this.configurationsStore);
        }

        public bool TryResolveByMacroId(int macroId, out int fileType, out string source)
        {
            fileType = 0;
            source = string.Empty;

            try
            {
                if (macroId <= 0)
                {
                    source = "invalid macro id";
                    return false;
                }

                UserConfigurations configurations = configurationsStore.Load();
                if (configurations == null || string.IsNullOrWhiteSpace(configurations.ApplicationDataFolder))
                {
                    source = "application data folder not configured";
                    return false;
                }

                MacroFolderResolveResult resolved = folderResolver.Resolve(configurations.ApplicationDataFolder, macroId);
                if (resolved == null || !resolved.Success || string.IsNullOrWhiteSpace(resolved.DatabasePath))
                {
                    source = resolved == null ? "macro folder not resolved" : resolved.Message;
                    return false;
                }

                return TryResolveFromDatabase(resolved.DatabasePath, out fileType, out source);
            }
            catch (Exception ex)
            {
                source = ex.Message;
                fileType = 0;
                return false;
            }
        }

        public bool TryResolveFromDatabase(string databasePath, out int fileType, out string source)
        {
            fileType = 0;
            source = string.Empty;

            if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            {
                source = "database not found";
                return false;
            }

            try
            {
                SQLiteConnectionStringBuilder builder = new SQLiteConnectionStringBuilder
                {
                    DataSource = databasePath,
                    ReadOnly = true,
                    FailIfMissing = true
                };

                using (SQLiteConnection connection = new SQLiteConnection(builder.ToString()))
                {
                    connection.Open();

                    using (SQLiteCommand command = connection.CreateCommand())
                    {
                        command.CommandText = "SELECT fil_filetype FROM tew_file WHERE fil_filetype IS NOT NULL LIMIT 1";
                        object value = command.ExecuteScalar();
                        int parsed;
                        if (TryParseInt(value, out parsed) && IsSupportedFileType(parsed))
                        {
                            fileType = parsed;
                            source = "Database/tew_macro_data.sqlite:tew_file.fil_filetype";
                            return true;
                        }

                        if (value != null)
                        {
                            source = "unsupported fil_filetype value: " + Convert.ToString(value, CultureInfo.InvariantCulture);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                source = ex.Message;
            }

            fileType = 0;
            return false;
        }

        private static bool TryParseInt(object value, out int result)
        {
            result = 0;
            if (value == null || value == DBNull.Value)
            {
                return false;
            }

            if (value is int)
            {
                result = (int)value;
                return true;
            }

            if (value is long)
            {
                long l = (long)value;
                if (l >= int.MinValue && l <= int.MaxValue)
                {
                    result = (int)l;
                    return true;
                }

                return false;
            }

            return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
        }

        private static bool IsSupportedFileType(int fileType)
        {
            return fileType == 0 || fileType == 1 || fileType == 5 || fileType == 9 || fileType == 12;
        }
    }
}
