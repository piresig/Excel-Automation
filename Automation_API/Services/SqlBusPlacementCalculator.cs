using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Automation_API.Services
{
    public static class SqlBusPlacementCalculator
    {
        public static SqlBusAlignmentResult Calculate(ProjectRstSqlBusAuditResult audit, MacroGeometryResult geometryResult, double offsetX, double offsetY)
        {
            return Calculate(audit, geometryResult, offsetX, offsetY, 0, null);
        }

        public static SqlBusAlignmentResult Calculate(ProjectRstSqlBusAuditResult audit, MacroGeometryResult geometryResult, double offsetX, double offsetY, int macroId, string macroName)
        {
            SqlBusAlignmentResult result = new SqlBusAlignmentResult
            {
                OffsetX = offsetX,
                OffsetY = offsetY,
                UserOffsetX = offsetX,
                UserOffsetY = offsetY
            };

            if (audit == null || !audit.Success)
            {
                result.Fallback = true;
                result.Message = "SQL R/S/T audit did not succeed.";
                result.Warnings.Add(result.Message);
                return result;
            }

            result.DatabaseName = Safe(audit.DatabaseName);
            result.ProjectId = audit.ProjectId;
            result.PageFileId = audit.PageFileId;
            result.PageFileIdSource = Safe(audit.PageFileIdSource);
            result.PageMark = audit.PageMark;
            result.R = ToPhaseLine("R", audit.Phases);
            result.S = ToPhaseLine("S", audit.Phases);
            result.T = ToPhaseLine("T", audit.Phases);

            if (!result.R.Found || !result.S.Found || !result.T.Found)
            {
                result.Fallback = true;
                result.Message = "SQL bus placement requires complete R/S/T phase lines on the selected page.";
                result.Warnings.Add(result.Message);
                return result;
            }

            List<SqlBusPhaseLine> phases = new List<SqlBusPhaseLine> { result.R, result.S, result.T };
            result.PhaseSpacingRS = Math.Abs(result.R.Y - result.S.Y);
            result.PhaseSpacingST = Math.Abs(result.S.Y - result.T.Y);
            double spacingSpread = Math.Abs(result.PhaseSpacingRS - result.PhaseSpacingST);
            double averageSpacing = (result.PhaseSpacingRS + result.PhaseSpacingST) / 2.0;
            if (averageSpacing <= 0 || spacingSpread > Math.Max(1.0, averageSpacing * 0.30))
            {
                result.Fallback = true;
                result.Message = "SQL bus placement rejected because R/S and S/T spacing is inconsistent.";
                result.Warnings.Add(result.Message);
                return result;
            }

            result.XOverlapMin = phases.Max(p => p.XMin);
            result.XOverlapMax = phases.Min(p => p.XMax);
            result.XOverlapWidth = result.XOverlapMax - result.XOverlapMin;
            if (result.XOverlapWidth < 20.0)
            {
                result.Fallback = true;
                result.Message = "SQL bus placement rejected because R/S/T horizontal ranges do not overlap enough.";
                result.Warnings.Add(result.Message);
                return result;
            }

            double xMaxSpread = phases.Max(p => p.XMax) - phases.Min(p => p.XMax);
            if (xMaxSpread > Math.Max(10.0, result.XOverlapWidth * 0.20))
            {
                result.Warnings.Add("R/S/T XMax values vary significantly; placement is calculated but should be reviewed.");
            }

            ApplyMacroGeometry(result, geometryResult);
            MacroPlacementAnchor macroAnchor = MacroPlacementAnchorResolver.Resolve(geometryResult, macroId, macroName);

            result.PageAnchorX = phases.Average(p => (p.XMin + p.XMax) / 2.0);
            result.PageAnchorY = result.R.Y;
            result.SelectedAnchor = "R";
            result.AnchorRuleName = macroAnchor.AnchorName;
            result.MacroAnchorXRelativeToExportPosition = macroAnchor.AnchorXRelativeToExportPosition;
            result.MacroAnchorYRelativeToExportPosition = macroAnchor.AnchorYRelativeToExportPosition;
            result.MacroRRelativeX = macroAnchor.MacroRRelativeX;
            result.MacroRRelativeY = macroAnchor.MacroRRelativeY;
            result.MacroSRelativeX = macroAnchor.MacroSRelativeX;
            result.MacroSRelativeY = macroAnchor.MacroSRelativeY;
            result.MacroTRelativeX = macroAnchor.MacroTRelativeX;
            result.MacroTRelativeY = macroAnchor.MacroTRelativeY;
            result.DefaultOffsetX = macroAnchor.DefaultOffsetX;
            result.DefaultOffsetY = macroAnchor.DefaultOffsetY;
            result.MacroAnchorSource = macroAnchor.Source;
            result.MacroAnchorDiagnostic = macroAnchor.Diagnostic;
            double finalPositionX;
            double finalPositionY;
            if (macroAnchor.ExportInsertionPointIsR)
            {
                result.RuleName = "HorizontalBusRInsertionPointRule";
                result.ProjectRX = ResolveInsertionPointProjectRX(result, macroAnchor);
                result.ProjectRY = result.R.Y;
                result.ProjectRSource = "layout-preserved-r-column; y-from-sql-r-main-horizontal";
                result.InsertionPointRole = "R endpoint";
                result.AnchorX = result.ProjectRX;
                result.AnchorY = result.ProjectRY;
                ValidateProjectRXRange(result);
                finalPositionX = result.ProjectRX + offsetX;
                finalPositionY = result.ProjectRY + offsetY;
            }
            else if (macroAnchor.HasMacroRstInputEndpoints)
            {
                result.RuleName = "HorizontalBusRConnectionRule + " + macroAnchor.AnchorName;
                result.ProjectRX = ResolveLayoutPreservedProjectRX(result, macroAnchor);
                result.ProjectRY = result.R.Y;
                result.ProjectRSource = "layout-preserved-x-from-previous-sql-column; y-from-sql-r-main-horizontal";
                result.InsertionPointRole = "configured macro R endpoint";
                result.AnchorX = result.ProjectRX;
                result.AnchorY = result.ProjectRY;
                finalPositionX = result.ProjectRX - macroAnchor.MacroRRelativeX + macroAnchor.DefaultOffsetX + offsetX;
                finalPositionY = result.ProjectRY - macroAnchor.MacroRRelativeY + macroAnchor.DefaultOffsetY + offsetY;
            }
            else
            {
                result.RuleName = "HorizontalBusCenterRule + " + macroAnchor.AnchorName;
                result.ProjectRX = result.PageAnchorX;
                result.ProjectRY = result.R.Y;
                result.ProjectRSource = "legacy-page-anchor";
                result.InsertionPointRole = "legacy export position";
                result.AnchorX = result.PageAnchorX;
                result.AnchorY = result.PageAnchorY;
                finalPositionX = result.PageAnchorX - macroAnchor.AnchorXRelativeToExportPosition + macroAnchor.DefaultOffsetX + offsetX;
                finalPositionY = result.PageAnchorY - macroAnchor.AnchorYRelativeToExportPosition + macroAnchor.DefaultOffsetY + offsetY;
            }

            result.FinalPositionX = finalPositionX;
            result.FinalPositionY = finalPositionY;
            result.PositionX = (int)Math.Round(finalPositionX, MidpointRounding.AwayFromZero);
            result.PositionY = (int)Math.Round(finalPositionY, MidpointRounding.AwayFromZero);
            ValidateRstEndpointSpacing(result, macroAnchor);

            result.Success = true;
            result.Message = macroAnchor.ExportInsertionPointIsR
                ? "Position calculated from SQL Server R/S/T bus lines. Macro insertion point is R endpoint; no internal macro anchor compensation is applied."
                : macroAnchor.HasMacroRstInputEndpoints
                ? "Position calculated from SQL Server R/S/T bus lines using R as master connection point; S/T are spacing validation only."
                : "Position calculated from SQL Server R/S/T bus lines using page anchor minus macro anchor plus default macro offset plus manual offset.";
            return result;
        }

        private static double ResolveInsertionPointProjectRX(SqlBusAlignmentResult result, MacroPlacementAnchor macroAnchor)
        {
            double macroTopCenterX = result.MacroWidth > 0 ? result.MacroWidth / 2.0 : 7.5;
            double preservedExportX = result.PageAnchorX - macroTopCenterX;
            return preservedExportX + macroAnchor.ProjectRLayoutOffsetX;
        }

        private static void ValidateProjectRXRange(SqlBusAlignmentResult result)
        {
            if (result.ProjectRX < result.R.XMin || result.ProjectRX > result.R.XMax)
            {
                result.Warnings.Add("ProjectR.X is outside R bus horizontal range. ProjectR.X="
                    + result.ProjectRX.ToString("0.###", CultureInfo.InvariantCulture)
                    + " R.X="
                    + result.R.XMin.ToString("0.###", CultureInfo.InvariantCulture)
                    + "-"
                    + result.R.XMax.ToString("0.###", CultureInfo.InvariantCulture)
                    + ".");
            }
        }

        private static double ResolveLayoutPreservedProjectRX(SqlBusAlignmentResult result, MacroPlacementAnchor macroAnchor)
        {
            double macroTopCenterX = result.MacroWidth > 0 ? result.MacroWidth / 2.0 : macroAnchor.MacroRRelativeX;
            double preservedExportX = result.PageAnchorX - macroTopCenterX;
            return preservedExportX + macroAnchor.MacroRRelativeX;
        }

        private static void ValidateRstEndpointSpacing(SqlBusAlignmentResult result, MacroPlacementAnchor macroAnchor)
        {
            if (!macroAnchor.HasMacroRstInputEndpoints)
            {
                return;
            }

            result.ExpectedRY = result.FinalPositionY + macroAnchor.MacroRRelativeY;
            result.ExpectedSY = result.FinalPositionY + macroAnchor.MacroSRelativeY;
            result.ExpectedTY = result.FinalPositionY + macroAnchor.MacroTRelativeY;
            result.DeltaR = result.R.Y - result.ExpectedRY;
            result.DeltaS = result.S.Y - result.ExpectedSY;
            result.DeltaT = result.T.Y - result.ExpectedTY;

            const double tolerance = 0.5;
            if (Math.Abs(result.DeltaS) > tolerance || Math.Abs(result.DeltaT) > tolerance)
            {
                result.Warnings.Add(
                    "S/T validation differs from macro R/S/T spacing. DeltaS="
                    + result.DeltaS.ToString("0.###", CultureInfo.InvariantCulture)
                    + " DeltaT="
                    + result.DeltaT.ToString("0.###", CultureInfo.InvariantCulture)
                    + ". R remains the master connection point.");
            }
        }

        private static SqlBusPhaseLine ToPhaseLine(string phase, List<ProjectRstSqlPhaseSummary> phases)
        {
            ProjectRstSqlPhaseSummary summary = (phases ?? new List<ProjectRstSqlPhaseSummary>())
                .FirstOrDefault(p => string.Equals(p.Phase, phase, StringComparison.OrdinalIgnoreCase));
            if (summary == null || !summary.HasMainHorizontal)
            {
                return new SqlBusPhaseLine { Name = phase, Found = false };
            }

            return new SqlBusPhaseLine
            {
                Name = phase,
                Y = summary.MainHorizontalY,
                XMin = Math.Min(summary.MainHorizontalXMin, summary.MainHorizontalXMax),
                XMax = Math.Max(summary.MainHorizontalXMin, summary.MainHorizontalXMax),
                Color = Safe(summary.Color),
                Gauge = Safe(summary.SectionOrGauge),
                EquipotentialId = summary.EquipotentialId,
                SegmentCount = summary.SegmentCount,
                Found = true
            };
        }

        private static void ApplyMacroGeometry(SqlBusAlignmentResult result, MacroGeometryResult geometryResult)
        {
            if (geometryResult == null)
            {
                return;
            }

            BoundingBoxInfo box = geometryResult.BoundingBox;
            if (box != null && box.IsKnown)
            {
                result.MacroMinX = box.MinX;
                result.MacroMinY = box.MinY;
                result.MacroMaxX = box.MaxX;
                result.MacroMaxY = box.MaxY;
                result.MacroWidth = box.Width;
                result.MacroHeight = box.Height;
                result.MacroGeometrySource = Safe(box.Source);
                return;
            }

            MacroGeometry geometry = geometryResult.Geometry;
            if (geometry != null)
            {
                result.MacroMinX = geometry.MinX;
                result.MacroMinY = geometry.MinY;
                result.MacroMaxX = geometry.MaxX;
                result.MacroMaxY = geometry.MaxY;
                result.MacroWidth = geometry.Width;
                result.MacroHeight = geometry.Height;
                result.MacroGeometrySource = Safe(geometry.Source);
            }
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }
    }
}
