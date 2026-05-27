using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Automation_API.Services
{
    public class MacroLayoutPlanner
    {
        public MacroPlacement Plan(MacroGeometry geometry, PageLayoutProfile page, List<CircuitConfiguration> existing, int desiredPageMark, int copyIndex)
        {
            MacroPlacement placement = new SmartPlacementEngine().CenterSingle(geometry, page, desiredPageMark);
            if (placement.PerPage <= 0)
            {
                return placement;
            }

            int firstPage = desiredPageMark <= 0 ? 1 : desiredPageMark;
            placement.PageMark = firstPage;
            existing = existing ?? new List<CircuitConfiguration>();
            while (existing.Any(c => c.PageMark == placement.PageMark && (c.LayoutCategory == "full-page" || c.LayoutCategory == "large" || c.PlacementStrategy == "center-single" || c.PlacementStrategy == "center-on-dedicated-page" || c.PlacementStrategy == "center-large")))
            {
                placement.PageMark++;
            }

            return placement;
        }
    }
}
