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
            return Calculate(audit, geometryResult, offsetX, offsetY, 0, null, 1);
        }

        public static SqlBusAlignmentResult Calculate(ProjectRstSqlBusAuditResult audit, MacroGeometryResult geometryResult, double offsetX, double offsetY, int macroId, string macroName)
        {
            return Calculate(audit, geometryResult, offsetX, offsetY, macroId, macroName, 1);
        }

        public static SqlBusAlignmentResult Calculate(ProjectRstSqlBusAuditResult audit, MacroGeometryResult geometryResult, double offsetX, double offsetY, int macroId, string macroName, int quantity)
        {
            return Calculate(audit, geometryResult, offsetX, offsetY, macroId, macroName, quantity, null, 0, null, null);
        }

        public static SqlBusAlignmentResult Calculate(ProjectRstSqlBusAuditResult audit, MacroGeometryResult geometryResult, double offsetX, double offsetY, int macroId, string macroName, int quantity, string quantityOverflowMode, int quantityOverflowTargetPageMark, string quantityOverflowTargetPageTag, string quantityOverflowTargetPageDescription)
        {
            SqlBusAlignmentResult result = new SqlBusAlignmentResult
            {
                OffsetX = offsetX,
                OffsetY = offsetY,
                UserOffsetX = offsetX,
                UserOffsetY = offsetY,
                Quantity = NormalizeQuantity(quantity),
                RequestedQuantityOverflowMode = NormalizeQuantityOverflowMode(quantityOverflowMode),
                QuantityOverflowTargetPageMark = quantityOverflowTargetPageMark,
                QuantityOverflowTargetPageTag = Safe(quantityOverflowTargetPageTag),
                QuantityOverflowTargetPageDescription = Safe(quantityOverflowTargetPageDescription)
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
            result.PageTag = FormatQuantityPageTag(result.PageMark);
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
            ApplyKnownMacroGeometryFallback(result, macroId, macroName);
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
            BuildQuantityPlan(result, macroAnchor);
            ValidateRstEndpointSpacing(result, macroAnchor);

            result.Success = true;
            result.Message = macroAnchor.ExportInsertionPointIsR
                ? "Position calculated from SQL Server R/S/T bus lines. Macro insertion point is R endpoint; no internal macro anchor compensation is applied."
                : macroAnchor.HasMacroRstInputEndpoints
                ? "Position calculated from SQL Server R/S/T bus lines using R as master connection point; S/T are spacing validation only."
                : "Position calculated from SQL Server R/S/T bus lines using page anchor minus macro anchor plus default macro offset plus manual offset.";
            return result;
        }

        private static int NormalizeQuantity(int quantity)
        {
            return quantity <= 0 ? 1 : quantity;
        }

        private static void BuildQuantityPlan(SqlBusAlignmentResult result, MacroPlacementAnchor macroAnchor)
        {
            double preferredSpacingX = ResolveQuantitySpacingX(result, macroAnchor, out string source);
            result.QuantityPreferredSpacingX = preferredSpacingX;
            result.QuantityMinSpacingX = ResolveQuantityMinSpacingX(result, macroAnchor, preferredSpacingX);
            result.QuantitySpacingSource = source;
            result.QuantityOptimizationMode = "compact-center";
            result.QuantityOverflowMode = "current-page-only";
            result.QuantityPagesUsed = 1;
            result.QuantityPlan = new List<SqlBusPlacementInstance>();
            result.QuantityPlanAllInsideRBusRange = true;

            int quantity = NormalizeQuantity(result.Quantity);
            result.Quantity = quantity;

            double busStart = result.XOverlapMin > 0 || result.XOverlapMax > 0 ? result.XOverlapMin : result.R.XMin;
            double busEnd = result.XOverlapMax > 0 || result.XOverlapMin > 0 ? result.XOverlapMax : result.R.XMax;
            if (busEnd <= busStart)
            {
                busStart = result.R.XMin;
                busEnd = result.R.XMax;
            }

            double sideMargin = ResolveQuantitySideMargin(result);
            double availableStart = Math.Max(result.R.XMin, busStart + sideMargin);
            double availableEnd = Math.Min(result.R.XMax, busEnd - sideMargin);
            if (availableEnd <= availableStart)
            {
                availableStart = Math.Max(result.R.XMin, busStart);
                availableEnd = Math.Min(result.R.XMax, busEnd);
            }

            result.QuantityAvailableStartX = availableStart;
            result.QuantityAvailableEndX = availableEnd;

            double availableWidth = Math.Max(0, availableEnd - availableStart);
            double spacingX = ResolveCompactCenterSpacing(quantity, preferredSpacingX, result.QuantityMinSpacingX, availableWidth);
            double groupWidth = quantity <= 1 ? 0 : (quantity - 1) * spacingX;

            if (quantity <= 1 || groupWidth <= availableWidth + 0.0001)
            {
                double firstX = quantity <= 1 ? result.FinalPositionX : ResolveCompactCenterStart(availableStart, availableEnd, groupWidth);
                result.QuantitySpacingX = spacingX;
                result.QuantityGroupStartX = firstX;
                result.QuantityGroupEndX = firstX + groupWidth;
                result.QuantityGroupWidth = groupWidth;
                AddQuantityPageInstances(result, 1, result.PageMark, firstX, spacingX, quantity, 1, quantity, false, result.PageMark, result.PageTag, string.Empty, true);
                return;
            }

            string overflowMode = NormalizeQuantityOverflowMode(result.RequestedQuantityOverflowMode);
            result.QuantityOverflowMode = overflowMode;

            if (string.Equals(overflowMode, "current-page-only", StringComparison.OrdinalIgnoreCase))
            {
                result.QuantitySpacingX = spacingX;
                result.QuantityGroupStartX = ResolveCompactCenterStart(availableStart, availableEnd, groupWidth);
                result.QuantityGroupEndX = result.QuantityGroupStartX + groupWidth;
                result.QuantityGroupWidth = groupWidth;
                result.QuantityPlanAllInsideRBusRange = false;
                result.Warnings.Add("SQL bus quantity exceeds the current R bus horizontal range. Select split-to-next-page or split-to-selected-page to continue on another page.");
                AddQuantityPageInstances(result, 1, result.PageMark, result.QuantityGroupStartX, spacingX, quantity, 1, quantity, false, result.PageMark, result.PageTag, string.Empty, true);
                return;
            }

            int overflowTargetPageMark = ResolveOverflowTargetPageMark(result, overflowMode);
            bool selectedTarget = string.Equals(overflowMode, "split-to-selected-page", StringComparison.OrdinalIgnoreCase);
            if (selectedTarget && overflowTargetPageMark <= 0)
            {
                result.QuantityPlanAllInsideRBusRange = false;
                result.Warnings.Add("SQL bus quantity overflow is configured for a selected page, but no valid target page was provided.");
                return;
            }

            int capacityPerPage = CalculateQuantityCapacityPerPage(availableWidth, result.QuantityMinSpacingX);
            if (capacityPerPage <= 0)
            {
                capacityPerPage = 1;
            }

            result.QuantityOptimizationMode = selectedTarget ? "compact-center-split-selected-page" : "compact-center-split-pages";
            result.QuantityOverflowMode = selectedTarget ? "split-to-selected-page" : "split-to-next-page";
            result.QuantityPlanAllInsideRBusRange = true;
            result.Warnings.Add(selectedTarget
                ? "SQL bus quantity exceeded the current R bus range; remaining instances were split to the selected target page."
                : "SQL bus quantity exceeded the current R bus range; remaining instances were split to the next page(s).");

            int remaining = quantity;
            int globalIndex = 1;
            int pageIndex = 1;
            double firstPageStart = 0;
            double lastPageEnd = 0;
            while (remaining > 0)
            {
                int countOnPage = Math.Min(capacityPerPage, remaining);
                double pageSpacing = ResolveCompactCenterSpacing(countOnPage, preferredSpacingX, result.QuantityMinSpacingX, availableWidth);
                double pageGroupWidth = countOnPage <= 1 ? 0 : (countOnPage - 1) * pageSpacing;
                double pageFirstX = ResolveCompactCenterStart(availableStart, availableEnd, pageGroupWidth);
                int pageMark = ResolveQuantityPlanPageMark(result, overflowMode, overflowTargetPageMark, pageIndex);
                string pageTag = ResolveQuantityPlanPageTag(result, pageMark, pageIndex);
                string pageDescription = ResolveQuantityPlanPageDescription(result, pageMark, pageIndex);
                bool existingPage = ResolveQuantityPlanExistingPage(result, overflowMode, pageIndex);
                AddQuantityPageInstances(result, pageIndex, pageMark, pageFirstX, pageSpacing, countOnPage, globalIndex, quantity, pageIndex > 1, pageMark, pageTag, pageDescription, existingPage);

                if (pageIndex == 1)
                {
                    firstPageStart = pageFirstX;
                }
                lastPageEnd = pageFirstX + pageGroupWidth;
                result.QuantitySpacingX = pageSpacing;
                remaining -= countOnPage;
                globalIndex += countOnPage;
                pageIndex++;
            }

            result.QuantityPagesUsed = pageIndex - 1;
            result.QuantityGroupStartX = firstPageStart;
            result.QuantityGroupEndX = lastPageEnd;
            result.QuantityGroupWidth = groupWidth;
        }

        private static int CalculateQuantityCapacityPerPage(double availableWidth, double minSpacingX)
        {
            if (availableWidth <= 0 || minSpacingX <= 0)
            {
                return 1;
            }

            return Math.Max(1, (int)Math.Floor(availableWidth / minSpacingX) + 1);
        }

        private static double ResolveCompactCenterSpacing(int quantity, double preferredSpacingX, double minSpacingX, double availableWidth)
        {
            if (quantity <= 1)
            {
                return preferredSpacingX;
            }

            double maxBalancedSpacing = Math.Max(preferredSpacingX, preferredSpacingX * 2.5);
            double balancedSpacing = availableWidth > 0 ? availableWidth / (quantity + 1.0) : preferredSpacingX;
            return Math.Max(minSpacingX, Math.Min(maxBalancedSpacing, Math.Max(preferredSpacingX, balancedSpacing)));
        }

        private static double ResolveCompactCenterStart(double availableStart, double availableEnd, double groupWidth)
        {
            double centerX = (availableStart + availableEnd) / 2.0;
            double firstX = centerX - (groupWidth / 2.0);
            return Math.Max(availableStart, Math.Min(firstX, availableEnd - groupWidth));
        }

        private static void AddQuantityPageInstances(SqlBusAlignmentResult result, int pageIndex, int pageMark, double firstX, double spacingX, int countOnPage, int globalStartIndex, int totalQuantity, bool continuationPage, int effectivePageMark, string effectivePageTag, string effectivePageDescription, bool existingPage)
        {
            for (int i = 0; i < countOnPage; i++)
            {
                int index = globalStartIndex + i;
                double x = countOnPage <= 1 ? firstX : firstX + (i * spacingX);
                double y = result.FinalPositionY;
                bool inside = x >= result.R.XMin && x <= result.R.XMax;
                string warning = inside
                    ? string.Empty
                    : "PositionX is outside R bus horizontal range.";
                if (!inside)
                {
                    result.QuantityPlanAllInsideRBusRange = false;
                }

                result.QuantityPlan.Add(new SqlBusPlacementInstance
                {
                    Index = index,
                    PositionX = x,
                    PositionY = y,
                    RoundedPositionX = (int)Math.Round(x, MidpointRounding.AwayFromZero),
                    RoundedPositionY = (int)Math.Round(y, MidpointRounding.AwayFromZero),
                    InsideRBusRange = inside,
                    PageIndex = pageIndex,
                    PageMark = effectivePageMark,
                    PageTag = string.IsNullOrWhiteSpace(effectivePageTag) ? FormatQuantityPageTag(effectivePageMark) : effectivePageTag,
                    PageDescription = effectivePageDescription,
                    ExistingPage = existingPage,
                    Warning = warning
                });
            }

            if (!result.QuantityPlanAllInsideRBusRange)
            {
                result.Warnings.Add("SQL bus placement quantity exceeds R bus horizontal range.");
            }
        }


        private static string NormalizeQuantityOverflowMode(string mode)
        {
            string value = Safe(mode).ToLowerInvariant();
            if (value == "split-to-next-page" || value == "split-to-selected-page" || value == "current-page-only")
            {
                return value;
            }

            return "current-page-only";
        }

        private static int ResolveOverflowTargetPageMark(SqlBusAlignmentResult result, string overflowMode)
        {
            if (string.Equals(overflowMode, "split-to-selected-page", StringComparison.OrdinalIgnoreCase))
            {
                return result.QuantityOverflowTargetPageMark;
            }

            if (result.QuantityOverflowTargetPageMark > result.PageMark)
            {
                return result.QuantityOverflowTargetPageMark;
            }

            return result.PageMark > 0 ? result.PageMark + 1 : 2;
        }

        private static int ResolveQuantityPlanPageMark(SqlBusAlignmentResult result, string overflowMode, int overflowTargetPageMark, int pageIndex)
        {
            if (pageIndex <= 1)
            {
                return result.PageMark;
            }

            int firstContinuation = overflowTargetPageMark > 0 ? overflowTargetPageMark : (result.PageMark > 0 ? result.PageMark + 1 : 2);
            return firstContinuation + (pageIndex - 2);
        }

        private static string ResolveQuantityPlanPageTag(SqlBusAlignmentResult result, int pageMark, int pageIndex)
        {
            if (pageIndex > 1 && !string.IsNullOrWhiteSpace(result.QuantityOverflowTargetPageTag) && pageMark == result.QuantityOverflowTargetPageMark)
            {
                return result.QuantityOverflowTargetPageTag;
            }

            return FormatQuantityPageTag(pageMark);
        }

        private static string ResolveQuantityPlanPageDescription(SqlBusAlignmentResult result, int pageMark, int pageIndex)
        {
            if (pageIndex <= 1)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(result.QuantityOverflowTargetPageDescription) && pageMark == result.QuantityOverflowTargetPageMark)
            {
                return result.QuantityOverflowTargetPageDescription;
            }

            return "SQL bus continuation page " + pageMark.ToString(CultureInfo.InvariantCulture);
        }

        private static bool ResolveQuantityPlanExistingPage(SqlBusAlignmentResult result, string overflowMode, int pageIndex)
        {
            if (pageIndex <= 1)
            {
                return true;
            }

            if (result.QuantityOverflowTargetPageMark > 0 && pageIndex == 2)
            {
                return true;
            }

            return false;
        }

        private static string FormatQuantityPageTag(int pageMark)
        {
            return pageMark <= 0 ? string.Empty : pageMark.ToString("00", CultureInfo.InvariantCulture);
        }

        private static double ResolveQuantitySideMargin(SqlBusAlignmentResult result)
        {
            if (result == null)
            {
                return 10.0;
            }

            if (result.MacroWidth > 0)
            {
                return Math.Max(10.0, result.MacroWidth / 2.0);
            }

            return 10.0;
        }

        private static double ResolveQuantitySpacingX(SqlBusAlignmentResult result, MacroPlacementAnchor macroAnchor, out string source)
        {
            if (macroAnchor != null && macroAnchor.SqlBusQuantitySpacingX > 0)
            {
                source = string.IsNullOrWhiteSpace(macroAnchor.SqlBusQuantitySpacingSource)
                    ? "macro-specific"
                    : macroAnchor.SqlBusQuantitySpacingSource;
                return macroAnchor.SqlBusQuantitySpacingX;
            }

            if (result.MacroWidth > 0)
            {
                source = "macro-width-plus-default-margin";
                return result.MacroWidth + 10.0;
            }

            source = "default-sql-bus-alignment";
            return 25.0;
        }

        private static double ResolveQuantityMinSpacingX(SqlBusAlignmentResult result, MacroPlacementAnchor macroAnchor, double preferredSpacingX)
        {
            double minSpacingX = preferredSpacingX > 0 ? preferredSpacingX : 25.0;

            if (result != null && result.MacroWidth > 0)
            {
                minSpacingX = Math.Max(minSpacingX, result.MacroWidth + 10.0);
            }

            if (macroAnchor != null && macroAnchor.SqlBusQuantitySpacingX > 0)
            {
                minSpacingX = Math.Max(minSpacingX, macroAnchor.SqlBusQuantitySpacingX);
            }

            if (macroAnchor != null && (macroAnchor.MacroId == 54 || Safe(macroAnchor.MacroName).IndexOf("Partida Direta", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                minSpacingX = Math.Max(minSpacingX, 55.0);
            }

            return minSpacingX;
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

        private static void ApplyKnownMacroGeometryFallback(SqlBusAlignmentResult result, int macroId, string macroName)
        {
            if (result == null || result.MacroWidth > 0 || result.MacroHeight > 0)
            {
                return;
            }

            if (macroId == 54 || (!string.IsNullOrWhiteSpace(macroName) && macroName.IndexOf("Partida Direta", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                result.MacroMinX = 230;
                result.MacroMinY = 75;
                result.MacroMaxX = 245;
                result.MacroMaxY = 270;
                result.MacroWidth = 15;
                result.MacroHeight = 195;
                result.MacroGeometrySource = "known-macro-fallback:MacroId=54:Partida Direta";
                result.Warnings.Add("Macro geometry was recovered from the known Partida Direta fallback because runtime geometry was unavailable.");
            }
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }
    }
}
