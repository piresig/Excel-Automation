namespace Automation_API.Domain
{
    public sealed class MacroPlacementAnchor
    {
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public string AnchorName { get; set; }
        public double AnchorXRelativeToExportPosition { get; set; }
        public double AnchorYRelativeToExportPosition { get; set; }
        public double MacroRRelativeX { get; set; }
        public double MacroRRelativeY { get; set; }
        public double MacroSRelativeX { get; set; }
        public double MacroSRelativeY { get; set; }
        public double MacroTRelativeX { get; set; }
        public double MacroTRelativeY { get; set; }
        public bool HasMacroRstInputEndpoints { get; set; }
        public bool ExportInsertionPointIsR { get; set; }
        public double ProjectRLayoutOffsetX { get; set; }
        public double DefaultOffsetX { get; set; }
        public double DefaultOffsetY { get; set; }
        public double SqlBusQuantitySpacingX { get; set; }
        public string SqlBusQuantitySpacingSource { get; set; }
        public string Source { get; set; }
        public string Diagnostic { get; set; }

        public MacroPlacementAnchor()
        {
            MacroName = string.Empty;
            AnchorName = string.Empty;
            SqlBusQuantitySpacingSource = string.Empty;
            Source = string.Empty;
            Diagnostic = string.Empty;
        }
    }
}
