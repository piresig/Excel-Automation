using System;

namespace Automation_API.Domain
{
    public class MacroVariableAssignment
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public string Source { get; set; }
        public string EntityType { get; set; }
        public string Handle { get; set; }
        public string Layer { get; set; }
        public string ComponentTag { get; set; }
        public string ComponentName { get; set; }
        public string PreviewPath { get; set; }
        public int Line { get; set; }
        public bool IsSavedOnly { get; set; }
        public string Warning { get; set; }

        public MacroVariableAssignment()
        {
            Name = string.Empty;
            Value = string.Empty;
            Source = string.Empty;
            EntityType = string.Empty;
            Handle = string.Empty;
            Layer = string.Empty;
            ComponentTag = string.Empty;
            ComponentName = string.Empty;
            PreviewPath = string.Empty;
            Warning = string.Empty;
        }
    }
}
