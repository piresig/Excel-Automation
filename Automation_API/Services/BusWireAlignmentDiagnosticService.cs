using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using EwAPI;

namespace Automation_API.Services
{
    public class BusWireAlignmentDiagnosticService
    {
        private const double HorizontalTolerance = 0.5;
        private const double HorizontalYBucket = 0.5;
        private const double MinRawHorizontalSegmentLength = 5.0;
        private const double MinCandidateTotalLength = 40.0;
        private const double MinCandidateXSpan = 80.0;
        private const double MaxPhaseSpacing = 30.0;
        private const double MinPhaseSpacing = 2.0;
        private const int MinParallelLinesForGroup = 2;
        private const int PreferredGroupSize = 3;
        private readonly IEwApplicationX application;

        public BusWireAlignmentDiagnosticService()
            : this(null)
        {
        }

        public BusWireAlignmentDiagnosticService(IEwApplicationX application)
        {
            this.application = application;
        }

        public BusWireAlignmentResult Diagnose(BusWireAlignmentRequest request)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            BusWireAlignmentResult result = new BusWireAlignmentResult();
            request = Normalize(request);
            string odaPath = string.Empty;
            int totalLineEntities = 0;

            try
            {
                List<BusWireCandidate> sqlWireCandidates = TryDetectSqlBusWires(request, result);
                bool useSqlBus = sqlWireCandidates.Count >= 3;

                if (useSqlBus)
                {
                    result.WireCandidates = sqlWireCandidates;
                    result.BusSource = "sql-server tew_line + tew_equipotential";
                    result.HorizontalRawSegmentCount = sqlWireCandidates.Count;
                    result.HorizontalYGroupCount = Math.Max(result.HorizontalYGroupCount, sqlWireCandidates.Count);
                    result.PageDrawingPathSource = "skipped because SQL R/S/T bus source is authoritative";
                    result.PageDxfCoordinateMode = "sql-server";
                    AddUniqueWarning(result.Warnings, "Page R/S/T bus wires loaded from SQL Server tew_line + tew_equipotential. Page DXF resolver/conversion was skipped for this positioning test.");
                }
                else
                {
                    PageDrawingPathResolveResult pagePath = ResolvePageDwgPath(request);
                    result.PageDwgPath = pagePath.ResolvedPath;
                    result.PageDrawingPathSource = pagePath.Source;
                    result.PageDrawingPathCandidates = pagePath.Candidates;
                    result.PageDrawingPathWarnings = pagePath.Warnings;
                    foreach (string warning in pagePath.Warnings)
                    {
                        if (!result.Warnings.Contains(warning))
                        {
                            result.Warnings.Add(warning);
                        }
                    }

                    result.PageDwgResolved = !string.IsNullOrWhiteSpace(result.PageDwgPath) && File.Exists(result.PageDwgPath);

                    if (!result.PageDwgResolved)
                    {
                        if (!result.Warnings.Contains("Page DWG path not resolved yet."))
                        {
                            result.Warnings.Add("Page DWG path not resolved yet.");
                        }
                        result.MacroAnchors = BuildMacroAnchorFallback(request, result.Warnings);
                        EvaluateMacroAnchorReliability(result);
                        result.SvgDataUrl = BuildSvgDataUrl(BuildSvg(request, result));
                        result.Success = true;
                        result.Message = "Geometric alignment candidate unavailable. SQL R/S/T bus source and page DWG path were not resolved yet. Electrical connection must be validated in SWE.";
                        return result;
                    }

                    string dxfPath = result.PageDwgPath;
                    if (!string.Equals(Path.GetExtension(result.PageDwgPath), ".dxf", StringComparison.OrdinalIgnoreCase))
                    {
                        odaPath = new OdaPathResolver().Resolve() ?? string.Empty;
                        string warning;
                        string log;
                        string tempRoot = Path.Combine(GetCacheFolder("BusWireAlignmentCache"), "convert-" + Guid.NewGuid().ToString("N"));
                        dxfPath = new OdaDxfConverter().ConvertToDxf(odaPath, result.PageDwgPath, tempRoot, out warning, out log);
                        if (!string.IsNullOrWhiteSpace(warning))
                        {
                            result.Warnings.Add(warning);
                        }
                    }

                    result.DxfPath = dxfPath ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(result.DxfPath) || !File.Exists(result.DxfPath))
                    {
                        result.Warnings.Add("Page DXF conversion failed.");
                        result.MacroAnchors = BuildMacroAnchorFallback(request, result.Warnings);
                        EvaluateMacroAnchorReliability(result);
                        result.SvgDataUrl = BuildSvgDataUrl(BuildSvg(request, result));
                        result.Success = true;
                        result.Message = "Geometric alignment candidate unavailable. Page DXF conversion failed. Electrical connection must be validated in SWE.";
                        return result;
                    }

                    FileInfo dxfFile = new FileInfo(result.DxfPath);
                    result.DxfExists = true;
                    result.DxfFileSize = dxfFile.Length;

                    DxfBusParseResult parsed = ParseDxf(result.DxfPath);
                    DxfBounds pageBounds = CalculateBounds(parsed.LineSegments);
                    if (pageBounds != null && pageBounds.IsKnown)
                    {
                        result.PageDxfMinY = pageBounds.MinY;
                        result.PageDxfMaxY = pageBounds.MaxY;
                        result.PageDxfYTransformBase = pageBounds.MaxY;
                        result.PageDxfCoordinateMode = "raw";
                    }
                    foreach (string warning in parsed.Warnings)
                    {
                        if (!result.Warnings.Contains(warning))
                        {
                            result.Warnings.Add(warning);
                        }
                    }
                    totalLineEntities = parsed.LineSegments.Count;
                    result.TotalEntities = parsed.EntityTypes.Values.Sum();
                    result.EntityTypeSummary = BuildEntityTypeSummary(parsed.EntityTypes);
                    result.TotalLineSegments = parsed.LineSegments.Count;

                    result.WireCandidates = DetectHorizontalWires(parsed, request, result);
                    result.BusSource = "page-dxf-geometry";
                }

                result.BusGroups = BuildGroups(result.WireCandidates, request.TargetPhases);
                result.SelectedBusGroup = result.BusGroups.OrderByDescending(g => g.Confidence).FirstOrDefault() ?? new BusWireGroupCandidate();
                result.MacroAnchors = BuildMacroAnchors(request, result);
                EvaluateMacroAnchorReliability(result);
                CalculateSuggestedPlacement(request, result);
                result.SvgDataUrl = BuildSvgDataUrl(BuildSvg(request, result));
                result.Success = true;
                result.Message = "Geometric alignment candidate. Electrical connection must be validated in SWE.";
                if (result.WireCandidates.Count == 0)
                {
                    result.Warnings.Add("No horizontal bus wire candidates detected.");
                }
                if (result.BusGroups.Count == 0)
                {
                    result.Warnings.Add("No parallel bus wire group detected.");
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Bus wire alignment diagnostic failed.";
                result.Warnings.Add(ShortError(ex));
            }
            finally
            {
                stopwatch.Stop();
                result.ElapsedMs = stopwatch.ElapsedMilliseconds;
                WriteLog(request, result, odaPath, totalLineEntities);
            }

            return result;
        }

        private static BusWireAlignmentRequest Normalize(BusWireAlignmentRequest request)
        {
            request = request ?? new BusWireAlignmentRequest();
            request.MacroName = Safe(request.MacroName);
            request.PageName = Safe(request.PageName);
            request.PageTag = Safe(request.PageTag);
            request.PageDwgPath = Safe(request.PageDwgPath);
            request.ApplicationDataFolder = Safe(request.ApplicationDataFolder);
            if (request.TargetPhases == null || request.TargetPhases.Count == 0)
            {
                request.TargetPhases = new List<string> { "R", "S", "T" };
            }
            if (request.MacroWidth <= 0) request.MacroWidth = 60;
            if (request.MacroHeight <= 0) request.MacroHeight = 60;
            if (request.UsableMaxX <= request.UsableMinX) request.UsableMaxX = Math.Max(420, request.CurrentPlacementX + request.MacroWidth + 40);
            if (request.UsableMaxY <= request.UsableMinY) request.UsableMaxY = Math.Max(297, request.CurrentPlacementY + request.MacroHeight + 40);
            return request;
        }

        private PageDrawingPathResolveResult ResolvePageDwgPath(BusWireAlignmentRequest request)
        {
            return new PageDrawingPathResolver(application).Resolve(request);
        }

