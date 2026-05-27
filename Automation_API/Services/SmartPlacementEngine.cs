using Automation_API.Domain;
using System;

namespace Automation_API.Services
{
    public class SmartPlacementEngine
    {
        private const double MinimumHorizontalGapX = 10.0;

        public MacroPlacement CenterSingle(MacroGeometry geometry, PageLayoutProfile page, int pageMark)
        {
            MacroPlacement placement = CreateBasePlacement(geometry, page, pageMark, "center-single");
            if (!IsValid(geometry, page))
            {
                placement.Message = "Geometria ou area util invalida.";
                return placement;
            }

            placement.PositionX = page.CenterX - geometry.CenterX;
            placement.PositionY = page.CenterY - geometry.CenterY;
            placement.Columns = 1;
            placement.Rows = 1;
            placement.PerPage = CanFitOne(geometry, page) ? 1 : 0;
            placement.Message = placement.PerPage == 1
                ? "Macro centralizada na area util da pagina."
                : "A macro e maior que a area util da pagina.";
            return placement;
        }

        public PlacementPlan Plan(MacroGeometryInput macroGeometry, UsableArea usableArea, int requestedQuantity)
        {
            PlacementPlan plan = new PlacementPlan
            {
                RequestedQuantity = Math.Max(0, requestedQuantity),
                UsableArea = usableArea,
                Strategy = requestedQuantity <= 1 ? "center-single" : "horizontal-single-row"
            };

            if (macroGeometry == null || macroGeometry.BoundingBox == null || !macroGeometry.BoundingBox.IsKnown || usableArea == null || usableArea.Width <= 0 || usableArea.Height <= 0 || requestedQuantity <= 0)
            {
                plan.Status = "NO_FIT";
                plan.RemainingQuantity = Math.Max(0, requestedQuantity);
                plan.Warnings.Add("Invalid macro geometry, usable area, or quantity.");
                return plan;
            }

            BoundingBoxInfo box = macroGeometry.BoundingBox;
            OffsetFromInsertionInfo offset = EnsureOffset(macroGeometry);
            double macroWidth = box.Width;
            double macroHeight = box.Height;
            plan.MacroWidth = macroWidth;
            plan.MacroHeight = macroHeight;

            if (macroWidth <= 0 || macroHeight <= 0)
            {
                plan.Status = "NO_FIT";
                plan.RemainingQuantity = requestedQuantity;
                plan.Warnings.Add("Macro bounding box has invalid width or height.");
                return plan;
            }

            if (requestedQuantity == 1)
            {
                AddItem(plan, usableArea, offset, macroWidth, macroHeight, 0, 0, 0, (usableArea.Width - macroWidth) / 2.0, (usableArea.Height - macroHeight) / 2.0);
                plan.Columns = 1;
                plan.Rows = 1;
                plan.GapX = (usableArea.Width - macroWidth) / 2.0;
                plan.GapY = (usableArea.Height - macroHeight) / 2.0;
                plan.FittedQuantity = plan.Items.Count;
                plan.MaxFitOnCurrentPage = CanFit(macroWidth, macroHeight, usableArea) ? 1 : 0;
                plan.Status = plan.MaxFitOnCurrentPage == 1 ? "FULL_FIT" : "NO_FIT";
                plan.RemainingQuantity = plan.Status == "FULL_FIT" ? 0 : 1;
                if (plan.Status == "NO_FIT")
                {
                    plan.Warnings.Add("Macro is larger than the usable area; centered insertion may exceed page limits.");
                }
                return plan;
            }

            return PlanHorizontalRow(plan, usableArea, offset, macroWidth, macroHeight, requestedQuantity);
        }

        private static PlacementPlan PlanHorizontalRow(PlacementPlan plan, UsableArea usableArea, OffsetFromInsertionInfo offset, double macroWidth, double macroHeight, int requestedQuantity)
        {
            plan.Strategy = "horizontal-single-row";
            plan.Rows = 1;

            if (macroHeight > usableArea.Height)
            {
                plan.Status = "NO_FIT";
                plan.RemainingQuantity = requestedQuantity;
                plan.MaxFitOnCurrentPage = 0;
                plan.Warnings.Add("Macro height is larger than the usable area height.");
                return plan;
            }

            int maxFit = FindMaxHorizontalFit(macroWidth, macroHeight, usableArea, requestedQuantity);
            plan.MaxFitOnCurrentPage = maxFit;
            if (maxFit <= 0)
            {
                plan.Status = "NO_FIT";
                plan.RemainingQuantity = requestedQuantity;
                plan.Warnings.Add("No macro copy fits horizontally in the selected usable area.");
                return plan;
            }

            int quantityToPlace;
            if (maxFit < requestedQuantity)
            {
                plan.Status = "PARTIAL_FIT";
                quantityToPlace = maxFit;
                plan.Warnings.Add("Only " + maxFit + " macros fit horizontally on the selected page.");
            }
            else
            {
                plan.Status = "FULL_FIT";
                quantityToPlace = requestedQuantity;
            }

            plan.Columns = quantityToPlace;
            plan.GapX = quantityToPlace <= 1 ? 0 : MinimumHorizontalGapX;
            plan.GapY = (usableArea.Height - macroHeight) / 2.0;
            double contentWidth = quantityToPlace * macroWidth + Math.Max(0, quantityToPlace - 1) * plan.GapX;
            double startXOffset = (usableArea.Width - contentWidth) / 2.0;

            for (int index = 0; index < quantityToPlace; index++)
            {
                double cellMinX = usableArea.MinX + startXOffset + index * (macroWidth + plan.GapX);
                double cellMinY = usableArea.MinY + plan.GapY;
                AddItemAtMin(plan, offset, macroWidth, macroHeight, index, 0, index, cellMinX, cellMinY);
            }

            plan.FittedQuantity = plan.Items.Count;
            plan.RemainingQuantity = Math.Max(0, requestedQuantity - plan.FittedQuantity);
            return plan;
        }

