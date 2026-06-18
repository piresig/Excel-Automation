using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class MotorStarterFeederPatternRequest : BusWireAlignmentRequest
    {
    }

    public class MotorStarterFeederPatternDiagnosticResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string Page { get; set; }
        public int ProjectId { get; set; }
        public int PageFileId { get; set; }
        public string PageFileIdSource { get; set; }
        public string PageDwgPath { get; set; }
        public string PageDwgSource { get; set; }
        public string SqlDatabaseName { get; set; }
        public List<MotorStarterDetectedPhase> DetectedPhases { get; set; }
        public MotorStarterFeederPattern Pattern { get; set; }
        public MotorStarterMacroPattern MacroPattern { get; set; }
        public MotorStarterPlacementRuleSuggestion SuggestedRule { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Logs { get; set; }
        public long ElapsedMs { get; set; }

        public MotorStarterFeederPatternDiagnosticResult()
        {
            Message = string.Empty;
            Page = string.Empty;
            PageFileIdSource = string.Empty;
            PageDwgPath = string.Empty;
            PageDwgSource = string.Empty;
            SqlDatabaseName = string.Empty;
            DetectedPhases = new List<MotorStarterDetectedPhase>();
            Pattern = new MotorStarterFeederPattern();
            MacroPattern = new MotorStarterMacroPattern();
            SuggestedRule = new MotorStarterPlacementRuleSuggestion();
            Warnings = new List<string>();
            Logs = new List<string>();
        }
    }

    public class MotorStarterDetectedPhase
    {
        public string Phase { get; set; }
        public string WireReference { get; set; }
        public string Equipotential { get; set; }
        public int EquipotentialId { get; set; }
        public string Page { get; set; }
        public int PageFileId { get; set; }
        public string Component { get; set; }
        public string Origin { get; set; }
        public string Destination { get; set; }
        public string LineHandle { get; set; }
        public int LineId { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public string Source { get; set; }
        public double Confidence { get; set; }

        public MotorStarterDetectedPhase()
        {
            Phase = string.Empty;
            WireReference = string.Empty;
            Equipotential = string.Empty;
            Page = string.Empty;
            Component = string.Empty;
            Origin = string.Empty;
            Destination = string.Empty;
            LineHandle = string.Empty;
            Source = string.Empty;
        }
    }

    public class MotorStarterFeederPattern
    {
        public bool IsCompleteRst { get; set; }
        public bool OrderedRst { get; set; }
        public double AverageSpacing { get; set; }
        public double SpacingSpread { get; set; }
        public bool SameHorizontalBand { get; set; }
        public bool SameVerticalDirection { get; set; }
        public bool HasMultipleRstSets { get; set; }
        public int RstSetCount { get; set; }
        public string Source { get; set; }
        public double Confidence { get; set; }

        public MotorStarterFeederPattern()
        {
            Source = string.Empty;
        }
    }

    public class MotorStarterMacroPattern
    {
        public bool MacroGeometryAvailable { get; set; }
        public bool HasReliableRstAnchors { get; set; }
        public bool TopEntryAnchors { get; set; }
        public bool OrderedRstLeftToRight { get; set; }
        public double AveragePhaseSpacing { get; set; }
        public string AnchorSource { get; set; }
        public string MacroDxfPath { get; set; }
        public List<MacroConnectionAnchor> Anchors { get; set; }

        public MotorStarterMacroPattern()
        {
            AnchorSource = string.Empty;
            MacroDxfPath = string.Empty;
            Anchors = new List<MacroConnectionAnchor>();
        }
    }

    public class MotorStarterPlacementRuleSuggestion
    {
        public bool CanSuggestPlacement { get; set; }
        public bool CanApplyAutomatically { get; set; }
        public double SuggestedX { get; set; }
        public double SuggestedY { get; set; }
        public double Confidence { get; set; }
        public string Rule { get; set; }
        public string Reason { get; set; }

        public MotorStarterPlacementRuleSuggestion()
        {
            Rule = string.Empty;
            Reason = string.Empty;
        }
    }
}