        private List<BusWireCandidate> TryDetectSqlBusWires(BusWireAlignmentRequest request, BusWireAlignmentResult result)
        {
            List<BusWireCandidate> candidates = new List<BusWireCandidate>();
            try
            {
                if (request == null || request.ProjectId <= 0)
                {
                    return candidates;
                }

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

                ProjectRstSqlBusAuditResult audit = new ProjectRstSqlBusReader(application).Audit(auditRequest);
                if (audit == null)
                {
                    return candidates;
                }

                result.SqlBusAuditSuccess = audit.Success;
                result.SqlBusDatabaseName = audit.DatabaseName ?? string.Empty;
                result.SqlBusProjectId = audit.ProjectId;
                result.SqlBusPageFileId = audit.PageFileId;
                result.SqlBusPageFileIdSource = audit.PageFileIdSource ?? string.Empty;
                result.SqlBusSegmentCount = audit.TotalRows;
                result.SqlBusPhaseSummary = BuildSqlPhaseSummary(audit.Phases);

                foreach (string warning in audit.Warnings ?? new List<string>())
                {
                    AddUniqueWarning(result.Warnings, "SQL R/S/T audit: " + warning);
                }

                if (!audit.Success || audit.Phases == null || audit.Phases.Count == 0)
                {
                    return candidates;
                }

                int index = 1;
                foreach (ProjectRstSqlPhaseSummary phase in audit.Phases
                    .Where(p => p != null && p.HasMainHorizontal)
                    .OrderByDescending(p => p.MainHorizontalY))
                {
                    double x1 = Math.Min(phase.MainHorizontalXMin, phase.MainHorizontalXMax);
                    double x2 = Math.Max(phase.MainHorizontalXMin, phase.MainHorizontalXMax);
                    double length = Math.Max(0, x2 - x1);
                    if (length <= 0)
                    {
                        continue;
                    }

                    candidates.Add(new BusWireCandidate
                    {
                        Id = "sql-" + (phase.Phase ?? string.Empty) + "-" + index.ToString(CultureInfo.InvariantCulture),
                        X1 = x1,
                        Y1 = phase.MainHorizontalY,
                        X2 = x2,
                        Y2 = phase.MainHorizontalY,
                        Length = length,
                        TotalSegmentLength = length,
                        SegmentCount = Math.Max(phase.SegmentCount, 1),
                        Angle = 0,
                        Layer = string.Empty,
                        Color = phase.Color ?? string.Empty,
                        LineType = phase.LinkTypeName ?? string.Empty,
                        NearbyText = phase.Phase ?? string.Empty,
                        GuessedPhase = phase.Phase ?? string.Empty,
                        Confidence = 0.96,
                        Source = "sql-server tew_line + tew_equipotential"
                    });
                    index++;
                }
            }
            catch (Exception ex)
            {
                AddUniqueWarning(result.Warnings, "SQL R/S/T bus lookup failed; falling back to DXF geometry. " + ShortError(ex));
            }

            return candidates;
        }

        private static string BuildSqlPhaseSummary(List<ProjectRstSqlPhaseSummary> phases)
        {
            if (phases == null || phases.Count == 0)
            {
                return string.Empty;
            }

            return string.Join(" | ", phases.Select(p =>
                (p.Phase ?? string.Empty) + ": equ_id=" + p.EquipotentialId.ToString(CultureInfo.InvariantCulture)
                + "; color=" + (p.Color ?? string.Empty)
                + "; gauge=" + (p.SectionOrGauge ?? string.Empty)
                + "; segments=" + p.SegmentCount.ToString(CultureInfo.InvariantCulture)
                + (p.HasMainHorizontal ? "; mainHorizontal=Y " + F(p.MainHorizontalY) + " X " + F(p.MainHorizontalXMin) + "-" + F(p.MainHorizontalXMax) : string.Empty)));
        }

        private static List<BusWireCandidate> DetectHorizontalWires(DxfBusParseResult parsed, BusWireAlignmentRequest request, BusWireAlignmentResult result)
        {
            List<DxfLineSegment> horizontalSegments = new List<DxfLineSegment>();
            int rejected = 0;

            foreach (DxfLineSegment line in parsed.LineSegments ?? new List<DxfLineSegment>())
            {
                double dx = Math.Abs(line.X2 - line.X1);
                double dy = Math.Abs(line.Y2 - line.Y1);
                if (dy <= HorizontalTolerance && dx >= MinRawHorizontalSegmentLength)
                {
                    horizontalSegments.Add(line);
                }
                else if (dy <= HorizontalTolerance)
                {
                    rejected++;
                }
            }

            result.HorizontalRawSegmentCount = horizontalSegments.Count;
            result.RejectedHorizontalSegmentCount = rejected;

            var groupedByY = horizontalSegments
                .GroupBy(line => RoundToBucket((line.Y1 + line.Y2) / 2.0, HorizontalYBucket))
                .Select(group => new
                {
                    Y = group.Key,
                    Segments = group.ToList(),
                    XMin = group.Min(l => Math.Min(l.X1, l.X2)),
                    XMax = group.Max(l => Math.Max(l.X1, l.X2)),
                    TotalLength = group.Sum(l => Math.Abs(l.X2 - l.X1)),
                    SegmentCount = group.Count(),
                    Layer = MostCommon(group.Select(l => l.Layer)),
                    Color = MostCommon(group.Select(l => l.Color)),
                    LineType = MostCommon(group.Select(l => l.LineType))
                })
                .OrderByDescending(g => Math.Max(g.TotalLength, g.XMax - g.XMin))
                .ToList();

            result.HorizontalYGroupCount = groupedByY.Count;

            List<BusWireCandidate> candidates = new List<BusWireCandidate>();
            int index = 1;
            foreach (var group in groupedByY)
            {
                double xSpan = group.XMax - group.XMin;
                if (group.TotalLength < MinCandidateTotalLength && xSpan < MinCandidateXSpan)
                {
                    continue;
                }

                string nearbyText = FindNearbyText(parsed.Texts, group.XMin, group.XMax, group.Y);
                double confidence = 0.42;
                if (group.TotalLength >= 200 || xSpan >= 200) confidence += 0.12;
                if (group.SegmentCount > 1) confidence += 0.06;
                if (!string.IsNullOrWhiteSpace(nearbyText)) confidence += 0.18;

                candidates.Add(new BusWireCandidate
                {
                    Id = "wire-y-" + index.ToString(CultureInfo.InvariantCulture),
                    X1 = group.XMin,
                    Y1 = group.Y,
                    X2 = group.XMax,
                    Y2 = group.Y,
                    Length = xSpan,
                    TotalSegmentLength = group.TotalLength,
                    SegmentCount = group.SegmentCount,
                    Angle = 0,
                    Layer = group.Layer,
                    Color = group.Color,
                    LineType = group.LineType,
                    NearbyText = nearbyText,
                    GuessedPhase = GuessPhase(nearbyText),
                    Confidence = Math.Min(confidence, 0.82),
                    Source = "horizontal Y group"
                });
                index++;
            }

            return candidates
                .OrderByDescending(c => Math.Max(c.TotalSegmentLength, c.Length))
                .ThenBy(c => c.Y1)
                .Take(80)
                .ToList();
        }

        private static List<BusWireGroupCandidate> BuildGroups(List<BusWireCandidate> wires, List<string> targetPhases)
        {
            List<BusWireGroupCandidate> groups = new List<BusWireGroupCandidate>();
            List<BusWireCandidate> ordered = (wires ?? new List<BusWireCandidate>())
                .OrderByDescending(w => Math.Max(w.TotalSegmentLength, w.Length))
                .Take(40)
                .OrderBy(w => w.Y1)
                .ToList();

            int id = 1;
            for (int size = Math.Min(4, ordered.Count); size >= MinParallelLinesForGroup; size--)
            {
                foreach (List<BusWireCandidate> group in EnumerateGroups(ordered, size))
                {
                    BusWireGroupCandidate candidate = TryBuildGroup(group, targetPhases, id);
                    if (candidate == null)
                    {
                        continue;
                    }

                    groups.Add(candidate);
                    id++;
                }
            }

            return groups
                .GroupBy(g => string.Join("|", g.YPositions.Select(F)))
                .Select(g => g.OrderByDescending(x => x.Confidence).First())
                .OrderByDescending(g => g.Confidence)
                .ThenByDescending(g => g.Wires.Count)
                .Take(20)
                .ToList();
        }

        private static IEnumerable<List<BusWireCandidate>> EnumerateGroups(List<BusWireCandidate> ordered, int size)
        {
            if (ordered == null || ordered.Count < size)
            {
                yield break;
            }

            if (size == 2)
            {
                for (int a = 0; a < ordered.Count - 1; a++)
                {
                    for (int b = a + 1; b < ordered.Count; b++)
                    {
                        yield return new List<BusWireCandidate> { ordered[a], ordered[b] };
                    }
                }
            }
            else if (size == 3)
            {
                for (int a = 0; a < ordered.Count - 2; a++)
                {
                    for (int b = a + 1; b < ordered.Count - 1; b++)
                    {
                        for (int c = b + 1; c < ordered.Count; c++)
                        {
                            yield return new List<BusWireCandidate> { ordered[a], ordered[b], ordered[c] };
                        }
                    }
                }
            }
            else if (size == 4)
            {
                for (int a = 0; a < ordered.Count - 3; a++)
                {
                    for (int b = a + 1; b < ordered.Count - 2; b++)
                    {
                        for (int c = b + 1; c < ordered.Count - 1; c++)
                        {
                            for (int d = c + 1; d < ordered.Count; d++)
                            {
                                yield return new List<BusWireCandidate> { ordered[a], ordered[b], ordered[c], ordered[d] };
                            }
                        }
                    }
                }
            }
        }