        public SmartPlacementPlan PlanReplication(MacroGeometry geometry, PageLayoutProfile page, int pageMark, int requestedQuantity)
        {
            PlacementPlan newPlan = Plan(ToInput(geometry), ToArea(page), requestedQuantity);
            newPlan.PageMark = pageMark <= 0 ? 1 : pageMark;
            foreach (PlacementItem item in newPlan.Items)
            {
                MacroPlacement placement = CreateBasePlacement(geometry, page, newPlan.PageMark, newPlan.Strategy);
                placement.PositionX = item.InsertX;
                placement.PositionY = item.InsertY;
                placement.Columns = newPlan.Columns;
                placement.Rows = newPlan.Rows;
                placement.PerPage = newPlan.MaxFitOnCurrentPage;
                placement.Message = newPlan.Message;
                newPlan.Placements.Add(placement);
            }

            return newPlan;
        }

        private static void AddItem(PlacementPlan plan, UsableArea area, OffsetFromInsertionInfo offset, double macroWidth, double macroHeight, int index, int row, int col, double gapX, double gapY)
        {
            double cellMinX = area.MinX + gapX + col * (macroWidth + gapX);
            double cellMinY = area.MinY + gapY + row * (macroHeight + gapY);
            AddItemAtMin(plan, offset, macroWidth, macroHeight, index, row, col, cellMinX, cellMinY);
        }

        private static void AddItemAtMin(PlacementPlan plan, OffsetFromInsertionInfo offset, double macroWidth, double macroHeight, int index, int row, int col, double cellMinX, double cellMinY)
        {
            double desiredCenterX = cellMinX + macroWidth / 2.0;
            double desiredCenterY = cellMinY + macroHeight / 2.0;
            double insertX = desiredCenterX - offset.CenterX;
            double insertY = desiredCenterY - offset.CenterY;

            plan.Items.Add(new PlacementItem
            {
                Index = index + 1,
                Row = row,
                Column = col,
                InsertX = insertX,
                InsertY = insertY,
                PredictedMinX = insertX + offset.MinX,
                PredictedMinY = insertY + offset.MinY,
                PredictedMaxX = insertX + offset.MaxX,
                PredictedMaxY = insertY + offset.MaxY
            });
        }

        private static LayoutCandidate FindBestLayout(double macroWidth, double macroHeight, UsableArea area, int quantity)
        {
            LayoutCandidate best = new LayoutCandidate();
            double bestScore = double.MaxValue;
            double targetRatio = area.Width / area.Height;

            for (int cols = 1; cols <= quantity; cols++)
            {
                int rows = (int)Math.Ceiling(quantity / (double)cols);
                double requiredWidth = cols * macroWidth;
                double requiredHeight = rows * macroHeight;
                double remainingX = area.Width - requiredWidth;
                double remainingY = area.Height - requiredHeight;
                if (remainingX < 0 || remainingY < 0)
                {
                    continue;
                }

                double gapX = remainingX / (cols + 1);
                double gapY = remainingY / (rows + 1);
                double layoutRatio = requiredWidth / requiredHeight;
                double ratioPenalty = Math.Abs(Math.Log(layoutRatio / targetRatio));
                double minGap = Math.Min(gapX, gapY);
                double gapPenalty = minGap < Math.Min(macroWidth, macroHeight) * 0.08 ? 4.0 : 0.0;
                double usedArea = requiredWidth * requiredHeight;
                double wastePenalty = Math.Max(0, (area.Width * area.Height - usedArea) / (area.Width * area.Height)) * 0.1;
                double rowsPenalty = rows * 0.01;
                double score = ratioPenalty + gapPenalty + wastePenalty + rowsPenalty;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = new LayoutCandidate
                    {
                        IsValid = true,
                        Quantity = quantity,
                        Columns = cols,
                        Rows = rows,
                        GapX = gapX,
                        GapY = gapY
                    };
                }
            }

