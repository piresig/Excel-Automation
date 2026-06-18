using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class PageLayoutPreviewRequest
    {
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public string MacroDisplayName { get; set; }
        public int Quantity { get; set; }
        public string PageMode { get; set; }
        public int TargetPageId { get; set; }
        public string TargetPageDescription { get; set; }
        public string ApplicationDataFolder { get; set; }
        public string DefaultSchematicTitleBlock { get; set; }
        public double UsableMinX { get; set; }
        public double UsableMinY { get; set; }
        public double UsableMaxX { get; set; }
        public double UsableMaxY { get; set; }
        public string PlacementStrategy { get; set; }
        public int RequestedQuantity { get; set; }
        public int PlannedItemCount { get; set; }
        public int SelectedPageItemCount { get; set; }
        public int RemainingCount { get; set; }
        public int PageCount { get; set; }
        public string OverflowHandlingMode { get; set; }
        public int CurrentFitsCount { get; set; }
        public int CurrentRemainingCount { get; set; }
        public int PreviewPlannedCount { get; set; }
        public int PreviewPageCount { get; set; }
        public double MinSpacingX { get; set; }
        public double MinSpacingY { get; set; }
        public double AdjustedSpacingX { get; set; }
        public double AdjustedSpacingY { get; set; }
        public int AdjustedGridRows { get; set; }
        public int AdjustedGridColumns { get; set; }
        public bool OverlapDetected { get; set; }
        public int OutsideUsableAreaCount { get; set; }
        public bool CouldFitAllOnCurrentPage { get; set; }
        public int SplitPageCount { get; set; }
        public int SelectedPlanItemCount { get; set; }
        public int SelectedPageCount { get; set; }
        public string SelectedPlacementPlanVersion { get; set; }
        public string SelectedPlacementPlanGeneratedAt { get; set; }
        public string SourceOfPlacementPlan { get; set; }
        public double PredictedX { get; set; }
        public double PredictedY { get; set; }
        public double MacroWidth { get; set; }
        public double MacroHeight { get; set; }
        public double InsertionBaseX { get; set; }
        public double InsertionBaseY { get; set; }
        public double OffsetCenterX { get; set; }
        public double OffsetCenterY { get; set; }
        public double OffsetMinX { get; set; }
        public double OffsetMinY { get; set; }
        public double OffsetMaxX { get; set; }
        public double OffsetMaxY { get; set; }
        public List<PageLayoutPreviewItem> Items { get; set; }

        public PageLayoutPreviewRequest()
        {
            MacroName = string.Empty;
            MacroDisplayName = string.Empty;
            PageMode = string.Empty;
            TargetPageDescription = string.Empty;
            ApplicationDataFolder = string.Empty;
            DefaultSchematicTitleBlock = string.Empty;
            PlacementStrategy = string.Empty;
            OverflowHandlingMode = "current";
            SelectedPlacementPlanVersion = string.Empty;
            SelectedPlacementPlanGeneratedAt = string.Empty;
            SourceOfPlacementPlan = string.Empty;
            Items = new List<PageLayoutPreviewItem>();
        }
    }
}