        private static BusWireGroupCandidate TryBuildGroup(List<BusWireCandidate> group, List<string> targetPhases, int id)
        {
            if (group == null || group.Count < MinParallelLinesForGroup)
            {
                return null;
            }

            group = group.OrderBy(w => w.Y1).ToList();
            double yRange = group.Max(w => w.Y1) - group.Min(w => w.Y1);
            if (yRange > MaxPhaseSpacing * Math.Max(1, group.Count - 1))
            {
                return null;
            }

            List<double> spacings = group.Zip(group.Skip(1), (a, b) => Math.Abs(b.Y1 - a.Y1)).ToList();
            double avgSpacing = spacings.Count == 0 ? 0 : spacings.Average();
            if (avgSpacing > 0 && (avgSpacing < MinPhaseSpacing || avgSpacing > MaxPhaseSpacing))
            {
                return null;
            }

            double spacingSpread = spacings.Count <= 1 ? 0 : spacings.Max() - spacings.Min();
            if (avgSpacing > 0 && spacingSpread > Math.Max(2.5, avgSpacing * 0.45))
            {
                return null;
            }

            double overlapXMin = group.Max(w => w.X1);
            double overlapXMax = group.Min(w => w.X2);
            double overlap = overlapXMax - overlapXMin;
            double maxSpan = group.Max(w => Math.Max(1, w.X2 - w.X1));
            if (overlap < Math.Min(40.0, maxSpan * 0.20))
            {
                return null;
            }

            List<BusWireCandidate> topDown = group.OrderByDescending(w => w.Y1).ToList();
            AssignPhases(topDown, targetPhases);
            List<string> phases = topDown.Select(w => w.GuessedPhase).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            bool hasNamedPhases = phases.Any(p => string.Equals(p, "R", StringComparison.OrdinalIgnoreCase) || string.Equals(p, "S", StringComparison.OrdinalIgnoreCase) || string.Equals(p, "T", StringComparison.OrdinalIgnoreCase));
            double confidence = 0.44;
            if (topDown.Count >= 3) confidence += 0.18;
            if (topDown.Count >= 4) confidence += 0.05;
            if (hasNamedPhases) confidence += 0.13;
            if (overlap > 120) confidence += 0.08;
            if (spacingSpread <= Math.Max(1.0, avgSpacing * 0.20)) confidence += 0.07;

            return new BusWireGroupCandidate
            {
                Id = "group-" + id.ToString(CultureInfo.InvariantCulture),
                Wires = topDown,
                PhasesDetected = phases,
                AverageSpacing = avgSpacing,
                YPositions = topDown.Select(w => w.Y1).ToList(),
                XMin = topDown.Min(w => w.X1),
                XMax = topDown.Max(w => w.X2),
                Confidence = Math.Min(confidence, 0.88),
                Reason = hasNamedPhases
                    ? "Parallel horizontal Y groups with phase text or inferred phase labels."
                    : "Parallel horizontal Y groups; phases inferred by vertical order."
            };
        }

