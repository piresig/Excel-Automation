using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Automation_API.Services
{
    public static class MotorStarterFeederPatternAnalyzer
    {
        public static MotorStarterFeederPatternDiagnosticResult Analyze(MotorStarterFeederPatternRequest request, ProjectRstSqlBusAuditResult sqlAudit, BusWireAlignmentResult alignment)
        {
            request = Normalize(request);
            sqlAudit = sqlAudit ?? new ProjectRstSqlBusAuditResult();
            alignment = alignment ?? new BusWireAlignmentResult();

            MotorStarterFeederPatternDiagnosticResult result = new MotorStarterFeederPatternDiagnosticResult
            {
                ProjectId = request.ProjectId > 0 ? request.ProjectId : sqlAudit.ProjectId,
                PageFileId = sqlAudit.PageFileId > 0 ? sqlAudit.PageFileId : request.PageFileId,
                PageFileIdSource = Safe(sqlAudit.PageFileIdSource),
                Page = FirstNonEmpty(request.PageTag, request.PageMark > 0 ? request.PageMark.ToString(CultureInfo.InvariantCulture) : string.Empty, sqlAudit.PageMark > 0 ? sqlAudit.PageMark.ToString(CultureInfo.InvariantCulture) : string.Empty),
                PageDwgPath = FirstNonEmpty(alignment.PageDwgPath, request.PageDwgPath, sqlAudit.PageDwgPath),
                PageDwgSource = Safe(alignment.PageDrawingPathSource),
                SqlDatabaseName = Safe(sqlAudit.DatabaseName)
            };

            foreach (string warning in sqlAudit.Warnings ?? new List<string>())
            {
                AddUnique(result.Warnings, "SQL R/S/T: " + warning);
            }
            foreach (string warning in alignment.Warnings ?? new List<string>())
            {
                AddUnique(result.Warnings, "Alignment: " + warning);
            }
            foreach (string log in sqlAudit.Logs ?? new List<string>())
            {
                AddUnique(result.Logs, log);
            }

            result.DetectedPhases = BuildDetectedPhases(result.Page, sqlAudit, alignment);
            result.Pattern = BuildPattern(result.DetectedPhases, alignment);
            result.MacroPattern = BuildMacroPattern(alignment);
            result.SuggestedRule = BuildRuleSuggestion(result.Pattern, result.MacroPattern, alignment);

            if (!result.Pattern.IsCompleteRst)
            {
                AddUnique(result.Warnings, "R/S/T set is incomplete; automatic motor starter placement should not be applied.");
            }
            if (result.Pattern.HasMultipleRstSets)
            {
                AddUnique(result.Warnings, "Multiple candidate R/S/T sets were found on the page; require user confirmation before applying placement.");
            }
            if (!result.MacroPattern.HasReliableRstAnchors)
            {
                AddUnique(result.Warnings, "Macro R/S/T anchors are not proven reliable; keep this as diagnostic/suggestion only.");
            }

            return result;
        }

        private static List<MotorStarterDetectedPhase> BuildDetectedPhases(string page, ProjectRstSqlBusAuditResult sqlAudit, BusWireAlignmentResult alignment)
        {
            List<MotorStarterDetectedPhase> detected = new List<MotorStarterDetectedPhase>();
            foreach (string phase in new List<string> { "R", "S", "T" })
            {
                ProjectRstSqlPhaseSummary summary = (sqlAudit.Phases ?? new List<ProjectRstSqlPhaseSummary>())
                    .FirstOrDefault(p => string.Equals(p.Phase, phase, StringComparison.OrdinalIgnoreCase));
                ProjectRstSqlLineSegment segment = (sqlAudit.Segments ?? new List<ProjectRstSqlLineSegment>())
                    .Where(s => string.Equals(s.Phase, phase, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(s => s.IsHorizontal)
                    .ThenByDescending(s => s.Length)
                    .FirstOrDefault();
                BusWireCandidate wire = alignment.SelectedBusGroup == null || alignment.SelectedBusGroup.Wires == null
                    ? null
                    : alignment.SelectedBusGroup.Wires.FirstOrDefault(w => string.Equals(w.GuessedPhase, phase, StringComparison.OrdinalIgnoreCase));

                if (summary == null && segment == null && wire == null)
                {
                    continue;
                }

                double x1 = segment == null ? (wire == null ? 0 : wire.X1) : segment.StartX;
                double y1 = segment == null ? (wire == null ? 0 : wire.Y1) : segment.StartY;
                double x2 = segment == null ? (wire == null ? 0 : wire.X2) : segment.EndX;
                double y2 = segment == null ? (wire == null ? 0 : wire.Y2) : segment.EndY;
                double x = summary != null && summary.HasMainHorizontal ? (summary.MainHorizontalXMin + summary.MainHorizontalXMax) / 2.0 : (x1 + x2) / 2.0;
                double y = summary != null && summary.HasMainHorizontal ? summary.MainHorizontalY : (y1 + y2) / 2.0;

                detected.Add(new MotorStarterDetectedPhase
                {
                    Phase = phase,
                    WireReference = FirstNonEmpty(segment == null ? string.Empty : segment.WireText, segment == null ? string.Empty : segment.Handle, segment == null ? string.Empty : segment.LineId.ToString(CultureInfo.InvariantCulture)),
                    Equipotential = phase,
                    EquipotentialId = summary == null ? (segment == null ? 0 : segment.EquipotentialId) : summary.EquipotentialId,
                    Page = page,
                    PageFileId = segment == null ? sqlAudit.PageFileId : segment.PageFileId,
                    LineHandle = segment == null ? string.Empty : segment.Handle,
                    LineId = segment == null ? 0 : segment.LineId,
                    X = x,
                    Y = y,
                    X1 = x1,
                    Y1 = y1,
                    X2 = x2,
                    Y2 = y2,
                    Source = wire != null && !string.IsNullOrWhiteSpace(wire.Source) ? wire.Source : "SQL tew_line + tew_equipotential",
                    Confidence = wire == null ? (summary != null && summary.HasMainHorizontal ? 0.90 : 0.70) : wire.Confidence
                });
            }
            return detected.OrderBy(d => PhaseOrder(d.Phase)).ToList();
        }

        private static MotorStarterFeederPattern BuildPattern(List<MotorStarterDetectedPhase> detected, BusWireAlignmentResult alignment)
        {
            List<MotorStarterDetectedPhase> rst = (detected ?? new List<MotorStarterDetectedPhase>()).Where(d => PhaseOrder(d.Phase) <= 3).OrderBy(d => PhaseOrder(d.Phase)).ToList();
            MotorStarterFeederPattern pattern = new MotorStarterFeederPattern();
            pattern.IsCompleteRst = rst.Select(d => Safe(d.Phase).ToUpperInvariant()).Distinct().Count() == 3;
            if (rst.Count >= 2)
            {
                List<double> sortedY = rst.OrderByDescending(d => d.Y).Select(d => d.Y).ToList();
                List<double> spacings = sortedY.Zip(sortedY.Skip(1), (a, b) => Math.Abs(a - b)).ToList();
                pattern.AverageSpacing = spacings.Count == 0 ? 0 : spacings.Average();
                pattern.SpacingSpread = spacings.Count <= 1 ? 0 : spacings.Max() - spacings.Min();
                pattern.SameHorizontalBand = pattern.AverageSpacing > 0 && pattern.SpacingSpread <= Math.Max(1.5, pattern.AverageSpacing * 0.30);
            }
            List<string> topDown = rst.OrderByDescending(d => d.Y).Select(d => Safe(d.Phase).ToUpperInvariant()).ToList();
            pattern.OrderedRst = topDown.Count >= 3 && topDown[0] == "R" && topDown[1] == "S" && topDown[2] == "T";
            pattern.SameVerticalDirection = pattern.OrderedRst;
            pattern.Source = Safe(alignment.BusSource);
            pattern.Confidence = alignment.SelectedBusGroup == null ? 0 : alignment.SelectedBusGroup.Confidence;
            pattern.RstSetCount = alignment.BusGroups == null ? 0 : alignment.BusGroups.Count(g => g != null && g.Wires != null && g.Wires.Count >= 3);
            pattern.HasMultipleRstSets = pattern.RstSetCount > 1;
            return pattern;
        }

        private static MotorStarterMacroPattern BuildMacroPattern(BusWireAlignmentResult alignment)
        {
            List<MacroConnectionAnchor> rstAnchors = (alignment.MacroAnchors ?? new List<MacroConnectionAnchor>())
                .Where(a => a != null && PhaseOrder(a.Phase) <= 3)
                .GroupBy(a => Safe(a.Phase).ToUpperInvariant())
                .Select(g => g.OrderByDescending(a => a.Confidence).First())
                .OrderBy(a => PhaseOrder(a.Phase))
                .ToList();

            MotorStarterMacroPattern pattern = new MotorStarterMacroPattern
            {
                MacroGeometryAvailable = !string.IsNullOrWhiteSpace(alignment.MacroDxfPath) || rstAnchors.Count > 0,
                HasReliableRstAnchors = alignment.HasReliableMacroAnchors,
                AnchorSource = Safe(alignment.MacroAnchorSource),
                MacroDxfPath = Safe(alignment.MacroDxfPath),
                Anchors = rstAnchors
            };

            if (rstAnchors.Count >= 3)
            {
                double topY = rstAnchors.Max(a => a.Y);
                pattern.TopEntryAnchors = rstAnchors.Count(a => Math.Abs(a.Y - topY) <= 2.5) >= 2 || Safe(pattern.AnchorSource).IndexOf("top", StringComparison.OrdinalIgnoreCase) >= 0;
                List<MacroConnectionAnchor> leftRight = rstAnchors.OrderBy(a => a.X).ToList();
                pattern.OrderedRstLeftToRight = leftRight[0].Phase == "R" && leftRight[1].Phase == "S" && leftRight[2].Phase == "T";
                List<double> spacings = leftRight.Zip(leftRight.Skip(1), (a, b) => Math.Abs(b.X - a.X)).ToList();
                pattern.AveragePhaseSpacing = spacings.Count == 0 ? 0 : spacings.Average();
            }
            return pattern;
        }

        private static MotorStarterPlacementRuleSuggestion BuildRuleSuggestion(MotorStarterFeederPattern feeder, MotorStarterMacroPattern macro, BusWireAlignmentResult alignment)
        {
            MotorStarterPlacementRuleSuggestion suggestion = new MotorStarterPlacementRuleSuggestion
            {
                SuggestedX = alignment.SuggestedX,
                SuggestedY = alignment.SuggestedY,
                Confidence = alignment.Confidence,
                Rule = "Use SQL R/S/T page conductors as the feeder reference and real macro top R/S/T DXF endpoints as internal anchors. Align matching phase anchors only when all three phases are complete, ordered, similarly spaced, and the calculated insertion stays inside the usable area."
            };
            suggestion.CanSuggestPlacement = feeder.IsCompleteRst && feeder.OrderedRst && feeder.SameHorizontalBand && macro.HasReliableRstAnchors && alignment.PlacementSuggestionReliable;
            suggestion.CanApplyAutomatically = suggestion.CanSuggestPlacement && !feeder.HasMultipleRstSets && suggestion.Confidence >= 0.85;
            suggestion.Reason = suggestion.CanSuggestPlacement
                ? (suggestion.CanApplyAutomatically ? "High-confidence deterministic placement candidate." : "Placement can be suggested, but should require confirmation.")
                : "Insufficient confidence for automatic placement; keep diagnostic only.";
            return suggestion;
        }

        private static MotorStarterFeederPatternRequest Normalize(MotorStarterFeederPatternRequest request)
        {
            request = request ?? new MotorStarterFeederPatternRequest();
            if (request.TargetPhases == null || request.TargetPhases.Count == 0) request.TargetPhases = new List<string> { "R", "S", "T" };
            return request;
        }

        private static int PhaseOrder(string phase)
        {
            phase = Safe(phase).ToUpperInvariant();
            if (phase == "R") return 1;
            if (phase == "S") return 2;
            if (phase == "T") return 3;
            return 9;
        }

        private static void AddUnique(List<string> values, string value)
        {
            if (values != null && !string.IsNullOrWhiteSpace(value) && !values.Contains(value)) values.Add(value);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values ?? new string[0])
            {
                if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            }
            return string.Empty;
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }
    }
}
