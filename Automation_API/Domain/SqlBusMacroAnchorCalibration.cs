using System.Collections.Generic;

namespace Automation_API.Domain
{
    public class SqlBusMacroAnchorCalibrationRequest
    {
        public int ProjectId { get; set; }
        public int PageFileId { get; set; }
        public int PageMark { get; set; }
        public int PageFileType { get; set; }
        public string PageDwgPath { get; set; }
        public string PageName { get; set; }
        public string PageTag { get; set; }
        public string CircuitId { get; set; }
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public double PositionX { get; set; }
        public double PositionY { get; set; }
        public double MacroWidth { get; set; }
        public double MacroHeight { get; set; }
        public double XTolerance { get; set; }
        public double YTolerance { get; set; }
        public double VerticalTolerance { get; set; }
        public double MinVerticalLength { get; set; }

        public SqlBusMacroAnchorCalibrationRequest()
        {
            PageDwgPath = string.Empty;
            PageName = string.Empty;
            PageTag = string.Empty;
            CircuitId = string.Empty;
            MacroName = string.Empty;
        }
    }

    public class SqlBusMacroAnchorCalibrationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public int ProjectId { get; set; }
        public int PageFileId { get; set; }
        public int PageMark { get; set; }
        public string CircuitId { get; set; }
        public int MacroId { get; set; }
        public string MacroName { get; set; }
        public double PositionX { get; set; }
        public double PositionY { get; set; }
        public double WindowMinX { get; set; }
        public double WindowMaxX { get; set; }
        public double WindowMinY { get; set; }
        public double WindowMaxY { get; set; }
        public int RawSegmentCount { get; set; }
        public int VerticalCandidateCount { get; set; }
        public int DiscardedCandidateCount { get; set; }
        public string DetectionSource { get; set; }
        public string FailureReason { get; set; }
        public MacroPlacementAnchor CurrentConfiguredAnchor { get; set; }
        public SqlBusMeasuredMacroAnchors MeasuredAnchors { get; set; }
        public SqlBusAnchorDifferenceSet Differences { get; set; }
        public string Recommendation { get; set; }
        public List<SqlBusMacroAnchorCandidate> Candidates { get; set; }
        public List<string> Warnings { get; set; }
        public List<string> Logs { get; set; }

        public SqlBusMacroAnchorCalibrationResult()
        {
            Message = string.Empty;
            CircuitId = string.Empty;
            MacroName = string.Empty;
            DetectionSource = string.Empty;
            FailureReason = string.Empty;
            CurrentConfiguredAnchor = new MacroPlacementAnchor();
            MeasuredAnchors = new SqlBusMeasuredMacroAnchors();
            Differences = new SqlBusAnchorDifferenceSet();
            Recommendation = string.Empty;
            Candidates = new List<SqlBusMacroAnchorCandidate>();
            Warnings = new List<string>();
            Logs = new List<string>();
        }
    }

    public class SqlBusMeasuredMacroAnchors
    {
        public SqlBusMeasuredMacroAnchor R { get; set; }
        public SqlBusMeasuredMacroAnchor S { get; set; }
        public SqlBusMeasuredMacroAnchor T { get; set; }

        public SqlBusMeasuredMacroAnchors()
        {
            R = new SqlBusMeasuredMacroAnchor { Phase = "R" };
            S = new SqlBusMeasuredMacroAnchor { Phase = "S" };
            T = new SqlBusMeasuredMacroAnchor { Phase = "T" };
        }
    }

    public class SqlBusMeasuredMacroAnchor
    {
        public string Phase { get; set; }
        public bool Found { get; set; }
        public int LineId { get; set; }
        public string Handle { get; set; }
        public double StartX { get; set; }
        public double StartY { get; set; }
        public double EndX { get; set; }
        public double EndY { get; set; }
        public double ChosenEndpointX { get; set; }
        public double ChosenEndpointY { get; set; }
        public string ChosenEndpointReason { get; set; }
        public double RelativeX { get; set; }
        public double RelativeY { get; set; }
        public string Source { get; set; }

        public SqlBusMeasuredMacroAnchor()
        {
            Phase = string.Empty;
            Handle = string.Empty;
            ChosenEndpointReason = string.Empty;
            Source = string.Empty;
        }
    }

    public class SqlBusAnchorDifferenceSet
    {
        public SqlBusAnchorDifference R { get; set; }
        public SqlBusAnchorDifference S { get; set; }
        public SqlBusAnchorDifference T { get; set; }

        public SqlBusAnchorDifferenceSet()
        {
            R = new SqlBusAnchorDifference { Phase = "R" };
            S = new SqlBusAnchorDifference { Phase = "S" };
            T = new SqlBusAnchorDifference { Phase = "T" };
        }
    }

    public class SqlBusAnchorDifference
    {
        public string Phase { get; set; }
        public double CurrentRelativeX { get; set; }
        public double CurrentRelativeY { get; set; }
        public double MeasuredRelativeX { get; set; }
        public double MeasuredRelativeY { get; set; }
        public double DifferenceX { get; set; }
        public double DifferenceY { get; set; }
        public bool Relevant { get; set; }

        public SqlBusAnchorDifference()
        {
            Phase = string.Empty;
        }
    }

    public class SqlBusMacroAnchorCandidate
    {
        public string Phase { get; set; }
        public int LineId { get; set; }
        public string Handle { get; set; }
        public double StartX { get; set; }
        public double StartY { get; set; }
        public double EndX { get; set; }
        public double EndY { get; set; }
        public double ChosenEndpointX { get; set; }
        public double ChosenEndpointY { get; set; }
        public double RelativeX { get; set; }
        public double RelativeY { get; set; }
        public double Score { get; set; }
        public string Reason { get; set; }

        public SqlBusMacroAnchorCandidate()
        {
            Phase = string.Empty;
            Handle = string.Empty;
            Reason = string.Empty;
        }
    }
}
