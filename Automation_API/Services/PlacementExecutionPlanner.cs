using Automation_API.Domain;
using System;

namespace Automation_API.Services
{
    public class PlacementExecutionPlanner
    {
        private readonly SmartPlacementEngine engine;

        public PlacementExecutionPlanner()
        {
            engine = new SmartPlacementEngine();
        }

        public PlacementExecutionResult PlanExecution(MacroGeometryInput macroGeometry, UsableArea usableArea, int selectedPageMark, int requestedQuantity, string action)
        {
            PlacementExecutionResult result = new PlacementExecutionResult
            {
                RequestedQuantity = requestedQuantity
            };

            if (string.Equals(action, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                result.Status = "CANCELED";
                result.SkippedQuantity = requestedQuantity;
                return result;
            }

            PlacementPlan firstPlan = engine.Plan(macroGeometry, usableArea, requestedQuantity);
            if (firstPlan.Status == "NO_FIT")
            {
                result.Status = "FAILED";
                result.SkippedQuantity = requestedQuantity;
                result.Warnings.Add("This macro does not fit in the selected page/usable area.");
                result.Warnings.AddRange(firstPlan.Warnings);
                return result;
            }

            if (firstPlan.Status == "FULL_FIT"
                || string.Equals(action, "insert_fit_only", StringComparison.OrdinalIgnoreCase)
                || string.Equals(action, "adjust_to_max_fit", StringComparison.OrdinalIgnoreCase))
            {
                int inserted = firstPlan.Status == "FULL_FIT" ? requestedQuantity : firstPlan.FittedQuantity;
                result.Status = inserted == requestedQuantity ? "SUCCESS" : "PARTIAL_INSERTED";
                result.InsertedQuantity = inserted;
                result.SkippedQuantity = Math.Max(0, requestedQuantity - inserted);
                result.Pages.Add(ToSummary(selectedPageMark, inserted, firstPlan));
                return result;
            }

            if (string.Equals(action, "split_to_next_page", StringComparison.OrdinalIgnoreCase))
            {
                int remaining = requestedQuantity;
                int pageMark = selectedPageMark <= 0 ? 1 : selectedPageMark;
                bool first = true;

                while (remaining > 0)
                {
                    PlacementPlan pagePlan = engine.Plan(macroGeometry, usableArea, remaining);
                    int fitted = pagePlan.Status == "FULL_FIT" ? remaining : pagePlan.FittedQuantity;
                    if (fitted <= 0)
                    {
                        result.Status = result.InsertedQuantity > 0 ? "PARTIAL_INSERTED" : "FAILED";
                        result.SkippedQuantity = remaining;
                        result.Warnings.Add("Page creation or placement stopped because no remaining macro fits.");
                        return result;
                    }

                    result.InsertedQuantity += fitted;
                    result.Pages.Add(ToSummary(pageMark, fitted, pagePlan));
                    remaining -= fitted;
                    if (!first)
                    {
                        result.PagesCreated++;
                    }

                    first = false;
                    pageMark++;
                }

                result.Status = "SUCCESS";
                result.SkippedQuantity = 0;
                if (result.PagesCreated > 0)
                {
                    result.Warnings.Add("Additional pages are represented by new Excel Automation PageMark values; no direct SWE page creation API is implemented in this add-in yet.");
                }

                return result;
            }

            result.Status = "FAILED";
            result.SkippedQuantity = requestedQuantity;
            result.Warnings.Add("Unknown partial-fit action: " + action);
            return result;
        }

        private static PageInsertionSummary ToSummary(int pageMark, int inserted, PlacementPlan plan)
        {
            return new PageInsertionSummary
            {
                PageId = pageMark,
                PageName = "Page " + pageMark.ToString(System.Globalization.CultureInfo.InvariantCulture),
                InsertedQuantity = inserted,
                Rows = plan.Rows,
                Columns = plan.Columns,
                GapX = plan.GapX,
                GapY = plan.GapY
            };
        }
    }
}