        private static void AssignPhases(List<BusWireCandidate> group, List<string> targetPhases)
        {
            List<string> phases = targetPhases == null || targetPhases.Count == 0 ? new List<string> { "R", "S", "T" } : targetPhases;
            for (int i = 0; i < group.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(group[i].GuessedPhase))
                {
                    group[i].GuessedPhase = i < phases.Count ? phases[i] : "Phase" + (i + 1).ToString(CultureInfo.InvariantCulture);
                    group[i].Confidence = Math.Max(group[i].Confidence, 0.45);
                }
            }
        }

        private List<MacroConnectionAnchor> BuildMacroAnchors(BusWireAlignmentRequest request, BusWireAlignmentResult result)
        {
            List<MacroConnectionAnchor> anchors = new List<MacroConnectionAnchor>();
            try
            {
                string macroDxfPath;
                InsertionBaseInfo insertionBase;
                DxfBusParseResult macroParsed = ParseMacroDxf(request, result, out macroDxfPath, out insertionBase);
                result.MacroDxfPath = macroDxfPath ?? string.Empty;
                if (macroParsed == null || macroParsed.LineSegments.Count == 0)
                {
                    AddUniqueWarning(result.Warnings, "Macro drawing DXF unavailable or without readable line entities; using provisional anchors.");
                    return BuildMacroAnchorFallback(request, result.Warnings);
                }

                DxfBounds bounds = CalculateBounds(macroParsed.LineSegments);

                // For motor-starter bus alignment, the electrical connection point is the top endpoint
                // of each incoming macro conductor, not the visual R/S/T text label. Prefer physical
                // vertical-wire endpoints and only keep text labels as a secondary diagnostic fallback.
                List<MacroConnectionAnchor> geometryAnchors = DetectGeometryBasedMacroAnchors(request, macroParsed, bounds, insertionBase);
                if (geometryAnchors.Count >= 3)
                {
                    result.MacroAnchorCandidateCount = geometryAnchors.Count;
                    AddUniqueWarning(result.Warnings, "Macro R/S/T anchors detected from top endpoints of vertical DXF conductor geometry.");
                    return geometryAnchors;
                }

                List<MacroConnectionAnchor> textAnchors = DetectTextBasedMacroAnchors(request, macroParsed, bounds, insertionBase);
                if (textAnchors.Count >= 3)
                {
                    result.MacroAnchorCandidateCount = textAnchors.Count;
                    AddUniqueWarning(result.Warnings, "Macro R/S/T labels detected from DXF text/attributes; using nearest vertical conductor top endpoints as fallback anchors.");
                    return textAnchors;
                }

                result.MacroAnchorCandidateCount = Math.Max(textAnchors.Count, geometryAnchors.Count);
                AddUniqueWarning(result.Warnings, "Real macro R/S/T anchors were not detected with enough confidence; using provisional anchors.");
                return BuildMacroAnchorFallback(request, result.Warnings);
            }
            catch (Exception ex)
            {
                AddUniqueWarning(result.Warnings, "Macro anchor detection failed; using provisional anchors. " + ShortError(ex));
                return BuildMacroAnchorFallback(request, result.Warnings);
            }
        }

        private DxfBusParseResult ParseMacroDxf(BusWireAlignmentRequest request, BusWireAlignmentResult result, out string macroDxfPath, out InsertionBaseInfo insertionBase)
        {
            macroDxfPath = string.Empty;
            insertionBase = new InsertionBaseInfo { X = request.InsertionBaseX, Y = request.InsertionBaseY, IsKnown = true, Source = "request" };

            if (request.MacroId <= 0)
            {
                AddUniqueWarning(result.Warnings, "Macro ID unavailable; real macro anchor detection skipped.");
                return null;
            }

            MacroFolderResolveResult resolved = new MacroFolderResolver(new UserConfigurationsStore()).Resolve(request.ApplicationDataFolder, request.MacroId);
            if (resolved == null || !resolved.Success || string.IsNullOrWhiteSpace(resolved.MacroFolder) || !Directory.Exists(resolved.MacroFolder))
            {
                AddUniqueWarning(result.Warnings, "Macro folder could not be resolved for anchor detection: " + (resolved == null ? string.Empty : resolved.Message));
                return null;
            }

            string drawing = ResolveMacroDrawingFile(resolved.MacroFolder);
            if (string.IsNullOrWhiteSpace(drawing) || !File.Exists(drawing))
            {
                AddUniqueWarning(result.Warnings, "Macro drawing file could not be resolved for anchor detection.");
                return null;
            }

            if (string.Equals(Path.GetExtension(drawing), ".dxf", StringComparison.OrdinalIgnoreCase))
            {
                macroDxfPath = drawing;
            }
            else
            {
                string oda = new OdaPathResolver().Resolve() ?? string.Empty;
                string warning;
                string log;
                string tempRoot = Path.Combine(GetCacheFolder("BusWireMacroAnchorCache"), "convert-" + Guid.NewGuid().ToString("N"));
                macroDxfPath = new OdaDxfConverter().ConvertToDxf(oda, drawing, tempRoot, out warning, out log);
                if (!string.IsNullOrWhiteSpace(warning))
                {
                    AddUniqueWarning(result.Warnings, "Macro ODA conversion warning: " + warning);
                }
            }

            if (string.IsNullOrWhiteSpace(macroDxfPath) || !File.Exists(macroDxfPath))
            {
                AddUniqueWarning(result.Warnings, "Macro DXF conversion failed; real anchor detection skipped.");
                return null;
            }

            // Keep the insertion base supplied by MacroGeometryService/PageLayoutPreview request.
            // In prior tests, DXF-reported insertion bases could shift the anchor conversion and
            // produce valid-looking but out-of-page placement suggestions. The request insertion
            // base is the same coordinate basis used for Excel Automation placement and preview.
            AddUniqueWarning(result.Warnings, "Macro anchor conversion uses request insertion base from macro geometry, not DXF-reported insertion base.");

            return ParseDxf(macroDxfPath);
        }

        private static string ResolveMacroDrawingFile(string macroFolder)
        {
            if (string.IsNullOrWhiteSpace(macroFolder) || !Directory.Exists(macroFolder))
            {
                return string.Empty;
            }

            string drawingsFolder = Path.Combine(macroFolder, "Drawings");
            List<string> roots = new List<string>();
            if (Directory.Exists(drawingsFolder)) roots.Add(drawingsFolder);
            roots.Add(macroFolder);

            string[] extensions = new[] { ".ewg", ".EWG", ".dwg", ".DWG", ".dxf", ".DXF" };
            foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                foreach (string extension in extensions)
                {
                    string drawing = Directory.GetFiles(root, "*" + extension, SearchOption.AllDirectories)
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                        .FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(drawing))
                    {
                        return drawing;
                    }
                }
            }

            return string.Empty;
        }

        private static List<MacroConnectionAnchor> DetectTextBasedMacroAnchors(BusWireAlignmentRequest request, DxfBusParseResult parsed, DxfBounds bounds, InsertionBaseInfo insertionBase)
        {
            List<MacroConnectionAnchor> anchors = new List<MacroConnectionAnchor>();
            Dictionary<string, string[]> patterns = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "R", new[] { "R", "L1", "BUS_R", "ANCHOR_R", "PHASE_R" } },
                { "S", new[] { "S", "L2", "BUS_S", "ANCHOR_S", "PHASE_S" } },
                { "T", new[] { "T", "L3", "BUS_T", "ANCHOR_T", "PHASE_T" } }
            };

            foreach (KeyValuePair<string, string[]> phase in patterns)
            {
                DxfText label = (parsed.Texts ?? new List<DxfText>())
                    .Where(t => MatchesAnchorLabel(t.Text, phase.Value))
                    .OrderByDescending(t => t.Y)
                    .FirstOrDefault();
                if (label == null)
                {
                    continue;
                }

                DxfLineSegment segment = FindNearestVerticalSegment(parsed.LineSegments, label.X, label.Y, bounds, 18.0);
                double anchorX = label.X;
                double anchorY = label.Y;
                if (segment != null)
                {
                    anchorX = (segment.X1 + segment.X2) / 2.0;
                    anchorY = Math.Max(segment.Y1, segment.Y2);
                }

                anchors.Add(ToPageAnchor(request, phase.Key, phase.Key + " macro anchor", anchorX, anchorY, insertionBase, "real-dxf-text", 0.78));
            }

            return anchors
                .GroupBy(a => a.Phase, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.OrderByDescending(a => a.Confidence).First())
                .OrderByDescending(a => a.Y)
                .ToList();
        }

        private static List<MacroConnectionAnchor> DetectGeometryBasedMacroAnchors(BusWireAlignmentRequest request, DxfBusParseResult parsed, DxfBounds bounds, InsertionBaseInfo insertionBase)
        {
            if (bounds == null || !bounds.IsKnown)
            {
                return new List<MacroConnectionAnchor>();
            }

            double minVerticalLength = Math.Max(8.0, bounds.Height * 0.08);
            double topBandMinY = bounds.MaxY - Math.Max(25.0, bounds.Height * 0.35);
            List<DxfLineSegment> verticals = (parsed.LineSegments ?? new List<DxfLineSegment>())
                .Where(l => Math.Abs(l.X2 - l.X1) <= 0.8)
                .Where(l => Math.Abs(l.Y2 - l.Y1) >= minVerticalLength)
                .Where(l => Math.Max(l.Y1, l.Y2) >= topBandMinY)
                .OrderByDescending(l => Math.Abs(l.Y2 - l.Y1))
                .ToList();

            List<DxfLineSegment> clustered = new List<DxfLineSegment>();
            foreach (DxfLineSegment line in verticals)
            {
                double x = (line.X1 + line.X2) / 2.0;
                if (clustered.Any(existing => Math.Abs(((existing.X1 + existing.X2) / 2.0) - x) <= 1.2))
                {
                    continue;
                }
                clustered.Add(line);
            }

            List<DxfLineSegment> selected = clustered
                .OrderByDescending(l => Math.Max(l.Y1, l.Y2))
                .ThenBy(l => (l.X1 + l.X2) / 2.0)
                .Take(4)
                .ToList();

            if (selected.Count < 3)
            {
                return new List<MacroConnectionAnchor>();
            }

            List<string> phases = new List<string> { "R", "S", "T", "Phase4" };
            List<MacroConnectionAnchor> anchors = new List<MacroConnectionAnchor>();
            selected = selected.OrderByDescending(l => Math.Max(l.Y1, l.Y2)).ThenBy(l => (l.X1 + l.X2) / 2.0).ToList();
            for (int i = 0; i < selected.Count && i < phases.Count; i++)
            {
                DxfLineSegment line = selected[i];
                double anchorX = (line.X1 + line.X2) / 2.0;
                double anchorY = Math.Max(line.Y1, line.Y2);
                anchors.Add(ToPageAnchor(request, phases[i], phases[i] + " top wire endpoint", anchorX, anchorY, insertionBase, "top-wire-endpoints", i < 3 ? 0.82 : 0.60));
            }

            return anchors.Take(3).ToList();
        }

        private static DxfLineSegment FindNearestVerticalSegment(List<DxfLineSegment> lines, double x, double y, DxfBounds bounds, double maxDistance)
        {
            return (lines ?? new List<DxfLineSegment>())
                .Where(l => Math.Abs(l.X2 - l.X1) <= 0.8)
                .Select(l => new
                {
                    Line = l,
                    X = (l.X1 + l.X2) / 2.0,
                    YMin = Math.Min(l.Y1, l.Y2),
                    YMax = Math.Max(l.Y1, l.Y2)
                })
                .Where(v => Math.Abs(v.X - x) <= maxDistance && y >= v.YMin - maxDistance && y <= v.YMax + maxDistance)
                .OrderBy(v => Math.Abs(v.X - x) + Math.Abs(Math.Max(v.YMin, Math.Min(v.YMax, y)) - y))
                .Select(v => v.Line)
                .FirstOrDefault();
        }

        private static MacroConnectionAnchor ToPageAnchor(BusWireAlignmentRequest request, string phase, string name, double macroX, double macroY, InsertionBaseInfo insertionBase, string source, double confidence)
        {
            double baseX = insertionBase != null && insertionBase.IsKnown ? insertionBase.X : request.InsertionBaseX;
            double baseY = insertionBase != null && insertionBase.IsKnown ? insertionBase.Y : request.InsertionBaseY;
            return new MacroConnectionAnchor
            {
                Name = name,
                Phase = phase,
                X = request.CurrentPlacementX + (macroX - baseX),
                Y = request.CurrentPlacementY + (macroY - baseY),
                Source = source,
                Confidence = confidence
            };
        }

        private static bool MatchesAnchorLabel(string text, string[] patterns)
        {
            string value = NormalizeAnchorText(text);
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            foreach (string pattern in patterns ?? new string[0])
            {
                string normalizedPattern = NormalizeAnchorText(pattern);
                if (value == normalizedPattern || value.Contains(normalizedPattern))
                {
                    return true;
                }
            }

            return false;
        }

        private static string NormalizeAnchorText(string value)
        {
            value = Safe(value).ToUpperInvariant();
            value = value.Replace("%", string.Empty).Replace(" ", string.Empty).Replace("-", "_");
            return value;
        }

        private static DxfBounds CalculateBounds(List<DxfLineSegment> lines)
        {
            DxfBounds bounds = new DxfBounds();
            if (lines == null || lines.Count == 0)
            {
                return bounds;
            }

            bounds.MinX = lines.Min(l => Math.Min(l.X1, l.X2));
            bounds.MaxX = lines.Max(l => Math.Max(l.X1, l.X2));
            bounds.MinY = lines.Min(l => Math.Min(l.Y1, l.Y2));
            bounds.MaxY = lines.Max(l => Math.Max(l.Y1, l.Y2));
            bounds.IsKnown = bounds.MaxX > bounds.MinX && bounds.MaxY > bounds.MinY;
            return bounds;
        }

        private static List<MacroConnectionAnchor> BuildMacroAnchorFallback(BusWireAlignmentRequest request, List<string> warnings)
        {
            warnings.Add("Macro connection anchors not detected from drawing yet. Using provisional R/S/T top-edge anchors.");
            double x0 = request.CurrentPlacementX;
            double y0 = request.CurrentPlacementY + request.MacroHeight;
            double gap = request.MacroWidth / 4.0;
            return new List<MacroConnectionAnchor>
            {
                new MacroConnectionAnchor { Name = "R provisional", Phase = "R", X = x0 + gap, Y = y0, Source = "heuristic top edge", Confidence = 0.25 },
                new MacroConnectionAnchor { Name = "S provisional", Phase = "S", X = x0 + gap * 2, Y = y0, Source = "heuristic top edge", Confidence = 0.25 },
                new MacroConnectionAnchor { Name = "T provisional", Phase = "T", X = x0 + gap * 3, Y = y0, Source = "heuristic top edge", Confidence = 0.25 }
            };
        }

        private static void EvaluateMacroAnchorReliability(BusWireAlignmentResult result)
        {
            List<MacroConnectionAnchor> anchors = result == null || result.MacroAnchors == null
                ? new List<MacroConnectionAnchor>()
                : result.MacroAnchors;

            result.HasReliableMacroAnchors = anchors.Count >= 3
                && anchors.Count(a => a.Confidence >= 0.5) >= 3
                && !anchors.Any(IsProvisionalAnchor);

            result.MacroAnchorSource = result.HasReliableMacroAnchors
                ? MostCommon(anchors.Select(a => a.Source))
                : "provisional/heuristic";

            if (!result.HasReliableMacroAnchors && anchors.Count > 0)
            {
                AddUniqueWarning(result.Warnings, "Bus group may be detected, but macro anchors are provisional. Reliable placement calculation is disabled until real macro R/S/T anchors are detected.");
            }
        }

        private static bool IsProvisionalAnchor(MacroConnectionAnchor anchor)
        {
            if (anchor == null)
            {
                return true;
            }

            string source = Safe(anchor.Source).ToUpperInvariant();
            string name = Safe(anchor.Name).ToUpperInvariant();
            return anchor.Confidence < 0.5
                || source.Contains("HEURISTIC")
                || source.Contains("PROVISIONAL")
                || name.Contains("PROVISIONAL");
        }

        private static void AddUniqueWarning(List<string> warnings, string warning)
        {
            if (warnings == null || string.IsNullOrWhiteSpace(warning))
            {
                return;
            }

            if (!warnings.Contains(warning))
            {
                warnings.Add(warning);
            }
        }

        private static void CalculateSuggestedPlacement(BusWireAlignmentRequest request, BusWireAlignmentResult result)
        {
            result.SuggestedX = request.CurrentPlacementX;
            result.SuggestedY = request.CurrentPlacementY;
            result.DeltaX = 0;
            result.DeltaY = 0;
            result.PlacementSuggestionReliable = false;
            result.PageDxfCoordinateMode = string.IsNullOrWhiteSpace(result.PageDxfCoordinateMode) ? "raw" : result.PageDxfCoordinateMode;

            if (result.SelectedBusGroup == null || result.SelectedBusGroup.Wires == null || result.SelectedBusGroup.Wires.Count == 0)
            {
                AddUniqueWarning(result.Warnings, "Bus group unavailable; suggested placement remains current placement.");
                result.Confidence = 0;
                return;
            }

            if (!result.HasReliableMacroAnchors)
            {
                result.Confidence = Math.Min(result.SelectedBusGroup.Confidence, 0.35);
                result.SuggestedX = request.CurrentPlacementX;
                result.SuggestedY = request.CurrentPlacementY;
                result.DeltaX = 0;
                result.DeltaY = 0;
                result.PlacementSuggestionReliable = false;
                AddUniqueWarning(result.Warnings, "Bus group detected, but macro anchors are provisional. Placement suggestion remains current placement.");
                AddUniqueWarning(result.Warnings, "future: detect real macro R/S/T anchors before enabling automatic bus alignment.");
                return;
            }

            List<AnchorWirePair> matchedPairs = new List<AnchorWirePair>();
            List<string> usedPhases = new List<string>();
            List<BusWireCandidate> usedWires = new List<BusWireCandidate>();
            List<MacroConnectionAnchor> reliableAnchors = (result.MacroAnchors ?? new List<MacroConnectionAnchor>())
                .Where(a => a != null && a.Confidence >= 0.5 && !IsProvisionalAnchor(a))
                .GroupBy(a => Safe(a.Phase).ToUpperInvariant())
                .Select(g => g.OrderByDescending(a => a.Confidence).First())
                .ToList();

            foreach (MacroConnectionAnchor anchor in reliableAnchors)
            {
                BusWireCandidate wire = result.SelectedBusGroup.Wires.FirstOrDefault(w => string.Equals(w.GuessedPhase, anchor.Phase, StringComparison.OrdinalIgnoreCase));
                if (wire != null)
                {
                    matchedPairs.Add(new AnchorWirePair { Anchor = anchor, Wire = wire, Phase = anchor.Phase });
                    usedPhases.Add(anchor.Phase);
                    usedWires.Add(wire);
                }
            }

            result.BusPhasesUsed = usedPhases.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            result.BusWireCountUsed = usedWires.Select(w => w.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            result.BusPhasesIgnored = (result.SelectedBusGroup.Wires ?? new List<BusWireCandidate>())
                .Where(w => !usedWires.Any(u => string.Equals(u.Id, w.Id, StringComparison.OrdinalIgnoreCase)))
                .Select(w => string.IsNullOrWhiteSpace(w.GuessedPhase) ? w.Id : w.GuessedPhase)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            result.BusWireCountIgnored = Math.Max(0, (result.SelectedBusGroup.Wires == null ? 0 : result.SelectedBusGroup.Wires.Count) - result.BusWireCountUsed);

            if (matchedPairs.Count < 3)
            {
                AddUniqueWarning(result.Warnings, "Reliable macro anchors were detected, but fewer than three anchor phases matched selected bus phases; suggested placement remains current placement.");
                result.Confidence = Math.Min(result.SelectedBusGroup.Confidence, 0.45);
                result.PlacementSuggestionReliable = false;
                return;
            }

            bool usesSqlBus = UsesSqlBusWires(result);
            BusPlacementCandidate rawCandidate = EvaluatePlacementCandidate(request, result, matchedPairs, false);
            BusPlacementCandidate flippedCandidate = usesSqlBus ? new BusPlacementCandidate { Available = false } : EvaluatePlacementCandidate(request, result, matchedPairs, true);
            BusPlacementCandidate selectedCandidate = null;

            result.PlacementDeltaYSpread = rawCandidate.DeltaYSpread;
            result.PlacementDeltaYTolerance = rawCandidate.DeltaYTolerance;
            result.PlacementDeltaYConsistent = rawCandidate.DeltaYConsistent;
            result.PlacementDeltaYSummary = rawCandidate.DeltaYSummary ?? string.Empty;

            if (rawCandidate.Fits)
            {
                selectedCandidate = rawCandidate;
            }
            else if (!usesSqlBus && flippedCandidate.Fits)
            {
                selectedCandidate = flippedCandidate;
                result.PlacementDeltaYSpread = flippedCandidate.DeltaYSpread;
                result.PlacementDeltaYTolerance = flippedCandidate.DeltaYTolerance;
                result.PlacementDeltaYConsistent = flippedCandidate.DeltaYConsistent;
                result.PlacementDeltaYSummary = flippedCandidate.DeltaYSummary ?? string.Empty;
                AddUniqueWarning(result.Warnings, "Raw page DXF Y coordinates produced an out-of-area placement; using flipped page-DXF Y transform for bus alignment.");
            }

            if (selectedCandidate == null)
            {
                result.SuggestedX = request.CurrentPlacementX;
                result.SuggestedY = request.CurrentPlacementY;
                result.DeltaX = 0;
                result.DeltaY = 0;
                result.PlacementSuggestionReliable = false;
                result.Confidence = Math.Min(result.SelectedBusGroup.Confidence, usesSqlBus ? 0.60 : 0.45);
                AddUniqueWarning(result.Warnings, rawCandidate.Warning);
                if (!usesSqlBus && !string.IsNullOrWhiteSpace(flippedCandidate.Warning) && flippedCandidate.Available)
                {
                    AddUniqueWarning(result.Warnings, "Flipped page-DXF Y transform also failed: " + flippedCandidate.Warning);
                }
                AddUniqueWarning(result.Warnings, usesSqlBus
                    ? "SQL R/S/T bus wires and top macro endpoints were detected, but the calculated insertion would be outside the usable area. The suggestion was not applied automatically."
                    : "Bus alignment detected anchors and bus wires, but no page-DXF coordinate mode produced an in-page placement. The suggestion was not applied automatically.");
                AddUniqueWarning(result.Warnings, usesSqlBus
                    ? "future: validate macro top-wire endpoint detection and selected page usable area before enabling automatic bus alignment."
                    : "future: inspect page coordinate transform and macro anchor endpoints before enabling automatic bus alignment.");
                return;
            }

            result.SuggestedX = selectedCandidate.SuggestedX;
            result.SuggestedY = selectedCandidate.SuggestedY;
            result.DeltaX = selectedCandidate.DeltaX;
            result.DeltaY = selectedCandidate.DeltaY;
            result.PageDxfCoordinateMode = usesSqlBus ? "sql-server" : selectedCandidate.CoordinateMode;
            result.PageDxfYTransformBase = selectedCandidate.YTransformBase;
            result.PlacementSuggestionReliable = true;
            result.Confidence = Math.Min(result.SelectedBusGroup.Confidence, usesSqlBus ? 0.88 : (selectedCandidate.CoordinateMode == "raw" ? 0.75 : 0.68));
            if (result.BusWireCountIgnored > 0)
            {
                AddUniqueWarning(result.Warnings, "Bus group has extra phase/wire candidates; placement uses only phases matched by reliable macro anchors.");
            }
            AddUniqueWarning(result.Warnings, "future: sequential placement along bus using available X slots.");
        }

        private static bool UsesSqlBusWires(BusWireAlignmentResult result)
        {
            return result != null
                && result.WireCandidates != null
                && result.WireCandidates.Count > 0
                && result.WireCandidates.Any(w => w != null && !string.IsNullOrWhiteSpace(w.Source) && w.Source.IndexOf("sql-server", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static BusPlacementCandidate EvaluatePlacementCandidate(BusWireAlignmentRequest request, BusWireAlignmentResult result, List<AnchorWirePair> matchedPairs, bool flipY)
        {
            BusPlacementCandidate candidate = new BusPlacementCandidate
            {
                CoordinateMode = flipY ? "flipped-y" : "raw",
                YTransformBase = result.PageDxfYTransformBase,
                SuggestedX = request.CurrentPlacementX,
                SuggestedY = request.CurrentPlacementY,
                DeltaX = 0,
                DeltaY = 0,
                Available = !flipY || result.PageDxfYTransformBase > result.PageDxfMinY
            };

            if (!candidate.Available)
            {
                candidate.Warning = "Flipped page-DXF Y transform unavailable because page DXF bounds are unknown.";
                return candidate;
            }

            List<double> deltas = new List<double>();
            foreach (AnchorWirePair pair in matchedPairs)
            {
                double busY = GetBusYForPlacement(pair.Wire, result, flipY);
                deltas.Add(busY - pair.Anchor.Y);
            }

            if (deltas.Count < 3)
            {
                candidate.Warning = "Fewer than three anchor/wire pairs were available for placement calculation.";
                return candidate;
            }

            candidate.DeltaY = deltas.Average();
            candidate.DeltaYSpread = deltas.Max() - deltas.Min();
            candidate.DeltaYTolerance = 1.5;
            candidate.DeltaYConsistent = candidate.DeltaYSpread <= candidate.DeltaYTolerance;
            candidate.DeltaYSummary = string.Join(" | ", matchedPairs.Select(pair =>
                pair.Phase + "=" + F(GetBusYForPlacement(pair.Wire, result, flipY) - pair.Anchor.Y)));

            if (!candidate.DeltaYConsistent)
            {
                candidate.Warning = "Top-wire endpoint deltaY is not consistent across R/S/T: "
                    + candidate.DeltaYSummary
                    + "; spread=" + F(candidate.DeltaYSpread)
                    + "; tolerance=" + F(candidate.DeltaYTolerance) + ".";
                candidate.Fits = false;
                return candidate;
            }

            candidate.SuggestedY = request.CurrentPlacementY + candidate.DeltaY;
            candidate.Fits = SuggestedPlacementFitsUsableArea(request, candidate.SuggestedX, candidate.SuggestedY, out string warning);
            candidate.Warning = warning;
            return candidate;
        }

        private static double GetBusYForPlacement(BusWireCandidate wire, BusWireAlignmentResult result, bool flipY)
        {
            if (wire == null)
            {
                return 0;
            }

            if (flipY && result != null && result.PageDxfYTransformBase > result.PageDxfMinY)
            {
                return result.PageDxfYTransformBase - wire.Y1;
            }

            return wire.Y1;
        }

        private static bool SuggestedPlacementFitsUsableArea(BusWireAlignmentRequest request, double suggestedX, double suggestedY, out string warning)
        {
            warning = string.Empty;
            double minX = suggestedX + request.OffsetMinX;
            double maxX = suggestedX + request.OffsetMaxX;
            double minY = suggestedY + request.OffsetMinY;
            double maxY = suggestedY + request.OffsetMaxY;
            const double tolerance = 0.5;

            bool fits = minX >= request.UsableMinX - tolerance
                && maxX <= request.UsableMaxX + tolerance
                && minY >= request.UsableMinY - tolerance
                && maxY <= request.UsableMaxY + tolerance;

            if (!fits)
            {
                warning = "Suggested bus alignment placement is outside usable area: bbox "
                    + F(minX) + "," + F(minY) + " - " + F(maxX) + "," + F(maxY)
                    + "; usable " + F(request.UsableMinX) + "," + F(request.UsableMinY)
                    + " - " + F(request.UsableMaxX) + "," + F(request.UsableMaxY) + ".";
            }

            return fits;
        }

        private static double GetDisplayWireY(BusWireCandidate wire, BusWireAlignmentResult result)
        {
            return GetBusYForPlacement(wire, result, string.Equals(Safe(result == null ? string.Empty : result.PageDxfCoordinateMode), "flipped-y", StringComparison.OrdinalIgnoreCase));
        }

        private static string BuildSvg(BusWireAlignmentRequest request, BusWireAlignmentResult result)
        {
            double minX = Math.Min(request.UsableMinX, request.CurrentPlacementX) - 20;
            double maxX = Math.Max(request.UsableMaxX, request.CurrentPlacementX + request.MacroWidth) + 20;
            double minY = Math.Min(request.UsableMinY, Math.Min(request.CurrentPlacementY, result.SuggestedY)) - 20;
            double maxY = Math.Max(request.UsableMaxY, Math.Max(request.CurrentPlacementY + request.MacroHeight, result.SuggestedY + request.MacroHeight)) + 20;
            foreach (BusWireCandidate wire in result.WireCandidates)
            {
                minX = Math.Min(minX, wire.X1 - 20);
                maxX = Math.Max(maxX, wire.X2 + 20);
                double displayWireY = GetDisplayWireY(wire, result);
                minY = Math.Min(minY, displayWireY - 20);
                maxY = Math.Max(maxY, displayWireY + 20);
            }

            Func<double, double> sy = y => maxY + minY - y;
            StringBuilder sb = new StringBuilder();
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100%\" height=\"100%\" viewBox=\"")
                .Append(F(minX)).Append(" ").Append(F(sy(maxY))).Append(" ").Append(F(Math.Max(1, maxX - minX))).Append(" ").Append(F(Math.Max(1, maxY - minY))).Append("\" preserveAspectRatio=\"xMidYMid meet\">");
            sb.Append("<rect x=\"").Append(F(minX)).Append("\" y=\"").Append(F(sy(maxY))).Append("\" width=\"").Append(F(maxX - minX)).Append("\" height=\"").Append(F(maxY - minY)).Append("\" fill=\"white\"/>");
            sb.Append("<rect x=\"").Append(F(request.UsableMinX)).Append("\" y=\"").Append(F(sy(request.UsableMaxY))).Append("\" width=\"").Append(F(request.UsableMaxX - request.UsableMinX)).Append("\" height=\"").Append(F(request.UsableMaxY - request.UsableMinY)).Append("\" fill=\"#f0f9ff\" stroke=\"#0284c7\" stroke-dasharray=\"6 4\" vector-effect=\"non-scaling-stroke\"/>");

            foreach (BusWireCandidate wire in result.WireCandidates)
            {
                bool selected = result.SelectedBusGroup != null && result.SelectedBusGroup.Wires.Any(w => w.Id == wire.Id);
                double displayWireY = GetDisplayWireY(wire, result);
                sb.Append("<line x1=\"").Append(F(wire.X1)).Append("\" y1=\"").Append(F(sy(displayWireY))).Append("\" x2=\"").Append(F(wire.X2)).Append("\" y2=\"").Append(F(sy(displayWireY))).Append("\" stroke=\"").Append(selected ? "#dc2626" : "#64748b").Append("\" stroke-width=\"").Append(selected ? "2.4" : "1.2").Append("\" vector-effect=\"non-scaling-stroke\"/>");
                sb.Append("<text x=\"").Append(F(wire.X1 + 4)).Append("\" y=\"").Append(F(sy(displayWireY) - 3)).Append("\" font-size=\"8\" fill=\"#991b1b\">").Append(Xml(string.IsNullOrWhiteSpace(wire.GuessedPhase) ? wire.Id : wire.GuessedPhase)).Append("</text>");
            }

            sb.Append("<rect x=\"").Append(F(request.CurrentPlacementX)).Append("\" y=\"").Append(F(sy(request.CurrentPlacementY + request.MacroHeight))).Append("\" width=\"").Append(F(request.MacroWidth)).Append("\" height=\"").Append(F(request.MacroHeight)).Append("\" fill=\"rgba(37,99,235,0.12)\" stroke=\"#2563eb\" stroke-width=\"1.5\" vector-effect=\"non-scaling-stroke\"/>");
            string suggestionStroke = result.PlacementSuggestionReliable ? "#16a34a" : "#f59e0b";
            sb.Append("<rect x=\"").Append(F(result.SuggestedX)).Append("\" y=\"").Append(F(sy(result.SuggestedY + request.MacroHeight))).Append("\" width=\"").Append(F(request.MacroWidth)).Append("\" height=\"").Append(F(request.MacroHeight)).Append("\" fill=\"none\" stroke=\"").Append(suggestionStroke).Append("\" stroke-width=\"2\" stroke-dasharray=\"4 3\" vector-effect=\"non-scaling-stroke\"/>");
            foreach (MacroConnectionAnchor anchor in result.MacroAnchors)
            {
                double drawDeltaX = result.PlacementSuggestionReliable ? result.DeltaX : 0;
                double drawDeltaY = result.PlacementSuggestionReliable ? result.DeltaY : 0;
                string anchorFill = result.HasReliableMacroAnchors ? "#16a34a" : "#f59e0b";
                string anchorText = result.HasReliableMacroAnchors ? "#166534" : "#92400e";
                sb.Append("<circle cx=\"").Append(F(anchor.X + drawDeltaX)).Append("\" cy=\"").Append(F(sy(anchor.Y + drawDeltaY))).Append("\" r=\"3\" fill=\"").Append(anchorFill).Append("\" stroke=\"white\" vector-effect=\"non-scaling-stroke\"/>");
                sb.Append("<text x=\"").Append(F(anchor.X + drawDeltaX + 4)).Append("\" y=\"").Append(F(sy(anchor.Y + drawDeltaY) + 3)).Append("\" font-size=\"8\" fill=\"").Append(anchorText).Append("\">").Append(Xml(anchor.Phase)).Append("</text>");
            }
            string reliabilityText = result.PlacementSuggestionReliable ? "placement suggestion reliable" : "placement suggestion disabled until real macro anchors are detected";
            sb.Append("<text x=\"").Append(F(minX + 10)).Append("\" y=\"").Append(F(sy(maxY) + 16)).Append("\" font-size=\"10\" fill=\"#334155\">Geometric alignment candidate - Electrical connection must be validated in SWE - confidence ").Append(F(result.Confidence)).Append(" - ").Append(Xml(reliabilityText)).Append("</text>");
            sb.Append("</svg>");
            return sb.ToString();
        }

        private static DxfBusParseResult ParseDxf(string dxfPath)
        {
            DxfBusParseResult result = new DxfBusParseResult();
            string[] lines = File.ReadAllLines(dxfPath);
            string section = string.Empty;
            string entityType = string.Empty;
            List<DxfPair> pairs = null;
            DxfBlockDefinition currentBlock = null;

            Action finalizeEntity = () =>
            {
                if (string.IsNullOrWhiteSpace(entityType))
                {
                    return;
                }

                string normalized = Safe(entityType).ToUpperInvariant();
                if (string.Equals(section, "BLOCKS", StringComparison.OrdinalIgnoreCase))
                {
                    if (normalized == "BLOCK")
                    {
                        string blockName = ReadString(pairs, "2");
                        if (!string.IsNullOrWhiteSpace(blockName))
                        {
                            currentBlock = new DxfBlockDefinition
                            {
                                Name = blockName,
                                BaseX = ReadDouble(pairs, "10"),
                                BaseY = ReadDouble(pairs, "20")
                            };
                            result.Blocks[blockName] = currentBlock;
                        }
                    }
                    else if (normalized == "ENDBLK")
                    {
                        currentBlock = null;
                    }
                    else
                    {
                        CountEntityType(result, normalized);
                        if (currentBlock != null)
                        {
                            currentBlock.Entities.Add(new DxfEntity
                            {
                                Type = normalized,
                                Pairs = pairs == null ? new List<DxfPair>() : new List<DxfPair>(pairs)
                            });
                        }
                    }
                }
                else if (string.Equals(section, "ENTITIES", StringComparison.OrdinalIgnoreCase))
                {
                    CountEntityType(result, normalized);
                    AddEntity(result, normalized, pairs, DxfTransform.Identity(), false, 0);
                }
            };

            for (int i = 0; i < lines.Length - 1; i += 2)
            {
                string code = lines[i].Trim();
                string value = lines[i + 1].Trim();

                if (code == "0")
                {
                    finalizeEntity();
                    entityType = string.Empty;
                    pairs = null;

                    if (string.Equals(value, "SECTION", StringComparison.OrdinalIgnoreCase))
                    {
                        section = ReadSectionName(lines, i + 2);
                        continue;
                    }

                    if (string.Equals(value, "ENDSEC", StringComparison.OrdinalIgnoreCase))
                    {
                        section = string.Empty;
                        currentBlock = null;
                        continue;
                    }

                    if (string.Equals(section, "BLOCKS", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(section, "ENTITIES", StringComparison.OrdinalIgnoreCase))
                    {
                        entityType = value;
                        pairs = new List<DxfPair>();
                    }

                    continue;
                }

                if (pairs != null)
                {
                    pairs.Add(new DxfPair { Code = code, Value = value });
                }
            }

            finalizeEntity();
            return result;
        }

        private static void AddEntity(DxfBusParseResult result, string type, List<DxfPair> pairs, DxfTransform transform, bool countEntityType, int depth)
        {
            string normalized = Safe(type).ToUpperInvariant();
            if (countEntityType)
            {
                CountEntityType(result, normalized);
            }

            if (normalized == "LINE")
            {
                DxfPoint p1 = transform.Transform(ReadDouble(pairs, "10"), ReadDouble(pairs, "20"));
                DxfPoint p2 = transform.Transform(ReadDouble(pairs, "11"), ReadDouble(pairs, "21"));
                result.LineSegments.Add(new DxfLineSegment
                {
                    X1 = p1.X,
                    Y1 = p1.Y,
                    X2 = p2.X,
                    Y2 = p2.Y,
                    Layer = ReadString(pairs, "8"),
                    Color = ReadString(pairs, "62"),
                    LineType = ReadString(pairs, "6")
                });
            }
            else if (normalized == "LWPOLYLINE" || normalized == "POLYLINE")
            {
                List<DxfPoint> points = ReadPolylinePoints(pairs).Select(p => transform.Transform(p.X, p.Y)).ToList();
                for (int i = 0; i < points.Count - 1; i++)
                {
                    result.LineSegments.Add(new DxfLineSegment
                    {
                        X1 = points[i].X,
                        Y1 = points[i].Y,
                        X2 = points[i + 1].X,
                        Y2 = points[i + 1].Y,
                        Layer = ReadString(pairs, "8"),
                        Color = ReadString(pairs, "62"),
                        LineType = ReadString(pairs, "6")
                    });
                }
            }
            else if (normalized == "TEXT" || normalized == "ATTRIB" || normalized == "ATTDEF" || normalized == "MTEXT")
            {
                DxfPoint p = transform.Transform(ReadDouble(pairs, "10"), ReadDouble(pairs, "20"));
                result.Texts.Add(new DxfText
                {
                    X = p.X,
                    Y = p.Y,
                    Text = ReadString(pairs, "1")
                });
            }
            else if (normalized == "INSERT")
            {
                ExpandInsert(result, pairs, transform, depth);
            }
        }

        private static void ExpandInsert(DxfBusParseResult result, List<DxfPair> pairs, DxfTransform parentTransform, int depth)
        {
            if (depth >= 6)
            {
                result.Warnings.Add("DXF INSERT expansion depth limit reached.");
                return;
            }

            string blockName = ReadString(pairs, "2");
            if (string.IsNullOrWhiteSpace(blockName))
            {
                return;
            }

            DxfBlockDefinition block;
            if (!result.Blocks.TryGetValue(blockName, out block) || block == null)
            {
                result.Warnings.Add("DXF INSERT block definition not found: " + blockName);
                return;
            }

            DxfTransform childTransform = CreateInsertTransform(parentTransform, pairs, block);
            foreach (DxfEntity entity in block.Entities)
            {
                AddEntity(result, entity.Type, entity.Pairs, childTransform, false, depth + 1);
            }
        }

        private static DxfTransform CreateInsertTransform(DxfTransform parentTransform, List<DxfPair> pairs, DxfBlockDefinition block)
        {
            double insertX = ReadDouble(pairs, "10");
            double insertY = ReadDouble(pairs, "20");
            double scaleX = ReadOptionalDouble(pairs, "41", 1.0);
            double scaleY = ReadOptionalDouble(pairs, "42", scaleX == 0 ? 1.0 : scaleX);
            double rotationDegrees = ReadOptionalDouble(pairs, "50", 0.0);
            DxfPoint origin = parentTransform.Transform(insertX, insertY);

            return new DxfTransform
            {
                InsertX = origin.X,
                InsertY = origin.Y,
                ScaleX = parentTransform.ScaleX * (scaleX == 0 ? 1.0 : scaleX),
                ScaleY = parentTransform.ScaleY * (scaleY == 0 ? 1.0 : scaleY),
                RotationRadians = parentTransform.RotationRadians + rotationDegrees * Math.PI / 180.0,
                BaseX = block.BaseX,
                BaseY = block.BaseY
            };
        }

        private static void CountEntityType(DxfBusParseResult result, string normalized)
        {
            normalized = Safe(normalized).ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            if (!result.EntityTypes.ContainsKey(normalized))
            {
                result.EntityTypes[normalized] = 0;
            }

            result.EntityTypes[normalized]++;
        }

        private static string FindNearbyText(List<DxfText> texts, double xMin, double xMax, double y)
        {
            DxfText text = (texts ?? new List<DxfText>())
                .Where(t => t.X >= xMin - 20 && t.X <= xMax + 20 && Math.Abs(t.Y - y) <= 12)
                .OrderBy(t => Math.Abs(t.Y - y))
                .FirstOrDefault();
            return text == null ? string.Empty : text.Text;
        }

        private static string GuessPhase(string text)
        {
            string value = Safe(text).ToUpperInvariant();
            if (value == "R" || value.Contains("L1") || value.Contains("PHASE_R")) return "R";
            if (value == "S" || value.Contains("L2") || value.Contains("PHASE_S")) return "S";
            if (value == "T" || value.Contains("L3") || value.Contains("PHASE_T")) return "T";
            return string.Empty;
        }

        private static string ReadSectionName(string[] lines, int start)
        {
            for (int i = start; i < lines.Length - 1; i += 2)
            {
                if (lines[i].Trim() == "0") return string.Empty;
                if (lines[i].Trim() == "2") return lines[i + 1].Trim();
            }
            return string.Empty;
        }

        private static List<DxfPoint> ReadPolylinePoints(List<DxfPair> pairs)
        {
            List<DxfPoint> points = new List<DxfPoint>();
            double? x = null;
            foreach (DxfPair pair in pairs ?? new List<DxfPair>())
            {
                if (pair.Code == "10") x = ParseDouble(pair.Value);
                else if (pair.Code == "20" && x.HasValue)
                {
                    points.Add(new DxfPoint { X = x.Value, Y = ParseDouble(pair.Value) });
                    x = null;
                }
            }
            return points;
        }

        private static double ReadDouble(List<DxfPair> pairs, string code)
        {
            DxfPair pair = (pairs ?? new List<DxfPair>()).FirstOrDefault(p => p.Code == code);
            return pair == null ? 0 : ParseDouble(pair.Value);
        }

        private static double ReadOptionalDouble(List<DxfPair> pairs, string code, double fallback)
        {
            DxfPair pair = (pairs ?? new List<DxfPair>()).FirstOrDefault(p => p.Code == code);
            if (pair == null)
            {
                return fallback;
            }

            double parsed;
            return double.TryParse(pair.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        private static string ReadString(List<DxfPair> pairs, string code)
        {
            DxfPair pair = (pairs ?? new List<DxfPair>()).FirstOrDefault(p => p.Code == code);
            return pair == null ? string.Empty : Safe(pair.Value);
        }

        private static double ParseDouble(string value)
        {
            double parsed;
            return double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed) ? parsed : 0;
        }

        private static string BuildSvgDataUrl(string svg)
        {
            return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg ?? string.Empty));
        }

        private static string GetCacheFolder(string name)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API", name);
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static void WriteLog(BusWireAlignmentRequest request, BusWireAlignmentResult result, string odaPath, int totalLineEntities)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "bus-wire-alignment.log");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----");
                sb.AppendLine("macroId=" + request.MacroId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("macroName=" + request.MacroName);
                sb.AppendLine("pageId=" + request.PageId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("pageName=" + request.PageName);
                sb.AppendLine("pageTag=" + request.PageTag);
                sb.AppendLine("pageDwgPath=" + result.PageDwgPath);
                sb.AppendLine("pageDrawingPathSource=" + result.PageDrawingPathSource);
                sb.AppendLine("pageDrawingPathWarnings=" + string.Join(" | ", result.PageDrawingPathWarnings));
                sb.AppendLine("pageDwgResolved=" + result.PageDwgResolved.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("odaPath=" + odaPath);
                sb.AppendLine("dxfPath=" + result.DxfPath);
                sb.AppendLine("dxfExists=" + result.DxfExists.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("dxfFileSize=" + result.DxfFileSize.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("totalEntities=" + result.TotalEntities.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("entityTypeSummary=" + result.EntityTypeSummary);
                sb.AppendLine("totalLineSegments=" + result.TotalLineSegments.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("totalLineEntities=" + totalLineEntities.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("horizontalRawSegmentCount=" + result.HorizontalRawSegmentCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("horizontalYGroupCount=" + result.HorizontalYGroupCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("rejectedHorizontalSegmentCount=" + result.RejectedHorizontalSegmentCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("horizontalCandidatesCount=" + result.WireCandidates.Count.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("busGroupCount=" + result.BusGroups.Count.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("selectedGroup=" + (result.SelectedBusGroup == null ? string.Empty : result.SelectedBusGroup.Id));
                sb.AppendLine("detectedPhases=" + string.Join(",", result.SelectedBusGroup == null ? new List<string>() : result.SelectedBusGroup.PhasesDetected));
                sb.AppendLine("macroAnchors=" + string.Join(" | ", result.MacroAnchors.Select(a => a.Phase + ":" + F(a.X) + "," + F(a.Y) + ":" + a.Source)));
                sb.AppendLine("macroAnchorSource=" + result.MacroAnchorSource);
                sb.AppendLine("macroDxfPath=" + result.MacroDxfPath);
                sb.AppendLine("macroAnchorCandidateCount=" + result.MacroAnchorCandidateCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("hasReliableMacroAnchors=" + result.HasReliableMacroAnchors.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("placementSuggestionReliable=" + result.PlacementSuggestionReliable.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("pageDxfCoordinateMode=" + result.PageDxfCoordinateMode);
                sb.AppendLine("pageDxfMinY=" + F(result.PageDxfMinY));
                sb.AppendLine("pageDxfMaxY=" + F(result.PageDxfMaxY));
                sb.AppendLine("busSource=" + result.BusSource);
                sb.AppendLine("sqlBusAuditSuccess=" + result.SqlBusAuditSuccess.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sqlBusDatabaseName=" + result.SqlBusDatabaseName);
                sb.AppendLine("sqlBusProjectId=" + result.SqlBusProjectId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sqlBusPageFileId=" + result.SqlBusPageFileId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sqlBusPageFileIdSource=" + result.SqlBusPageFileIdSource);
                sb.AppendLine("sqlBusSegmentCount=" + result.SqlBusSegmentCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("sqlBusPhaseSummary=" + result.SqlBusPhaseSummary);
                sb.AppendLine("pageDxfYTransformBase=" + F(result.PageDxfYTransformBase));
                sb.AppendLine("busPhasesUsed=" + string.Join(",", result.BusPhasesUsed ?? new List<string>()));
                sb.AppendLine("busPhasesIgnored=" + string.Join(",", result.BusPhasesIgnored ?? new List<string>()));
                sb.AppendLine("busWireCountUsed=" + result.BusWireCountUsed.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("busWireCountIgnored=" + result.BusWireCountIgnored.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("suggestedX=" + F(result.SuggestedX));
                sb.AppendLine("suggestedY=" + F(result.SuggestedY));
                sb.AppendLine("placementDeltaYSummary=" + result.PlacementDeltaYSummary);
                sb.AppendLine("placementDeltaYSpread=" + F(result.PlacementDeltaYSpread));
                sb.AppendLine("placementDeltaYTolerance=" + F(result.PlacementDeltaYTolerance));
                sb.AppendLine("placementDeltaYConsistent=" + result.PlacementDeltaYConsistent.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("confidence=" + F(result.Confidence));
                sb.AppendLine("warnings=" + string.Join(" | ", result.Warnings));
                sb.AppendLine("elapsedMs=" + result.ElapsedMs.ToString(CultureInfo.InvariantCulture));
                File.AppendAllText(path, sb.ToString());
            }
            catch
            {
            }
        }

        private static string BuildEntityTypeSummary(Dictionary<string, int> entityTypes)
        {
            if (entityTypes == null || entityTypes.Count == 0)
            {
                return string.Empty;
            }

            return string.Join(", ", entityTypes
                .OrderByDescending(pair => pair.Value)
                .ThenBy(pair => pair.Key)
                .Take(24)
                .Select(pair => pair.Key + ":" + pair.Value.ToString(CultureInfo.InvariantCulture)));
        }

        private static double RoundToBucket(double value, double bucket)
        {
            if (bucket <= 0)
            {
                return value;
            }

            return Math.Round(value / bucket, MidpointRounding.AwayFromZero) * bucket;
        }

        private static string MostCommon(IEnumerable<string> values)
        {
            return (values ?? new List<string>())
                .Select(Safe)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .GroupBy(v => v, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key)
                .Select(g => g.Key)
                .FirstOrDefault() ?? string.Empty;
        }

        private static string Safe(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string ShortError(Exception ex)
        {
            return ex == null ? string.Empty : ex.GetType().Name + ": " + ex.Message;
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Xml(string value)
        {
            return Safe(value).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private class AnchorWirePair
        {
            public MacroConnectionAnchor Anchor { get; set; }
            public BusWireCandidate Wire { get; set; }
            public string Phase { get; set; }
        }

        private class BusPlacementCandidate
        {
            public bool Available { get; set; }
            public bool Fits { get; set; }
            public string CoordinateMode { get; set; }
            public double YTransformBase { get; set; }
            public double SuggestedX { get; set; }
            public double SuggestedY { get; set; }
            public double DeltaX { get; set; }
            public double DeltaY { get; set; }
            public double DeltaYSpread { get; set; }
            public double DeltaYTolerance { get; set; }
            public bool DeltaYConsistent { get; set; }
            public string DeltaYSummary { get; set; }
            public string Warning { get; set; }
        }

        private class DxfBounds
        {
            public double MinX { get; set; }
            public double MinY { get; set; }
            public double MaxX { get; set; }
            public double MaxY { get; set; }
            public double Width { get { return MaxX - MinX; } }
            public double Height { get { return MaxY - MinY; } }
            public bool IsKnown { get; set; }
        }

        private class DxfBusParseResult
        {
            public List<DxfLineSegment> LineSegments { get; set; }
            public List<DxfText> Texts { get; set; }
            public Dictionary<string, int> EntityTypes { get; set; }
            public Dictionary<string, DxfBlockDefinition> Blocks { get; set; }
            public List<string> Warnings { get; set; }

            public DxfBusParseResult()
            {
                LineSegments = new List<DxfLineSegment>();
                Texts = new List<DxfText>();
                EntityTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                Blocks = new Dictionary<string, DxfBlockDefinition>(StringComparer.OrdinalIgnoreCase);
                Warnings = new List<string>();
            }
        }

        private class DxfBlockDefinition
        {
            public string Name { get; set; }
            public double BaseX { get; set; }
            public double BaseY { get; set; }
            public List<DxfEntity> Entities { get; set; }

            public DxfBlockDefinition()
            {
                Entities = new List<DxfEntity>();
            }
        }

        private class DxfEntity
        {
            public string Type { get; set; }
            public List<DxfPair> Pairs { get; set; }
        }

        private class DxfLineSegment
        {
            public double X1 { get; set; }
            public double Y1 { get; set; }
            public double X2 { get; set; }
            public double Y2 { get; set; }
            public string Layer { get; set; }
            public string Color { get; set; }
            public string LineType { get; set; }
        }

        private class DxfText
        {
            public double X { get; set; }
            public double Y { get; set; }
            public string Text { get; set; }
        }

        private class DxfPair
        {
            public string Code { get; set; }
            public string Value { get; set; }
        }

        private class DxfPoint
        {
            public double X { get; set; }
            public double Y { get; set; }
        }

        private class DxfTransform
        {
            public double InsertX { get; set; }
            public double InsertY { get; set; }
            public double ScaleX { get; set; }
            public double ScaleY { get; set; }
            public double RotationRadians { get; set; }
            public double BaseX { get; set; }
            public double BaseY { get; set; }

            public static DxfTransform Identity()
            {
                return new DxfTransform
                {
                    InsertX = 0,
                    InsertY = 0,
                    ScaleX = 1,
                    ScaleY = 1,
                    RotationRadians = 0,
                    BaseX = 0,
                    BaseY = 0
                };
            }

            public DxfPoint Transform(double x, double y)
            {
                double localX = (x - BaseX) * ScaleX;
                double localY = (y - BaseY) * ScaleY;
                double cos = Math.Cos(RotationRadians);
                double sin = Math.Sin(RotationRadians);
                return new DxfPoint
                {
                    X = InsertX + localX * cos - localY * sin,
                    Y = InsertY + localX * sin + localY * cos
                };
            }
        }
    }
}
