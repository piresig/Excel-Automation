namespace Automation_API.Services
{
    public class MacroFolderResolveResult
    {
        public bool Success { get; set; }
        public int MacroId { get; set; }
        public string MacroRoot { get; set; }
        public string MacroFolder { get; set; }
        public string DatabasePath { get; set; }
        public string Message { get; set; }
    }

    public class UserConfigurationsValidationResult
    {
        public bool ApplicationDataFolderFound { get; set; }
        public bool MacroRootFound { get; set; }
        public string ApplicationDataFolder { get; set; }
        public string MacroRoot { get; set; }
        public string Message { get; set; }
    }
}
