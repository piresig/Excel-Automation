using Automation_API.Comandos;
using Automation_API.Domain;
using System;
using System.IO;
using System.Web.Script.Serialization;

namespace Automation_API.Services
{
    public class UserConfigurationsStore
    {
        private const string CompanyFolder = "SKA";
        private const string ProductFolder = "Automation_API";
        private const string SettingsFileName = "settings.json";
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer();

        public string SettingsFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    CompanyFolder,
                    ProductFolder);
            }
        }

        public string SettingsFilePath
        {
            get { return Path.Combine(SettingsFolder, SettingsFileName); }
        }

        public UserConfigurations Load()
        {
            try
            {
                if (!File.Exists(SettingsFilePath))
                {
                    return CreateDefaultsFromAppPaths();
                }

                string json = File.ReadAllText(SettingsFilePath);
                UserConfigurations configurations = serializer.Deserialize<UserConfigurations>(json);
                return Normalize(configurations, json);
            }
            catch
            {
                return CreateDefaultsFromAppPaths();
            }
        }

        public void Save(UserConfigurations configurations)
        {
            Directory.CreateDirectory(SettingsFolder);
            UserConfigurations normalized = Normalize(configurations);
            File.WriteAllText(SettingsFilePath, serializer.Serialize(ToPlacementConfiguration(normalized)));
        }

        public UserConfigurationsValidationResult Validate(UserConfigurations configurations)
        {
            UserConfigurations normalized = Normalize(configurations);
            UserConfigurationsValidationResult result = new UserConfigurationsValidationResult
            {
                ApplicationDataFolder = normalized.ApplicationDataFolder,
                ApplicationDataFolderFound = Directory.Exists(normalized.ApplicationDataFolder)
            };

            if (!result.ApplicationDataFolderFound)
            {
                result.Message = "Application Data Folder nao encontrada.";
                return result;
            }

            string macroRoot = ResolveMacroRoot(normalized.ApplicationDataFolder);
            result.MacroRoot = macroRoot;
            result.MacroRootFound = !string.IsNullOrWhiteSpace(macroRoot);
            result.Message = result.MacroRootFound
                ? "Application Data Folder e pasta de macros encontradas."
                : "Application Data Folder encontrada, mas nenhuma pasta de macros foi localizada.";

            return result;
        }

        public string ResolveMacroRoot(string applicationDataFolder)
        {
            if (string.IsNullOrWhiteSpace(applicationDataFolder))
            {
                return null;
            }

            string[] names = { "Macros", "Macro", "macros" };
            foreach (string name in names)
            {
                string candidate = Path.Combine(applicationDataFolder, name);
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        public PageLayoutProfile ToPageLayoutProfile(UserConfigurations configurations)
        {
            UserConfigurations normalized = Normalize(configurations);
            return new PageLayoutProfile
            {
                UsableMinX = normalized.UsableMinX,
                UsableMinY = normalized.UsableMinY,
                UsableWidth = normalized.UsableWidth,
                UsableHeight = normalized.UsableHeight,
                UsableMaxXValue = normalized.UsableMaxX,
                UsableMaxYValue = normalized.UsableMaxY,
                MarginX = 0,
                MarginY = 0,
                GapX = 0,
                GapY = 0,
                CalibrationOffsetX = 0,
                CalibrationOffsetY = 0
            };
        }

        private UserConfigurations CreateDefaultsFromAppPaths()
        {
            UserConfigurations defaults = UserConfigurations.CreateDefault();
            defaults.ApplicationDataFolder = AppPaths.GetSavedApplicationDataFolder();
            return Normalize(defaults);
        }

        private static UserConfigurations Normalize(UserConfigurations configurations)
        {
            return Normalize(configurations, null);
        }

        private static UserConfigurations Normalize(UserConfigurations configurations, string sourceJson)
        {
            UserConfigurations defaults = UserConfigurations.CreateDefault();
            if (configurations == null)
            {
                return defaults;
            }

            double minX = NormalizeNumber(configurations.UsableMinX, defaults.UsableMinX, sourceJson, "UsableMinX", allowZero: true, mustBePositive: false);
            double minY = NormalizeNumber(configurations.UsableMinY, defaults.UsableMinY, sourceJson, "UsableMinY", allowZero: true, mustBePositive: false);
            double width = NormalizeNumber(configurations.UsableWidth, defaults.UsableWidth, sourceJson, "UsableWidth", allowZero: false, mustBePositive: true);
            double height = NormalizeNumber(configurations.UsableHeight, defaults.UsableHeight, sourceJson, "UsableHeight", allowZero: false, mustBePositive: true);
            double maxX = NormalizeNumber(configurations.UsableMaxX, defaults.UsableMaxX, sourceJson, "UsableMaxX", allowZero: false, mustBePositive: false);
            double maxY = NormalizeNumber(configurations.UsableMaxY, defaults.UsableMaxY, sourceJson, "UsableMaxY", allowZero: false, mustBePositive: false);

            if (maxX <= minX)
            {
                maxX = JsonContainsProperty(sourceJson, "UsableWidth") ? minX + width : defaults.UsableMaxX;
            }

            if (maxY <= minY)
            {
                maxY = JsonContainsProperty(sourceJson, "UsableHeight") ? minY + height : defaults.UsableMaxY;
            }

            if (maxX <= minX)
            {
                minX = defaults.UsableMinX;
                maxX = defaults.UsableMaxX;
            }

            if (maxY <= minY)
            {
                minY = defaults.UsableMinY;
                maxY = defaults.UsableMaxY;
            }

            UserConfigurations normalized = new UserConfigurations
            {
                ApplicationDataFolder = string.IsNullOrWhiteSpace(configurations.ApplicationDataFolder) ? defaults.ApplicationDataFolder : configurations.ApplicationDataFolder.Trim(),
                UseFullPageAutomatically = !JsonContainsProperty(sourceJson, "UseFullPageAutomatically") ? defaults.UseFullPageAutomatically : configurations.UseFullPageAutomatically,
                UseCustomUsableArea = JsonContainsProperty(sourceJson, "UseCustomUsableArea") && configurations.UseCustomUsableArea,
                UsableMinX = minX,
                UsableMinY = minY,
                UsableMaxX = maxX,
                UsableMaxY = maxY,
                UsableWidth = maxX - minX,
                UsableHeight = maxY - minY,
                MarginX = defaults.MarginX,
                MarginY = defaults.MarginY,
                GapX = defaults.GapX,
                GapY = defaults.GapY,
                CalibrationOffsetX = defaults.CalibrationOffsetX,
                CalibrationOffsetY = defaults.CalibrationOffsetY
            };

            if (normalized.UsableMaxX > normalized.UsableMinX)
            {
                normalized.UsableWidth = normalized.UsableMaxX - normalized.UsableMinX;
            }

            if (normalized.UsableMaxY > normalized.UsableMinY)
            {
                normalized.UsableHeight = normalized.UsableMaxY - normalized.UsableMinY;
            }

            return normalized;
        }

        private static UserPlacementConfiguration ToPlacementConfiguration(UserConfigurations configurations)
        {
            return new UserPlacementConfiguration
            {
                ApplicationDataFolder = configurations.ApplicationDataFolder,
                UseFullPageAutomatically = configurations.UseFullPageAutomatically,
                UseCustomUsableArea = configurations.UseCustomUsableArea,
                UsableMinX = configurations.UsableMinX,
                UsableMinY = configurations.UsableMinY,
                UsableMaxX = configurations.UsableMaxX,
                UsableMaxY = configurations.UsableMaxY
            };
        }

        private static double NormalizeNumber(double value, double fallback, string sourceJson, string propertyName, bool allowZero, bool mustBePositive)
        {
            if (!string.IsNullOrWhiteSpace(sourceJson) && !JsonContainsProperty(sourceJson, propertyName))
            {
                return fallback;
            }

            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }

            if (mustBePositive && value <= 0)
            {
                return fallback;
            }

            if (!allowZero && value == 0)
            {
                return fallback;
            }

            return value;
        }

        private static bool JsonContainsProperty(string json, string propertyName)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return true;
            }

            return json.IndexOf("\"" + propertyName + "\"", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
