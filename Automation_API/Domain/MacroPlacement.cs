namespace Automation_API.Domain
{
    public class PageLayoutProfile
    {
        public double UsableMinX { get; set; }
        public double UsableMinY { get; set; }

        public double UsableWidth { get; set; }
        public double UsableHeight { get; set; }
        public double UsableMaxXValue { get; set; }
        public double UsableMaxYValue { get; set; }

        public double MarginX { get; set; }
        public double MarginY { get; set; }

        public double GapX { get; set; }
        public double GapY { get; set; }

        public double CalibrationOffsetX { get; set; }
        public double CalibrationOffsetY { get; set; }

        public double UsableMaxX { get { return UsableMaxXValue > UsableMinX ? UsableMaxXValue : UsableMinX + UsableWidth; } }
        public double UsableMaxY { get { return UsableMaxYValue > UsableMinY ? UsableMaxYValue : UsableMinY + UsableHeight; } }
        public double EffectiveUsableWidth { get { return UsableMaxX - UsableMinX; } }
        public double EffectiveUsableHeight { get { return UsableMaxY - UsableMinY; } }

        public double CenterX { get { return UsableMinX + EffectiveUsableWidth / 2.0; } }
        public double CenterY { get { return UsableMinY + EffectiveUsableHeight / 2.0; } }
    }

    public class MacroPlacement
    {
        public double PositionX { get; set; }
        public double PositionY { get; set; }

        public int PageMark { get; set; }

        public string Strategy { get; set; }
        public string LayoutCategory { get; set; }

        public int Columns { get; set; }
        public int Rows { get; set; }
        public int PerPage { get; set; }

        public double WidthRatio { get; set; }
        public double HeightRatio { get; set; }

        public string Message { get; set; }
    }

    public class SmartPlacementPlan
    {
        public string Status { get; set; }
        public int RequestedQuantity { get; set; }
        public int FittedQuantity { get; set; }
        public int MaxFitOnCurrentPage { get; set; }
        public int RemainingQuantity { get; set; }
        public int PageMark { get; set; }
        public int Columns { get; set; }
        public int Rows { get; set; }
        public double GapX { get; set; }
        public double GapY { get; set; }
        public UsableArea UsableArea { get; set; }
        public double MacroWidth { get; set; }
        public double MacroHeight { get; set; }
        public string Strategy { get; set; }
        public string Message { get; set; }
        public System.Collections.Generic.List<string> Warnings { get; set; }
        public System.Collections.Generic.List<PlacementItem> Items { get; set; }
        public System.Collections.Generic.List<MacroPlacement> Placements { get; set; }

        public SmartPlacementPlan()
        {
            Status = "FULL_FIT";
            Strategy = string.Empty;
            Message = string.Empty;
            Warnings = new System.Collections.Generic.List<string>();
            Items = new System.Collections.Generic.List<PlacementItem>();
            Placements = new System.Collections.Generic.List<MacroPlacement>();
        }
    }

    public class PlacementPlan : SmartPlacementPlan
    {
    }

    public class PlacementItem
    {
        public int Index { get; set; }
        public int Row { get; set; }
        public int Column { get; set; }
        public double InsertX { get; set; }
        public double InsertY { get; set; }
        public double PredictedMinX { get; set; }
        public double PredictedMinY { get; set; }
        public double PredictedMaxX { get; set; }
        public double PredictedMaxY { get; set; }
    }

    public class UsableArea
    {
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
        public double Width { get { return MaxX - MinX; } }
        public double Height { get { return MaxY - MinY; } }
        public string Source { get; set; }
    }

    public class MacroGeometryInput
    {
        public BoundingBoxInfo BoundingBox { get; set; }
        public OffsetFromInsertionInfo OffsetFromInsertion { get; set; }
        public string Source { get; set; }
    }

    public class PlacementExecutionResult
    {
        public string Status { get; set; }
        public int RequestedQuantity { get; set; }
        public int InsertedQuantity { get; set; }
        public int SkippedQuantity { get; set; }
        public int PagesCreated { get; set; }
        public System.Collections.Generic.List<PageInsertionSummary> Pages { get; set; }
        public System.Collections.Generic.List<string> Warnings { get; set; }

        public PlacementExecutionResult()
        {
            Status = "SUCCESS";
            Pages = new System.Collections.Generic.List<PageInsertionSummary>();
            Warnings = new System.Collections.Generic.List<string>();
        }
    }

    public class PageInsertionSummary
    {
        public int PageId { get; set; }
        public string PageName { get; set; }
        public int InsertedQuantity { get; set; }
        public int Rows { get; set; }
        public int Columns { get; set; }
        public double GapX { get; set; }
        public double GapY { get; set; }
    }
}
