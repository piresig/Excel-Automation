namespace Automation_API.Domain
{
    public class PageLayoutPreviewItem
    {
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public string DisplayName { get; set; }
        public int QuantityIndex { get; set; }
        public int PageNumber { get; set; }
        public int PageId { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double BboxMinX { get; set; }
        public double BboxMinY { get; set; }
        public double BboxMaxX { get; set; }
        public double BboxMaxY { get; set; }
        public bool FitsUsableArea { get; set; }
        public bool Fits { get; set; }
        public string OutsideReason { get; set; }
        public string OverflowReason { get; set; }
        public string Label { get; set; }
        public string Source { get; set; }
        public string TargetPageId { get; set; }
        public string TargetPageName { get; set; }
        public string PlacementMode { get; set; }
        public string DrawingMode { get; set; }

        public PageLayoutPreviewItem()
        {
            MacroName = string.Empty;
            DisplayName = string.Empty;
            OutsideReason = string.Empty;
            OverflowReason = string.Empty;
            Label = string.Empty;
            Source = string.Empty;
            TargetPageId = string.Empty;
            TargetPageName = string.Empty;
            PlacementMode = string.Empty;
            DrawingMode = string.Empty;
        }
    }
}
