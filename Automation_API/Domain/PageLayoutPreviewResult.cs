using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class PageLayoutPreviewResult
    {
        public bool Success { get; set; }
        public string SvgDataUrl { get; set; }
        public string SvgPath { get; set; }
        public double PageWidth { get; set; }
        public double PageHeight { get; set; }
        public string TitleBlockName { get; set; }
        public string TitleBlockPath { get; set; }
        public List<string> TestedTitleBlockPaths { get; set; }
        public bool TitleBlockFound { get; set; }
        public bool UsedFallbackPage { get; set; }
        public PageLayoutPreviewArea UsableArea { get; set; }
        public List<PageLayoutPreviewItem> Items { get; set; }
        public List<PageLayoutPreviewPage> Pages { get; set; }
        public List<string> Warnings { get; set; }
        public int RequestedQuantity { get; set; }
        public int PlannedItemCount { get; set; }
        public int SelectedPageItemCount { get; set; }
        public int RemainingCount { get; set; }
        public int PageCount { get; set; }
        public int ActivePreviewPage { get; set; }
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
        public string MacroPreviewMode { get; set; }
        public bool MacroPreviewSuccess { get; set; }
        public List<string> MacroPreviewWarnings { get; set; }
        public string LayoutGeometrySource { get; set; }
        public double LayoutWidth { get; set; }
        public double LayoutHeight { get; set; }
        public string RenderGeometrySource { get; set; }
        public double RenderWidth { get; set; }
        public double RenderHeight { get; set; }
        public string FitsSource { get; set; }
        public int SmartPlacementFits { get; set; }
        public int PreviewFits { get; set; }
        public string FitMode { get; set; }
        public string SvgViewBox { get; set; }
        public string LabelMode { get; set; }
        public string YConvention { get; set; }
        public string SourceOfPlacementPlan { get; set; }
        public long ElapsedMs { get; set; }
        public string Message { get; set; }

        public PageLayoutPreviewResult()
        {
            SvgDataUrl = string.Empty;
            SvgPath = string.Empty;
            TitleBlockName = string.Empty;
            TitleBlockPath = string.Empty;
            TestedTitleBlockPaths = new List<string>();
            UsableArea = new PageLayoutPreviewArea();
            Items = new List<PageLayoutPreviewItem>();
            Pages = new List<PageLayoutPreviewPage>();
            Warnings = new List<string>();
            MacroPreviewWarnings = new List<string>();
            OverflowHandlingMode = "current";
            SelectedPlacementPlanVersion = string.Empty;
            SelectedPlacementPlanGeneratedAt = string.Empty;
            MacroPreviewMode = "bounding-box";
            LayoutGeometrySource = string.Empty;
            RenderGeometrySource = string.Empty;
            FitsSource = string.Empty;
            FitMode = string.Empty;
            SvgViewBox = string.Empty;
            LabelMode = string.Empty;
            YConvention = string.Empty;
            SourceOfPlacementPlan = string.Empty;
            Message = string.Empty;
        }
    }
}
