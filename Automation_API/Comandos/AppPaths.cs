using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using EwAPI;

namespace Automation_API.Comandos
{
    internal static class AppPaths
    {
        private const string CompanyFolder = "SKA";
        private const string ProductFolder = "Automation_API";
        private const string TemplateFileName = "exa.xlsx";
        private const string SettingsFileName = "application-data-folder.txt";

        private static string BootstrapFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    CompanyFolder,
                    ProductFolder);
            }
        }

        private static string SettingsFilePath
        {
            get { return Path.Combine(BootstrapFolder, SettingsFileName); }
        }

        private static string AssemblyFolder
        {
            get
            {
                string location = Assembly.GetExecutingAssembly().Location;
                return string.IsNullOrWhiteSpace(location)
                    ? AppDomain.CurrentDomain.BaseDirectory
                    : Path.GetDirectoryName(location);
            }
        }

        public static string ApplicationDataFolder
        {
            get
            {
                Directory.CreateDirectory(BootstrapFolder);
                return BootstrapFolder;
            }
        }

        public static string ExcelAutomationFilePath
        {
            get { return Path.Combine(ApplicationDataFolder, TemplateFileName); }
        }

        public static string GetInstalledAssetPath(string fileName)
        {
            string[] candidates =
            {
                Path.Combine(AssemblyFolder, fileName),
                Path.Combine(AssemblyFolder, "Resources", fileName),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", fileName),
                Path.Combine(Directory.GetCurrentDirectory(), fileName),
                Path.Combine(Directory.GetCurrentDirectory(), "Resources", fileName),
                Path.Combine(BootstrapFolder, fileName),
                Path.Combine(@"C:\Automation_API", fileName)
            };

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        public static string ResolveApplicationDataFolder(IEwApplicationX application, IWin32Window owner = null)
        {
            return ApplicationDataFolder;
        }

        public static string GetSavedApplicationDataFolder()
        {
            return LoadSavedApplicationDataFolder();
        }

        private static string TryGetWorkingFolder(IEwApplicationX application)
        {
            if (application == null)
            {
                return null;
            }

            try
            {
                EwErrorCode errorCode;
                IEwEnvironmentX environment = application.getEwEnvironment(out errorCode);
                if (environment == null || errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return null;
                }

                string workingFolder = environment.getWorkingFolder(out errorCode);
                return errorCode == EwErrorCode.EW_NO_ERROR ? workingFolder : null;
            }
            catch
            {
                return null;
            }
        }

        private static string LoadSavedApplicationDataFolder()
        {
            try
            {
                string[] legacyFiles =
                {
                    SettingsFilePath,
                    Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                        CompanyFolder,
                        "AutomateExcel.Pro",
                        SettingsFileName)
                };

                foreach (string file in legacyFiles)
                {
                    if (!File.Exists(file))
                    {
                        continue;
                    }

                    string savedFolder = File.ReadAllText(file).Trim();
                    if (IsValidFolder(savedFolder))
                    {
                        return savedFolder;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private static void SaveApplicationDataFolder(string folder)
        {
            Directory.CreateDirectory(BootstrapFolder);
            File.WriteAllText(SettingsFilePath, folder ?? string.Empty);
        }

        private static bool IsValidFolder(string folder)
        {
            return !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder);
        }


        public static string GetUiAssetPath(string fileName)
        {
            string[] candidates =
            {
                Path.Combine(AssemblyFolder, "ui", fileName),
                Path.Combine(AssemblyFolder, fileName),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui", fileName),
                Path.Combine(ApplicationDataFolder, "ui", fileName),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName)
            };

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        public static string EnsureExcelAutomationFile(IEwApplicationX application = null, IWin32Window owner = null)
        {
            ResolveApplicationDataFolder(application, owner);
            Directory.CreateDirectory(ApplicationDataFolder);
            RemoveObsoleteExcelAutomationFile();

            string destinationPath = ExcelAutomationFilePath;
            if (!File.Exists(destinationPath))
            {
                string sourcePath = GetTemplateSourcePath();
                File.Copy(sourcePath, destinationPath, false);
            }

            return destinationPath;
        }

        private static void RemoveObsoleteExcelAutomationFile()
        {
            // The application data folder can be provided by SOLIDWORKS Electrical.
            // Do not delete unrelated user/project workbooks from that folder.
        }

        private static string GetTemplateSourcePath()
        {
            string templatePath = GetInstalledAssetPath(TemplateFileName);
            if (!string.IsNullOrEmpty(templatePath))
            {
                return templatePath;
            }

            throw new FileNotFoundException("Template padrao de automacao Excel nao encontrado.", TemplateFileName);
        }
    }
}
