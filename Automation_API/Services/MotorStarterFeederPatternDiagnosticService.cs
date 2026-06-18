using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Automation_API.Services
{
    public class MotorStarterFeederPatternDiagnosticService
    {
        private const string LogFileName = "motor-starter-pattern-diagnostic.log";
        private readonly object application;

        public MotorStarterFeederPatternDiagnosticService()
            : this(null)
        {
        }

        public MotorStarterFeederPatternDiagnosticService(object application)
        {
            this.application = application;
        }

        public MotorStarterFeederPatternDiagnosticResult Diagnose(MotorStarterFeederPatternRequest request)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            request = Normalize(request);
            ProjectRstSqlBusAuditResult sqlAudit = null;
            BusWireAlignmentResult alignment = null;
            MotorStarterFeederPatternDiagnosticResult result;

            try
            {
                ProjectRstSqlBusAuditRequest auditRequest = new ProjectRstSqlBusAuditRequest
                {
                    ProjectId = request.ProjectId,
                    PageFileId = request.PageFileId,
                    PageMark = request.PageMark > 0 ? request.PageMark : request.PageId,
                    PageFileType = request.PageFileType,
                    PageDwgPath = request.PageDwgPath,
                    PageName = request.PageName,
                    PageTag = request.PageTag,
                    TargetPhases = request.TargetPhases == null ? new List<string> { "R", "S", "T" } : new List<string>(request.TargetPhases)
                };

                sqlAudit = CreateSqlReader().Audit(auditRequest);
                alignment = CreateAlignmentService().Diagnose(request);
                result = MotorStarterFeederPatternAnalyzer.Analyze(request, sqlAudit, alignment);
                result.Success = sqlAudit != null && sqlAudit.Success;
                result.Message = result.Success
                    ? "Motor starter feeder pattern diagnostic completed. No automatic placement was applied."
                    : "Motor starter feeder pattern diagnostic completed with missing SQL data. No automatic placement was applied.";
            }
            catch (Exception ex)
            {
                result = new MotorStarterFeederPatternDiagnosticResult
                {
                    Success = false,
                    Message = "Motor starter feeder pattern diagnostic failed."
                };
                result.Warnings.Add(ShortError(ex));
            }
            finally
            {
                stopwatch.Stop();
            }

            result.ElapsedMs = stopwatch.ElapsedMilliseconds;
            WriteLog(request, sqlAudit, alignment, result);
            return result;
        }

        private ProjectRstSqlBusReader CreateSqlReader()
        {
            return new ProjectRstSqlBusReader((EwAPI.IEwApplicationX)application);
        }

        private BusWireAlignmentDiagnosticService CreateAlignmentService()
        {
            return new BusWireAlignmentDiagnosticService((EwAPI.IEwApplicationX)application);
        }

        public static MotorStarterFeederPatternDiagnosticResult Analyze(MotorStarterFeederPatternRequest request, ProjectRstSqlBusAuditResult sqlAudit, BusWireAlignmentResult alignment)
        {
            return MotorStarterFeederPatternAnalyzer.Analyze(request, sqlAudit, alignment);
        }

        private static List<MotorStarterDetectedPhase> BuildDetectedPhases(string page, ProjectRstSqlBusAuditResult sqlAudit, BusWireAlignmentResult alignment)
        {
            List<MotorStarterDetectedPhase> detected = new List<MotorStarterDetectedPhase>();
            List<string> phases = new List<string> { "R", "S", "T" };

            foreach (string phase in phases)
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
                double x = summary != null && summary.HasMainHorizontal
                    ? (summary.MainHorizontalXMin + summary.MainHorizontalXMax) / 2.0
                    : (x1 + x2) / 2.0;
                double y = summary != null && summary.HasMainHorizontal
                    ? summary.MainHorizontalY
                    : (y1 + y2) / 2.0;

                detected.Add(new MotorStarterDetectedPhase
                {
                    Phase = phase,
                    WireReference = FirstNonEmpty(segment == null ? string.Empty : segment.WireText, segment == null ? string.Empty : segment.Handle, segment == null ? string.Empty : segment.LineId.ToString(CultureInfo.InvariantCulture)),
                    Equipotential = phase,
                    EquipotentialId = summary == null ? (segment == null ? 0 : segment.EquipotentialId) : summary.EquipotentialId,
                    Page = page,
                    PageFileId = segment == null ? sqlAudit.PageFileId : segment.PageFileId,
                    Component = string.Empty,
                    Origin = string.Empty,
                    Destination = string.Empty,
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
            MotorStarterFeederPattern pattern = new MotorStarterFeederPattern();
            List<MotorStarterDetectedPhase> rst = (detected ?? new List<MotorStarterDetectedPhase>())
                .Where(d => PhaseOrder(d.Phase) <= 3)
                .OrderBy(d => PhaseOrder(d.Phase))
                .ToList();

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
            List<MacroConnectionAnchor> anchors = alignment.MacroAnchors ?? new List<MacroConnectionAnchor>();
            List<MacroConnectionAnchor> rstAnchors = anchors
                .Where(a => a != null && PhaseOrder(a.Phase) <= 3)
                .GroupBy(a => Safe(a.Phase).ToUpperInvariant())
                .Select(g => g.OrderByDescending(a => a.Confidence).First())
                .OrderBy(a => PhaseOrder(a.Phase))
                .ToList();

            MotorStarterMacroPattern pattern = new MotorStarterMacroPattern
            {
                MacroGeometryAvailable = !string.IsNullOrWhiteSpace(alignment.MacroDxfPath) || anchors.Count > 0,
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

            suggestion.CanSuggestPlacement = feeder.IsCompleteRst
                && feeder.OrderedRst
                && feeder.SameHorizontalBand
                && macro.HasReliableRstAnchors
                && alignment.PlacementSuggestionReliable;
            suggestion.CanApplyAutomatically = suggestion.CanSuggestPlacement
                && !feeder.HasMultipleRstSets
                && suggestion.Confidence >= 0.85;
            suggestion.Reason = suggestion.CanSuggestPlacement
                ? (suggestion.CanApplyAutomatically ? "High-confidence deterministic placement candidate." : "Placement can be suggested, but should require confirmation.")
                : "Insufficient confidence for automatic placement; keep diagnostic only.";
            return suggestion;
        }

        private static MotorStarterFeederPatternRequest Normalize(MotorStarterFeederPatternRequest request)
        {
            request = request ?? new MotorStarterFeederPatternRequest();
            if (request.TargetPhases == null || request.TargetPhases.Count == 0)
            {
                request.TargetPhases = new List<string> { "R", "S", "T" };
            }
            request.PageTag = Safe(request.PageTag);
            request.PageName = Safe(request.PageName);
            request.PageDwgPath = Safe(request.PageDwgPath);
            request.ApplicationDataFolder = Safe(request.ApplicationDataFolder);
            request.MacroName = Safe(request.MacroName);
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
            if (values == null || string.IsNullOrWhiteSpace(value) || values.Contains(value))
            {
                return;
            }
            values.Add(value);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values ?? new string[0])
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }
            return string.Empty;
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string ShortError(Exception ex)
        {
            return ex == null ? string.Empty : Safe(ex.Message);
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static void WriteLog(MotorStarterFeederPatternRequest request, ProjectRstSqlBusAuditResult sqlAudit, BusWireAlignmentResult alignment, MotorStarterFeederPatternDiagnosticResult result)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, LogFileName);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("--- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ---");
                sb.AppendLine("projectId=" + (request == null ? 0 : request.ProjectId).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("page=" + Safe(result == null ? string.Empty : result.Page));
                sb.AppendLine("pageFileId=" + (result == null ? 0 : result.PageFileId).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("pageFileIdSource=" + Safe(result == null ? string.Empty : result.PageFileIdSource));
                sb.AppendLine("pageDwgPath=" + Safe(result == null ? string.Empty : result.PageDwgPath));
                sb.AppendLine("sqlRows=" + (sqlAudit == null ? 0 : sqlAudit.TotalRows).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sqlDatabase=" + Safe(sqlAudit == null ? string.Empty : sqlAudit.DatabaseName));
                sb.AppendLine("busSource=" + Safe(alignment == null ? string.Empty : alignment.BusSource));
                sb.AppendLine("macroDxfPath=" + Safe(alignment == null ? string.Empty : alignment.MacroDxfPath));
                if (result != null)
                {
                    sb.AppendLine("detectedPhases=" + string.Join(" | ", result.DetectedPhases.Select(p => p.Phase + " equ=" + p.EquipotentialId.ToString(CultureInfo.InvariantCulture) + " xy=" + F(p.X) + "," + F(p.Y) + " source=" + p.Source).ToArray()));
                    sb.AppendLine("pattern=completeRst:" + result.Pattern.IsCompleteRst.ToString(CultureInfo.InvariantCulture)
                        + " orderedRst:" + result.Pattern.OrderedRst.ToString(CultureInfo.InvariantCulture)
                        + " avgSpacing:" + F(result.Pattern.AverageSpacing)
                        + " multipleSets:" + result.Pattern.HasMultipleRstSets.ToString(CultureInfo.InvariantCulture)
                        + " confidence:" + F(result.Pattern.Confidence));
                    sb.AppendLine("macroPattern=reliableAnchors:" + result.MacroPattern.HasReliableRstAnchors.ToString(CultureInfo.InvariantCulture)
                        + " topEntry:" + result.MacroPattern.TopEntryAnchors.ToString(CultureInfo.InvariantCulture)
                        + " orderedLeftRight:" + result.MacroPattern.OrderedRstLeftToRight.ToString(CultureInfo.InvariantCulture)
                        + " anchorSource:" + result.MacroPattern.AnchorSource);
                    sb.AppendLine("suggestion=canSuggest:" + result.SuggestedRule.CanSuggestPlacement.ToString(CultureInfo.InvariantCulture)
                        + " canAuto:" + result.SuggestedRule.CanApplyAutomatically.ToString(CultureInfo.InvariantCulture)
                        + " xy=" + F(result.SuggestedRule.SuggestedX) + "," + F(result.SuggestedRule.SuggestedY)
                        + " confidence=" + F(result.SuggestedRule.Confidence)
                        + " reason=" + Safe(result.SuggestedRule.Reason));
                    sb.AppendLine("warnings=" + string.Join(" | ", result.Warnings.ToArray()));
                }
                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
