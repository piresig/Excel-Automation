using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class BusWireAlignmentResult
    {
        public bool Success { get; set; }
        public bool PageDwgResolved { get; set; }
        public string PageDwgPath { get; set; }
        public string PageDrawingPathSource { get; set; }
        public List<string> PageDrawingPathCandidates { get; set; }
        public List<string> PageDrawingPathWarnings { get; set; }
        public string DxfPath { get; set; }
        public bool DxfExists { get; set; }
        public long DxfFileSize { get; set; }
        public int TotalEntities { get; set; }
        public string EntityTypeSummary { get; set; }
        public int TotalLineSegments { get; set; }
        public int HorizontalRawSegmentCount { get; set; }
        public int HorizontalYGroupCount { get; set; }
        public int RejectedHorizontalSegmentCount { get; set; }
        public List<BusWireCandidate> WireCandidates { get; set; }
        public List<BusWireGroupCandidate> BusGroups { get; set; }
        public BusWireGroupCandidate SelectedBusGroup { get; set; }
        public List<MacroConnectionAnchor> MacroAnchors { get; set; }
        public double SuggestedX { get; set; }
        public double SuggestedY { get; set; }
        public double DeltaX { get; set; }
        public double DeltaY { get; set; }
        public double Confidence { get; set; }
        public bool HasReliableMacroAnchors { get; set; }
        public bool PlacementSuggestionReliable { get; set; }
        public string MacroAnchorSource { get; set; }
        public string MacroDxfPath { get; set; }
        public int MacroAnchorCandidateCount { get; set; }
        public List<string> BusPhasesUsed { get; set; }
        public List<string> BusPhasesIgnored { get; set; }
        public int BusWireCountUsed { get; set; }
        public int BusWireCountIgnored { get; set; }
        public double PageDxfMinY { get; set; }
        public double PageDxfMaxY { get; set; }
        public double PageDxfYTransformBase { get; set; }
        public string PageDxfCoordinateMode { get; set; }
        public string BusSource { get; set; }
        public bool SqlBusAuditSuccess { get; set; }
        public string SqlBusDatabaseName { get; set; }
        public int SqlBusProjectId { get; set; }
        public int SqlBusPageFileId { get; set; }
        public string SqlBusPageFileIdSource { get; set; }
        public int SqlBusSegmentCount { get; set; }
        public string SqlBusPhaseSummary { get; set; }
        public double PlacementDeltaYSpread { get; set; }
        public double PlacementDeltaYTolerance { get; set; }
        public bool PlacementDeltaYConsistent { get; set; }
        public string PlacementDeltaYSummary { get; set; }
        public List<string> Warnings { get; set; }
        public string SvgDataUrl { get; set; }
        public string Message { get; set; }
        public long ElapsedMs { get; set; }

        public BusWireAlignmentResult()
        {
            PageDwgPath = string.Empty;
            PageDrawingPathSource = string.Empty;
            PageDrawingPathCandidates = new List<string>();
            PageDrawingPathWarnings = new List<string>();
            DxfPath = string.Empty;
            EntityTypeSummary = string.Empty;
            WireCandidates = new List<BusWireCandidate>();
            BusGroups = new List<BusWireGroupCandidate>();
            SelectedBusGroup = new BusWireGroupCandidate();
            MacroAnchors = new List<MacroConnectionAnchor>();
            Warnings = new List<string>();
            SvgDataUrl = string.Empty;
            MacroAnchorSource = string.Empty;
            MacroDxfPath = string.Empty;
            BusPhasesUsed = new List<string>();
            BusPhasesIgnored = new List<string>();
            PageDxfCoordinateMode = string.Empty;
            BusSource = string.Empty;
            SqlBusDatabaseName = string.Empty;
            SqlBusPageFileIdSource = string.Empty;
            SqlBusPhaseSummary = string.Empty;
            PlacementDeltaYTolerance = 1.5;
            PlacementDeltaYSummary = string.Empty;
            Message = string.Empty;
        }
    }
}
