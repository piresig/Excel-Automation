using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Automation_API.Services
{
    public class SelectedPlacementPlanValidationResult
    {
        public bool IsValid { get; set; }
        public string Message { get; set; }

        public SelectedPlacementPlanValidationResult()
        {
            Message = string.Empty;
        }
    }

    public class SelectedPlacementPlanValidator
    {
        public SelectedPlacementPlanValidationResult Validate(string overflowHandlingMode, IList<SelectedPlacementPlanItem> items, int expectedQuantity)
        {
            string mode = string.IsNullOrWhiteSpace(overflowHandlingMode) ? "current" : overflowHandlingMode.Trim();
            if (!RequiresSelectedPlan(mode))
            {
                return Valid();
            }

            int quantity = expectedQuantity <= 0 ? 1 : expectedQuantity;
            if (items == null || items.Count != quantity)
            {
                return Invalid("Selected placement plan is invalid: expected " + quantity.ToString(CultureInfo.InvariantCulture) + " item(s), received " + (items == null ? 0 : items.Count).ToString(CultureInfo.InvariantCulture) + ".");
            }

            HashSet<int> pages = new HashSet<int>();
            HashSet<int> indexes = new HashSet<int>();
            for (int i = 0; i < items.Count; i++)
            {
                SelectedPlacementPlanItem item = items[i];
                if (item == null)
                {
                    return Invalid("Selected placement plan is invalid: item " + (i + 1).ToString(CultureInfo.InvariantCulture) + " is empty.");
                }

                int index = item.QuantityIndex > 0 ? item.QuantityIndex : item.Index;
                int page = item.PageNumber > 0 ? item.PageNumber : item.PageId;
                if (index <= 0 || index > quantity || !indexes.Add(index))
                {
                    return Invalid("Selected placement plan is invalid: item " + (i + 1).ToString(CultureInfo.InvariantCulture) + " has an invalid or duplicated index.");
                }

                if (page <= 0)
                {
                    return Invalid("Selected placement plan is invalid: item " + index.ToString(CultureInfo.InvariantCulture) + " has no valid page.");
                }

                pages.Add(page);
                if (!IsFinite(item.X) || !IsFinite(item.Y))
                {
                    return Invalid("Selected placement plan is invalid: item " + index.ToString(CultureInfo.InvariantCulture) + " has invalid X/Y coordinates.");
                }

                if (!IsFinite(item.Width) || !IsFinite(item.Height) || item.Width <= 0 || item.Height <= 0)
                {
                    return Invalid("Selected placement plan is invalid: item " + index.ToString(CultureInfo.InvariantCulture) + " has invalid width/height.");
                }

                if (string.IsNullOrWhiteSpace(item.PlacementMode))
                {
                    return Invalid("Selected placement plan is invalid: item " + index.ToString(CultureInfo.InvariantCulture) + " has no placementMode.");
                }
            }

            if (string.Equals(mode, "fit-current-page-adjusted", StringComparison.OrdinalIgnoreCase) && pages.Count != 1)
            {
                return Invalid("Selected placement plan is invalid: adjusted fit mode must use exactly one page.");
            }

            return Valid();
        }

        public static bool RequiresSelectedPlan(string overflowHandlingMode)
        {
            return string.Equals(overflowHandlingMode, "split-pages", StringComparison.OrdinalIgnoreCase)
                || string.Equals(overflowHandlingMode, "fit-current-page-adjusted", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static SelectedPlacementPlanValidationResult Valid()
        {
            return new SelectedPlacementPlanValidationResult { IsValid = true };
        }

        private static SelectedPlacementPlanValidationResult Invalid(string message)
        {
            return new SelectedPlacementPlanValidationResult { IsValid = false, Message = message };
        }
    }
}
