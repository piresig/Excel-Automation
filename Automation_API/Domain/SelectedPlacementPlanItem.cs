namespace Automation_API.Domain
{
    public class SelectedPlacementPlanItem
    {
        public int Index { get; set; }
        public int QuantityIndex { get; set; }
        public int MacroId { get; set; }
        public string MacroName { get; set; }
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
        public string Source { get; set; }
        public string PlacementMode { get; set; }
        public string DrawingMode { get; set; }

        public SelectedPlacementPlanItem()
        {
            MacroName = string.Empty;
            Source = string.Empty;
            PlacementMode = string.Empty;
            DrawingMode = string.Empty;
            FitsUsableArea = true;
        }
    }
}
