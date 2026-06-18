using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class BusWireAlignmentRequest
    {
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public int ProjectId { get; set; }
        public int PageFileId { get; set; }
        public int PageMark { get; set; }
        public int PageId { get; set; }
        public string PageName { get; set; }
        public string PageTag { get; set; }
        public int PageFileType { get; set; }
        public string PageDwgPath { get; set; }
        public string ApplicationDataFolder { get; set; }
        public List<string> TargetPhases { get; set; }
        public double UsableMinX { get; set; }
        public double UsableMinY { get; set; }
        public double UsableMaxX { get; set; }
        public double UsableMaxY { get; set; }
        public double CurrentPlacementX { get; set; }
        public double CurrentPlacementY { get; set; }
        public double MacroWidth { get; set; }
        public double MacroHeight { get; set; }
        public double InsertionBaseX { get; set; }
        public double InsertionBaseY { get; set; }
        public double OffsetMinX { get; set; }
        public double OffsetMinY { get; set; }
        public double OffsetMaxX { get; set; }
        public double OffsetMaxY { get; set; }

        public BusWireAlignmentRequest()
        {
            MacroName = string.Empty;
            PageName = string.Empty;
            PageTag = string.Empty;
            PageDwgPath = string.Empty;
            ApplicationDataFolder = string.Empty;
            TargetPhases = new List<string> { "R", "S", "T" };
        }
    }
}
