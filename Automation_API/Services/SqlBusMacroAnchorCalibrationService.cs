using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Automation_API.Services
{
    public class SqlBusMacroAnchorCalibrationService
    {
        private const double DifferenceTolerance = 0.75;

        public SqlBusMacroAnchorCalibrationResult Calibrate(SqlBusMacroAnchorCalibrationRequest request, ProjectRstSqlBusAuditResult audit)
        {
            request = Normalize(request);
            SqlBusMacroAnchorCalibrationResult result = new SqlBusMacroAnchorCalibrationResult
            {
                ProjectId = request.ProjectId,
                PageFileId = audit == null ? request.PageFileId : audit.PageFileId,
                PageMark = request.PageMark,
                CircuitId = Safe(request.CircuitId),
                MacroId = request.MacroId,
                MacroName = Safe(request.MacroName),
                PositionX = request.PositionX,
                PositionY = request.PositionY
            };

            MacroGeometryResult geometry = BuildGeometry(request);
            MacroPlacementAnchor configured = MacroPlacementAnchorResolver.Resolve(geometry, request.MacroId, request.MacroName);
            result.CurrentConfiguredAnchor = configured;

            if (audit == null || !audit.Success)
            {
                result.Message = "SQL bus macro anchor calibration could not run because SQL audit failed.";
                result.Warnings.Add(result.Message);
                return result;
            }

            List<ProjectRstSqlLineSegment> segments = audit.Segments ?? new List<ProjectRstSqlLineSegment>();
            Dictionary<string, double> phaseY = BuildPhaseY(audit);
            SetWindowDiagnostics(result, request, segments);
            foreach (string phase in new[] { "R", "S", "T" })
            {
                List<SqlBusMacroAnchorCandidate> phaseCandidates = BuildCandidates(request, segments, phase, configured, phaseY);
                result.Candidates.AddRange(phaseCandidates);
                SqlBusMacroAnchorCandidate selected = phaseCandidates.OrderBy(c => c.Score).FirstOrDefault();
                SetMeasured(result.MeasuredAnchors, phase, selected);
                if (selected == null)
                {
                    result.Warnings.Add("No imported vertical macro segment candidate was found for phase " + phase + ".");
                }
            }

            if (!HasCompleteMeasuredAnchors(result.MeasuredAnchors))
            {
                ApplyXOrderFallback(request, segments, configured, result);
            }

            result.Differences = Compare(configured, result.MeasuredAnchors);
            if (HasRelevantDifference(result.Differences))
            {
                result.Warnings.Add("Hardcoded macro anchors do not match imported SQL geometry.");
            }

            result.Success = result.MeasuredAnchors.R.Found && result.MeasuredAnchors.S.Found && result.MeasuredAnchors.T.Found;
            result.Recommendation = BuildRecommendation(request, result.MeasuredAnchors);
            result.Message = result.Success
                ? "SQL bus macro anchor calibration measured imported R/S/T macro endpoints from SQL geometry."
                : "No imported macro vertical segments found near exported position.";
            if (!result.Success && string.IsNullOrWhiteSpace(result.FailureReason))
            {
                result.FailureReason = "No complete set of three vertical macro segments was found inside the exported macro search window.";
            }
            result.Logs.Add("Calibration is diagnostic only; MacroPlacementAnchorResolver was not updated automatically.");
            return result;
        }

        public void WriteLog(SqlBusMacroAnchorCalibrationRequest request, SqlBusMacroAnchorCalibrationResult result)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "sql-bus-anchor-calibration.log");
                List<string> lines = new List<string>
                {
                    "[SQL BUS ANCHOR CALIBRATION]",
                    "timestamp=" + DateTime.Now.ToString("s", CultureInfo.InvariantCulture),
                    "projectId=" + (result == null ? 0 : result.ProjectId).ToString(CultureInfo.InvariantCulture),
                    "pageFileId=" + (result == null ? 0 : result.PageFileId).ToString(CultureInfo.InvariantCulture),
                    "pageMark=" + (result == null ? 0 : result.PageMark).ToString(CultureInfo.InvariantCulture),
                    "circuitId=" + Safe(result == null ? string.Empty : result.CircuitId),
                    "macroId=" + (result == null ? 0 : result.MacroId).ToString(CultureInfo.InvariantCulture),
                    "macroName=" + Safe(result == null ? string.Empty : result.MacroName),
                    "position=" + F(result == null ? 0 : result.PositionX) + "," + F(result == null ? 0 : result.PositionY),
                    "window=" + F(result == null ? 0 : result.WindowMinX) + "," + F(result == null ? 0 : result.WindowMinY) + " - " + F(result == null ? 0 : result.WindowMaxX) + "," + F(result == null ? 0 : result.WindowMaxY),
                    "detectionSource=" + Safe(result == null ? string.Empty : result.DetectionSource),
                    "candidateCount=" + (result == null || result.Candidates == null ? 0 : result.Candidates.Count).ToString(CultureInfo.InvariantCulture),
                    "rawSegmentCount=" + (result == null ? 0 : result.RawSegmentCount).ToString(CultureInfo.InvariantCulture),
                    "verticalCandidateCount=" + (result == null ? 0 : result.VerticalCandidateCount).ToString(CultureInfo.InvariantCulture),
                    "discardedCandidateCount=" + (result == null ? 0 : result.DiscardedCandidateCount).ToString(CultureInfo.InvariantCulture),
                    "failureReason=" + Safe(result == null ? string.Empty : result.FailureReason),
                    "measured=" + FormatMeasured(result == null ? null : result.MeasuredAnchors),
                    "differences=" + FormatDifferences(result == null ? null : result.Differences),
                    "recommendation=" + Safe(result == null ? string.Empty : result.Recommendation),
                    "warnings=" + (result == null || result.Warnings == null ? string.Empty : string.Join(" | ", result.Warnings.ToArray()))
                };

                if (result != null && result.Candidates != null)
                {
                    foreach (SqlBusMacroAnchorCandidate candidate in result.Candidates)
                    {
                        lines.Add("candidate phase=" + Safe(candidate.Phase)
                            + " lineId=" + candidate.LineId.ToString(CultureInfo.InvariantCulture)
                            + " start=" + F(candidate.StartX) + "," + F(candidate.StartY)
                            + " end=" + F(candidate.EndX) + "," + F(candidate.EndY)
                            + " endpoint=" + F(candidate.ChosenEndpointX) + "," + F(candidate.ChosenEndpointY)
                            + " relative=" + F(candidate.RelativeX) + "," + F(candidate.RelativeY)
                            + " score=" + F(candidate.Score));
                    }
                }

                File.AppendAllText(path, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine);
            }
            catch
            {
            }
        }

        private static List<SqlBusMacroAnchorCandidate> BuildCandidates(
            SqlBusMacroAnchorCalibrationRequest request,
            List<ProjectRstSqlLineSegment> segments,
            string phase,
            MacroPlacementAnchor configured,
            Dictionary<string, double> phaseY)
        {
            List<SqlBusMacroAnchorCandidate> candidates = new List<SqlBusMacroAnchorCandidate>();
            double width = request.MacroWidth > 0 ? request.MacroWidth : 20;
            double height = request.MacroHeight > 0 ? request.MacroHeight : 220;
            double minX = request.PositionX - request.XTolerance;
            double maxX = request.PositionX + width + request.XTolerance;
            double minY = request.PositionY - height - request.YTolerance;
            double maxY = request.PositionY + request.YTolerance;
            double targetPhaseY = phaseY.ContainsKey(phase) ? phaseY[phase] : request.PositionY;

            foreach (ProjectRstSqlLineSegment segment in (segments ?? new List<ProjectRstSqlLineSegment>())
                .Where(s => string.Equals(Safe(s.Phase), phase, StringComparison.OrdinalIgnoreCase)))
            {
                double dx = Math.Abs(segment.EndX - segment.StartX);
                double dy = Math.Abs(segment.EndY - segment.StartY);
                if (dy < request.MinVerticalLength || dx > request.VerticalTolerance)
                {
                    continue;
                }

                double x = (segment.StartX + segment.EndX) / 2.0;
                double yMin = Math.Min(segment.StartY, segment.EndY);
                double yMax = Math.Max(segment.StartY, segment.EndY);
                if (x < minX || x > maxX || yMax < minY || yMin > maxY)
                {
                    continue;
                }

                double endpointX = segment.StartY >= segment.EndY ? segment.StartX : segment.EndX;
                double endpointY = Math.Max(segment.StartY, segment.EndY);
                double relativeX = endpointX - request.PositionX;
                double relativeY = endpointY - request.PositionY;
                double configuredX = ConfiguredX(configured, phase);
                double score = Math.Abs(endpointY - targetPhaseY)
                    + Math.Abs(relativeX - configuredX) * 0.25
                    - Math.Min(dy, 200) * 0.01;

                candidates.Add(new SqlBusMacroAnchorCandidate
                {
                    Phase = phase,
                    LineId = segment.LineId,
                    Handle = Safe(segment.Handle),
                    StartX = segment.StartX,
                    StartY = segment.StartY,
                    EndX = segment.EndX,
                    EndY = segment.EndY,
                    ChosenEndpointX = endpointX,
                    ChosenEndpointY = endpointY,
                    RelativeX = relativeX,
                    RelativeY = relativeY,
                    Score = score,
                    Reason = "vertical segment near exported macro box; upper endpoint selected for top bus connection"
                });
            }

            return candidates;
        }

        private static void ApplyXOrderFallback(
            SqlBusMacroAnchorCalibrationRequest request,
            List<ProjectRstSqlLineSegment> segments,
            MacroPlacementAnchor configured,
            SqlBusMacroAnchorCalibrationResult result)
        {
            List<SqlBusMacroAnchorCandidate> candidates = BuildNearMacroVerticalCandidates(request, segments, configured);
            List<SqlBusMacroAnchorCandidate> selected = candidates
                .OrderBy(c => c.ChosenEndpointX)
                .ThenBy(c => c.Score)
                .Take(3)
                .ToList();

            foreach (SqlBusMacroAnchorCandidate candidate in candidates)
            {
                if (!result.Candidates.Any(c => c.LineId == candidate.LineId && Math.Abs(c.ChosenEndpointX - candidate.ChosenEndpointX) < 0.001))
                {
                    result.Candidates.Add(candidate);
                }
            }

            if (selected.Count < 3)
            {
                result.FailureReason = "Fallback by X order found " + selected.Count.ToString(CultureInfo.InvariantCulture) + " compatible vertical segment(s); 3 are required.";
                return;
            }

            selected[0].Phase = "R";
            selected[1].Phase = "S";
            selected[2].Phase = "T";
            SetMeasured(result.MeasuredAnchors, "R", selected[0]);
            SetMeasured(result.MeasuredAnchors, "S", selected[1]);
            SetMeasured(result.MeasuredAnchors, "T", selected[2]);
            result.DetectionSource = "sql:near-macro-vertical-segments-x-order";
            result.Warnings.RemoveAll(w => w.StartsWith("No imported vertical macro segment candidate was found", StringComparison.OrdinalIgnoreCase));
            result.Warnings.Add("Macro segments were classified by X order because equipotential R/S/T was not available.");
        }

        private static List<SqlBusMacroAnchorCandidate> BuildNearMacroVerticalCandidates(
            SqlBusMacroAnchorCalibrationRequest request,
            List<ProjectRstSqlLineSegment> segments,
            MacroPlacementAnchor configured)
        {
            List<SqlBusMacroAnchorCandidate> candidates = new List<SqlBusMacroAnchorCandidate>();
            double width = request.MacroWidth > 0 ? request.MacroWidth : 20;
            double height = request.MacroHeight > 0 ? request.MacroHeight : 220;
            double minX = request.PositionX - request.XTolerance;
            double maxX = request.PositionX + width + request.XTolerance;
            double minY = request.PositionY - height - request.YTolerance;
            double maxY = request.PositionY + request.YTolerance;

            foreach (ProjectRstSqlLineSegment segment in segments ?? new List<ProjectRstSqlLineSegment>())
            {
                double dx = Math.Abs(segment.EndX - segment.StartX);
                double dy = Math.Abs(segment.EndY - segment.StartY);
                if (dy < request.MinVerticalLength || dx > request.VerticalTolerance)
                {
                    continue;
                }

                double x = (segment.StartX + segment.EndX) / 2.0;
                double yMin = Math.Min(segment.StartY, segment.EndY);
                double yMax = Math.Max(segment.StartY, segment.EndY);
                if (x < minX || x > maxX || yMax < minY || yMin > maxY)
                {
                    continue;
                }

                double endpointX = segment.StartY >= segment.EndY ? segment.StartX : segment.EndX;
                double endpointY = Math.Max(segment.StartY, segment.EndY);
                candidates.Add(new SqlBusMacroAnchorCandidate
                {
                    Phase = Safe(segment.Phase),
                    LineId = segment.LineId,
                    Handle = Safe(segment.Handle),
                    StartX = segment.StartX,
                    StartY = segment.StartY,
                    EndX = segment.EndX,
                    EndY = segment.EndY,
                    ChosenEndpointX = endpointX,
                    ChosenEndpointY = endpointY,
                    RelativeX = endpointX - request.PositionX,
                    RelativeY = endpointY - request.PositionY,
                    Score = Math.Abs(endpointX - request.PositionX) - Math.Min(dy, 200) * 0.01,
                    Reason = "fallback vertical segment near exported macro box; phase assigned by X order"
                });
            }

            return candidates;
        }

        private static void SetWindowDiagnostics(SqlBusMacroAnchorCalibrationResult result, SqlBusMacroAnchorCalibrationRequest request, List<ProjectRstSqlLineSegment> segments)
        {
            double width = request.MacroWidth > 0 ? request.MacroWidth : 20;
            double height = request.MacroHeight > 0 ? request.MacroHeight : 220;
            result.WindowMinX = request.PositionX - request.XTolerance;
            result.WindowMaxX = request.PositionX + width + request.XTolerance;
            result.WindowMinY = request.PositionY - height - request.YTolerance;
            result.WindowMaxY = request.PositionY + request.YTolerance;
            result.RawSegmentCount = segments == null ? 0 : segments.Count;
            result.VerticalCandidateCount = (segments ?? new List<ProjectRstSqlLineSegment>())
                .Count(s => Math.Abs(s.EndX - s.StartX) <= request.VerticalTolerance && Math.Abs(s.EndY - s.StartY) >= request.MinVerticalLength);
            result.DiscardedCandidateCount = Math.Max(0, result.RawSegmentCount - result.VerticalCandidateCount);
            result.DetectionSource = "sql:rst-equipotential-filter";
        }

        private static bool HasCompleteMeasuredAnchors(SqlBusMeasuredMacroAnchors anchors)
        {
            return anchors != null && anchors.R.Found && anchors.S.Found && anchors.T.Found;
        }

        private static Dictionary<string, double> BuildPhaseY(ProjectRstSqlBusAuditResult audit)
        {
            Dictionary<string, double> values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (ProjectRstSqlPhaseSummary phase in audit.Phases ?? new List<ProjectRstSqlPhaseSummary>())
            {
                if (phase.HasMainHorizontal)
                {
                    values[Safe(phase.Phase)] = phase.MainHorizontalY;
                }
            }
            return values;
        }

        private static void SetMeasured(SqlBusMeasuredMacroAnchors anchors, string phase, SqlBusMacroAnchorCandidate candidate)
        {
            SqlBusMeasuredMacroAnchor value = ToMeasured(phase, candidate);
            if (phase == "R") anchors.R = value;
            else if (phase == "S") anchors.S = value;
            else if (phase == "T") anchors.T = value;
        }

        private static SqlBusMeasuredMacroAnchor ToMeasured(string phase, SqlBusMacroAnchorCandidate candidate)
        {
            if (candidate == null)
            {
                return new SqlBusMeasuredMacroAnchor { Phase = phase, Found = false };
            }

            return new SqlBusMeasuredMacroAnchor
            {
                Phase = phase,
                Found = true,
                LineId = candidate.LineId,
                Handle = candidate.Handle,
                StartX = candidate.StartX,
                StartY = candidate.StartY,
                EndX = candidate.EndX,
                EndY = candidate.EndY,
                ChosenEndpointX = candidate.ChosenEndpointX,
                ChosenEndpointY = candidate.ChosenEndpointY,
                ChosenEndpointReason = candidate.Reason,
                RelativeX = candidate.RelativeX,
                RelativeY = candidate.RelativeY,
                Source = "sql:tew_line imported vertical segment"
            };
        }

        private static SqlBusAnchorDifferenceSet Compare(MacroPlacementAnchor configured, SqlBusMeasuredMacroAnchors measured)
        {
            return new SqlBusAnchorDifferenceSet
            {
                R = Compare("R", configured.MacroRRelativeX, configured.MacroRRelativeY, measured.R),
                S = Compare("S", configured.MacroSRelativeX, configured.MacroSRelativeY, measured.S),
                T = Compare("T", configured.MacroTRelativeX, configured.MacroTRelativeY, measured.T)
            };
        }

        private static SqlBusAnchorDifference Compare(string phase, double currentX, double currentY, SqlBusMeasuredMacroAnchor measured)
        {
            SqlBusAnchorDifference difference = new SqlBusAnchorDifference
            {
                Phase = phase,
                CurrentRelativeX = currentX,
                CurrentRelativeY = currentY
            };
            if (measured == null || !measured.Found)
            {
                return difference;
            }

            difference.MeasuredRelativeX = measured.RelativeX;
            difference.MeasuredRelativeY = measured.RelativeY;
            difference.DifferenceX = measured.RelativeX - currentX;
            difference.DifferenceY = measured.RelativeY - currentY;
            difference.Relevant = Math.Abs(difference.DifferenceX) > DifferenceTolerance
                || Math.Abs(difference.DifferenceY) > DifferenceTolerance;
            return difference;
        }

        private static bool HasRelevantDifference(SqlBusAnchorDifferenceSet differences)
        {
            return differences != null
                && ((differences.R != null && differences.R.Relevant)
                    || (differences.S != null && differences.S.Relevant)
                    || (differences.T != null && differences.T.Relevant));
        }

        private static string BuildRecommendation(SqlBusMacroAnchorCalibrationRequest request, SqlBusMeasuredMacroAnchors anchors)
        {
            return "Recommended MacroId=" + request.MacroId.ToString(CultureInfo.InvariantCulture) + " anchors: "
                + "R=" + FormatAnchor(anchors.R) + "; "
                + "S=" + FormatAnchor(anchors.S) + "; "
                + "T=" + FormatAnchor(anchors.T);
        }

        private static string FormatAnchor(SqlBusMeasuredMacroAnchor anchor)
        {
            return anchor == null || !anchor.Found ? "not-found" : F(anchor.RelativeX) + "," + F(anchor.RelativeY);
        }

        private static string FormatMeasured(SqlBusMeasuredMacroAnchors anchors)
        {
            return anchors == null ? string.Empty : "R=" + FormatAnchor(anchors.R) + " S=" + FormatAnchor(anchors.S) + " T=" + FormatAnchor(anchors.T);
        }

        private static string FormatDifferences(SqlBusAnchorDifferenceSet differences)
        {
            if (differences == null) return string.Empty;
            return "R=" + F(differences.R.DifferenceX) + "," + F(differences.R.DifferenceY)
                + " S=" + F(differences.S.DifferenceX) + "," + F(differences.S.DifferenceY)
                + " T=" + F(differences.T.DifferenceX) + "," + F(differences.T.DifferenceY);
        }

        private static double ConfiguredX(MacroPlacementAnchor configured, string phase)
        {
            if (configured == null) return 0;
            if (phase == "R") return configured.MacroRRelativeX;
            if (phase == "S") return configured.MacroSRelativeX;
            if (phase == "T") return configured.MacroTRelativeX;
            return 0;
        }

        private static MacroGeometryResult BuildGeometry(SqlBusMacroAnchorCalibrationRequest request)
        {
            return new MacroGeometryResult
            {
                Success = true,
                Geometry = new MacroGeometry
                {
                    MacroId = request.MacroId,
                    MacroName = Safe(request.MacroName),
                    MinX = 0,
                    MinY = 0,
                    MaxX = request.MacroWidth,
                    MaxY = request.MacroHeight
                },
                BoundingBox = new BoundingBoxInfo
                {
                    MinX = 0,
                    MinY = 0,
                    MaxX = request.MacroWidth,
                    MaxY = request.MacroHeight,
                    IsKnown = request.MacroWidth > 0 && request.MacroHeight > 0
                }
            };
        }

        private static SqlBusMacroAnchorCalibrationRequest Normalize(SqlBusMacroAnchorCalibrationRequest request)
        {
            request = request ?? new SqlBusMacroAnchorCalibrationRequest();
            if (request.XTolerance <= 0) request.XTolerance = 12;
            if (request.YTolerance <= 0) request.YTolerance = 30;
            if (request.VerticalTolerance <= 0) request.VerticalTolerance = 0.75;
            if (request.MinVerticalLength <= 0) request.MinVerticalLength = 5;
            if (request.MacroWidth <= 0 && (request.MacroId == 54 || Safe(request.MacroName).IndexOf("Partida Direta", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                request.MacroWidth = 15;
            }
            if (request.MacroHeight <= 0 && (request.MacroId == 54 || Safe(request.MacroName).IndexOf("Partida Direta", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                request.MacroHeight = 195;
            }
            return request;
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
