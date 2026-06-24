using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class SqlBusAlignmentResult
    {
        public bool Success { get; set; }
        public string Source { get; set; }
        public string DatabaseName { get; set; }
        public int ProjectId { get; set; }
        public int PageFileId { get; set; }
        public string PageFileIdSource { get; set; }
        public int PageMark { get; set; }
        public string PageTag { get; set; }
        public SqlBusPhaseLine R { get; set; }
        public SqlBusPhaseLine S { get; set; }
        public SqlBusPhaseLine T { get; set; }
        public string SelectedAnchor { get; set; }
        public string BusOrientation { get; set; }
        public string RuleName { get; set; }
        public double PhaseSpacingRS { get; set; }
        public double PhaseSpacingST { get; set; }
        public double XOverlapMin { get; set; }
        public double XOverlapMax { get; set; }
        public double XOverlapWidth { get; set; }
        public double AnchorX { get; set; }
        public double AnchorY { get; set; }
        public double PageAnchorX { get; set; }
        public double PageAnchorY { get; set; }
        public double ProjectRX { get; set; }
        public double ProjectRY { get; set; }
        public string ProjectRSource { get; set; }
        public string InsertionPointRole { get; set; }
        public string AnchorRuleName { get; set; }
        public double MacroAnchorXRelativeToExportPosition { get; set; }
        public double MacroAnchorYRelativeToExportPosition { get; set; }
        public double MacroRRelativeX { get; set; }
        public double MacroRRelativeY { get; set; }
        public double MacroSRelativeX { get; set; }
        public double MacroSRelativeY { get; set; }
        public double MacroTRelativeX { get; set; }
        public double MacroTRelativeY { get; set; }
        public double ExpectedRY { get; set; }
        public double ExpectedSY { get; set; }
        public double ExpectedTY { get; set; }
        public double DeltaR { get; set; }
        public double DeltaS { get; set; }
        public double DeltaT { get; set; }
        public string MacroAnchorSource { get; set; }
        public string MacroAnchorDiagnostic { get; set; }
        public double OffsetX { get; set; }
        public double OffsetY { get; set; }
        public double UserOffsetX { get; set; }
        public double UserOffsetY { get; set; }
        public double DefaultOffsetX { get; set; }
        public double DefaultOffsetY { get; set; }
        public double FinalPositionX { get; set; }
        public double FinalPositionY { get; set; }
        public int PositionX { get; set; }
        public int PositionY { get; set; }
        public int Quantity { get; set; }
        public double QuantitySpacingX { get; set; }
        public string QuantitySpacingSource { get; set; }
        public string QuantityOptimizationMode { get; set; }
        public string QuantityOverflowMode { get; set; }
        public string RequestedQuantityOverflowMode { get; set; }
        public int QuantityOverflowTargetPageMark { get; set; }
        public string QuantityOverflowTargetPageTag { get; set; }
        public string QuantityOverflowTargetPageDescription { get; set; }
        public int QuantityPagesUsed { get; set; }
        public double QuantityAvailableStartX { get; set; }
        public double QuantityAvailableEndX { get; set; }
        public double QuantityGroupStartX { get; set; }
        public double QuantityGroupEndX { get; set; }
        public double QuantityGroupWidth { get; set; }
        public double QuantityMinSpacingX { get; set; }
        public double QuantityPreferredSpacingX { get; set; }
        public bool QuantityPlanAllInsideRBusRange { get; set; }
        public List<SqlBusPlacementInstance> QuantityPlan { get; set; }
        public double MacroMinX { get; set; }
        public double MacroMinY { get; set; }
        public double MacroMaxX { get; set; }
        public double MacroMaxY { get; set; }
        public double MacroWidth { get; set; }
        public double MacroHeight { get; set; }
        public string MacroGeometrySource { get; set; }
        public bool Fallback { get; set; }
        public string Message { get; set; }
        public List<string> Warnings { get; set; }

        public SqlBusAlignmentResult()
        {
            Source = "sql-server";
            DatabaseName = string.Empty;
            PageFileIdSource = string.Empty;
            PageTag = string.Empty;
            R = new SqlBusPhaseLine { Name = "R" };
            S = new SqlBusPhaseLine { Name = "S" };
            T = new SqlBusPhaseLine { Name = "T" };
            SelectedAnchor = "R";
            BusOrientation = "horizontal";
            RuleName = "HorizontalBusCenterRule";
            ProjectRSource = string.Empty;
            InsertionPointRole = string.Empty;
            AnchorRuleName = string.Empty;
            MacroAnchorSource = string.Empty;
            MacroAnchorDiagnostic = string.Empty;
            MacroGeometrySource = string.Empty;
            Quantity = 1;
            QuantitySpacingSource = string.Empty;
            QuantityOptimizationMode = string.Empty;
            QuantityOverflowMode = "current-page-only";
            RequestedQuantityOverflowMode = string.Empty;
            QuantityOverflowTargetPageMark = 0;
            QuantityOverflowTargetPageTag = string.Empty;
            QuantityOverflowTargetPageDescription = string.Empty;
            QuantityPagesUsed = 1;
            QuantityPlanAllInsideRBusRange = true;
            QuantityPlan = new List<SqlBusPlacementInstance>();
            Message = string.Empty;
            Warnings = new List<string>();
        }
    }

    public class SqlBusPlacementInstance
    {
        public int Index { get; set; }
        public double PositionX { get; set; }
        public double PositionY { get; set; }
        public int RoundedPositionX { get; set; }
        public int RoundedPositionY { get; set; }
        public bool InsideRBusRange { get; set; }
        public int PageIndex { get; set; }
        public int PageMark { get; set; }
        public string PageTag { get; set; }
        public string PageDescription { get; set; }
        public bool ExistingPage { get; set; }
        public string Warning { get; set; }

        public SqlBusPlacementInstance()
        {
            PageIndex = 1;
            PageTag = string.Empty;
            PageDescription = string.Empty;
            ExistingPage = true;
            Warning = string.Empty;
        }
    }

    public class SqlBusPhaseLine
    {
        public string Name { get; set; }
        public double Y { get; set; }
        public double XMin { get; set; }
        public double XMax { get; set; }
        public string Color { get; set; }
        public string Gauge { get; set; }
        public int EquipotentialId { get; set; }
        public int SegmentCount { get; set; }
        public bool Found { get; set; }

        public SqlBusPhaseLine()
        {
            Name = string.Empty;
            Color = string.Empty;
            Gauge = string.Empty;
        }
    }
}
