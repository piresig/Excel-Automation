using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class MacroComponentSlot
    {
        public string SlotKey { get; set; }
        public int SlotIndex { get; set; }
        public string DisplayName { get; set; }
        public string ManufacturerVariableName { get; set; }
        public string ManufacturerValue { get; set; }
        public string ReferenceVariableName { get; set; }
        public string ReferenceValue { get; set; }
        public string DescriptionVariableName { get; set; }
        public string DescriptionValue { get; set; }
        public string ComponentTag { get; set; }
        public string ComponentName { get; set; }
        public string TechnicalCode { get; set; }
        public string ComponentClass { get; set; }
        public string PreviewPath { get; set; }
        public string PreviewLabel { get; set; }
        public string PreviewFailureReason { get; set; }
        public bool PreviewAvailable { get; set; }
        public string Source { get; set; }
        public bool HasManufacturerVariable { get; set; }
        public bool HasReferenceVariable { get; set; }
        public List<string> RelatedVariableNames { get; set; }

        public MacroComponentSlot()
        {
            SlotKey = string.Empty;
            DisplayName = string.Empty;
            ManufacturerVariableName = string.Empty;
            ManufacturerValue = string.Empty;
            ReferenceVariableName = string.Empty;
            ReferenceValue = string.Empty;
            DescriptionVariableName = string.Empty;
            DescriptionValue = string.Empty;
            ComponentTag = string.Empty;
            ComponentName = string.Empty;
            TechnicalCode = string.Empty;
            ComponentClass = string.Empty;
            PreviewPath = string.Empty;
            PreviewLabel = "Preview unavailable";
            PreviewFailureReason = "thumbnail generation not implemented";
            Source = "macro-variables";
            RelatedVariableNames = new List<string>();
        }
    }
}