            return best;
        }

        private static int FindMaxFittedQuantity(double macroWidth, double macroHeight, UsableArea area, int maxQuantity)
        {
            for (int fitted = maxQuantity; fitted >= 1; fitted--)
            {
                if (FindBestLayout(macroWidth, macroHeight, area, fitted).IsValid)
                {
                    return fitted;
                }
            }

            return 0;
        }

        private static int FindMaxHorizontalFit(double macroWidth, double macroHeight, UsableArea area, int maxQuantity)
        {
            if (macroWidth <= 0 || macroHeight <= 0 || macroHeight > area.Height)
            {
                return 0;
            }

            int fit = (int)Math.Floor((area.Width + MinimumHorizontalGapX) / (macroWidth + MinimumHorizontalGapX));
            return Math.Max(0, Math.Min(maxQuantity, fit));
        }

        private static OffsetFromInsertionInfo EnsureOffset(MacroGeometryInput input)
        {
            if (input.OffsetFromInsertion != null && input.OffsetFromInsertion.IsKnown)
            {
                return input.OffsetFromInsertion;
            }

            BoundingBoxInfo box = input.BoundingBox;
            return new OffsetFromInsertionInfo
            {
                MinX = box.MinX,
                MinY = box.MinY,
                MaxX = box.MaxX,
                MaxY = box.MaxY,
                CenterX = box.MinX + box.Width / 2.0,
                CenterY = box.MinY + box.Height / 2.0,
                IsKnown = false
            };
        }

        private static MacroGeometryInput ToInput(MacroGeometry geometry)
        {
            return new MacroGeometryInput
            {
                BoundingBox = new BoundingBoxInfo
                {
                    MinX = geometry.MinX,
                    MinY = geometry.MinY,
                    MaxX = geometry.MaxX,
                    MaxY = geometry.MaxY,
                    IsKnown = true,
                    Source = geometry.Source
                },
                OffsetFromInsertion = new OffsetFromInsertionInfo
                {
                    MinX = geometry.MinX,
                    MinY = geometry.MinY,
                    MaxX = geometry.MaxX,
                    MaxY = geometry.MaxY,
                    CenterX = geometry.CenterX,
                    CenterY = geometry.CenterY,
                    IsKnown = false
                },
                Source = geometry.Source
            };
        }

        private static UsableArea ToArea(PageLayoutProfile page)
        {
            return new UsableArea
            {
                MinX = page.UsableMinX,
                MinY = page.UsableMinY,
                MaxX = page.UsableMaxX,
                MaxY = page.UsableMaxY,
                Source = "profile"
            };
        }

        private static MacroPlacement CreateBasePlacement(MacroGeometry geometry, PageLayoutProfile page, int pageMark, string strategy)
        {
            double usableWidth = page == null ? 0 : page.EffectiveUsableWidth;
            double usableHeight = page == null ? 0 : page.EffectiveUsableHeight;
            double widthRatio = geometry == null || usableWidth <= 0 ? 0 : geometry.Width / usableWidth;
            double heightRatio = geometry == null || usableHeight <= 0 ? 0 : geometry.Height / usableHeight;

            return new MacroPlacement
            {
                PageMark = pageMark <= 0 ? 1 : pageMark,
                Strategy = strategy,
                LayoutCategory = Classify(widthRatio, heightRatio),
                WidthRatio = widthRatio,
                HeightRatio = heightRatio
            };
        }

        private static bool IsValid(MacroGeometry geometry, PageLayoutProfile page)
        {
            return geometry != null
                && page != null
                && geometry.Width > 0
                && geometry.Height > 0
                && page.EffectiveUsableWidth > 0
                && page.EffectiveUsableHeight > 0;
        }

        private static bool CanFitOne(MacroGeometry geometry, PageLayoutProfile page)
        {
            return geometry.Width <= page.EffectiveUsableWidth && geometry.Height <= page.EffectiveUsableHeight;
        }

        private static bool CanFit(double macroWidth, double macroHeight, UsableArea area)
        {
            return macroWidth <= area.Width && macroHeight <= area.Height;
        }

        private static string Classify(double widthRatio, double heightRatio)
        {
            if (widthRatio >= 0.80 || heightRatio >= 0.75) return "full-page";
            if (widthRatio >= 0.60 || heightRatio >= 0.60) return "large";
            if (widthRatio >= 0.35 || heightRatio >= 0.35) return "medium";
            return "small";
        }

        private class LayoutCandidate
        {
            public bool IsValid { get; set; }
            public int Quantity { get; set; }
            public int Columns { get; set; }
            public int Rows { get; set; }
            public double GapX { get; set; }
            public double GapY { get; set; }
        }
    }
}
