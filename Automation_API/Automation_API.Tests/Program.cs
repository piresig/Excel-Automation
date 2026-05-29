using Automation_API.Domain;
using Automation_API.Services;
using System;

namespace Automation_API.Tests
{
    internal static class Program
    {
        private static int failures;

        private static int Main()
        {
            Run("single macro is centered with non-zero origin", SingleMacroIsCenteredWithNonZeroOrigin);
            Run("repeat 2 macros", () => RepeatMacros(2));
            Run("repeat 4 macros", () => RepeatMacros(4));
            Run("repeat 5 macros", () => RepeatMacros(5));
            Run("repeat 10 macros", () => RepeatMacros(10));
            Run("all macros fit", AllMacrosFit);
            Run("partial fit", PartialFit);
            Run("small page layout", SmallPageLayout);
            Run("macro larger than usable area", MacroLargerThanUsableArea);
            Run("replication compensates non-zero origin", ReplicationCompensatesNonZeroOrigin);
            Run("DXF reader extracts INSBASE and limits", DxfReaderExtractsInsbaseAndLimits);
            Run("cache store returns FromCache", CacheStoreReturnsFromCache);
            Run("placement plan quantity 1 centers", PlacementPlanQuantityOneCenters);
            Run("placement plan quantity 4 stays in one row", PlacementPlanQuantityFourStaysInOneRow);
            Run("placement plan quantity 5 horizontal partial", PlacementPlanQuantityFiveHorizontalPartial);
            Run("placement plan partial fit", PlacementPlanPartialFit);
            Run("placement plan applies offsets", PlacementPlanAppliesOffsets);
            Run("execution partial fit preview", ExecutionPartialFitPreview);
            Run("execution insert fit only", ExecutionInsertFitOnly);
            Run("execution cancel", ExecutionCancel);
            Run("execution split 5 into 4 plus 1", ExecutionSplitFive);
            Run("execution split 13 into 4 plus 4 plus 4 plus 1", ExecutionSplitThirteen);
            Run("execution unknown action fails clearly", ExecutionUnknownActionFails);

            if (failures == 0)
            {
                Console.WriteLine("All SmartPlacementEngine tests passed.");
            }

            return failures == 0 ? 0 : 1;
        }

        private static void SingleMacroIsCenteredWithNonZeroOrigin()
        {
            MacroPlacement placement = new SmartPlacementEngine().CenterSingle(
                Geometry(30, 70, 400, 270),
                Page(0, 40, 400, 280),
                4);

            Equal(4, placement.PageMark, "PageMark");
            Near(-15, placement.PositionX, "PositionX");
            Near(-10, placement.PositionY, "PositionY");
            Equal("center-single", placement.Strategy, "Strategy");
        }

        private static void RepeatMacros(int quantity)
        {
            SmartPlacementPlan plan = new SmartPlacementEngine().PlanReplication(
                Geometry(10, 20, 60, 60),
                Page(0, 0, 400, 240),
                2,
                quantity);

            int expectedFit = quantity <= 6 ? quantity : 6;
            Equal(quantity <= 6 ? "FULL_FIT" : "PARTIAL_FIT", plan.Status, "Status");
            Equal(expectedFit, plan.Placements.Count, "Placement count");
            Equal(2, plan.PageMark, "PageMark");
            Equal(1, plan.Rows, "Rows");
            True(plan.GapX >= 0, "GapX must be non-negative");
            True(plan.GapY >= 0, "GapY must be non-negative");
        }

        private static void AllMacrosFit()
        {
            SmartPlacementPlan plan = new SmartPlacementEngine().PlanReplication(
                Geometry(0, 0, 30, 40),
                Page(0, 0, 400, 240),
                1,
                10);

            Equal("FULL_FIT", plan.Status, "Status");
            Equal(10, plan.Placements.Count, "Placement count");
            Equal(0, plan.RemainingQuantity, "RemainingQuantity");
        }

        private static void PartialFit()
        {
            SmartPlacementPlan plan = new SmartPlacementEngine().PlanReplication(
                Geometry(0, 0, 120, 100),
                Page(0, 0, 250, 220),
                1,
                10);

            Equal("PARTIAL_FIT", plan.Status, "Status");
            Equal(2, plan.MaxFitOnCurrentPage, "MaxFitOnCurrentPage");
            Equal(8, plan.RemainingQuantity, "RemainingQuantity");
            Equal(2, plan.Placements.Count, "Placement count");
            Equal(1, plan.Rows, "Rows");
        }

        private static void SmallPageLayout()
        {
            SmartPlacementPlan plan = new SmartPlacementEngine().PlanReplication(
                Geometry(0, 0, 30, 30),
                Page(0, 0, 70, 70),
                1,
                4);

            Equal("PARTIAL_FIT", plan.Status, "Status");
            Equal(2, plan.Placements.Count, "Placement count");
            Equal(2, plan.Columns, "Columns");
            Equal(1, plan.Rows, "Rows");
        }

        private static void MacroLargerThanUsableArea()
        {
            SmartPlacementPlan plan = new SmartPlacementEngine().PlanReplication(
                Geometry(0, 0, 500, 40),
                Page(0, 0, 400, 240),
                1,
                1);

            Equal("NO_FIT", plan.Status, "Status");
            Equal(0, plan.MaxFitOnCurrentPage, "MaxFitOnCurrentPage");
        }

        private static void ReplicationCompensatesNonZeroOrigin()
        {
            SmartPlacementPlan plan = new SmartPlacementEngine().PlanReplication(
                Geometry(20, 30, 60, 70),
                Page(0, 0, 120, 120),
                1,
                1);

            Equal("FULL_FIT", plan.Status, "Status");
            True(plan.Placements[0].PositionX < plan.GapX, "PositionX should compensate MinX");
            True(plan.Placements[0].PositionY < plan.GapY, "PositionY should compensate MinY");
        }

        private static void DxfReaderExtractsInsbaseAndLimits()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "smart-placement-test-" + Guid.NewGuid().ToString("N") + ".dxf");
            System.IO.File.WriteAllText(path,
@"0
SECTION
2
HEADER
9
$INSBASE
10
50
20
270
30
0
9
$LIMMIN
10
0
20
40
9
$LIMMAX
10
400
20
280
0
ENDSEC
0
EOF");

            DxfGeometryInfo info = new DxfGeometryReader().Read(path);
            True(info.InsertionBase.IsKnown, "INSBASE should be known");
            Near(50, info.InsertionBase.X, "INSBASE X");
            Near(270, info.InsertionBase.Y, "INSBASE Y");
            True(info.PageLimits.IsKnown, "Page limits should be known");
            Near(400, info.PageLimits.Width, "Limit width");
            Near(240, info.PageLimits.Height, "Limit height");
            System.IO.File.Delete(path);
        }

        private static void CacheStoreReturnsFromCache()
        {
            string hash = "test" + Guid.NewGuid().ToString("N");
            MacroGeometryResult result = new MacroGeometryResult
            {
                MacroHash = hash,
                MacroPath = "macro-path",
                Success = true,
                Message = "test",
                BoundingBox = new BoundingBoxInfo { MinX = 30, MinY = 70, MaxX = 400, MaxY = 270, Source = "SQLITE", IsKnown = true }
            };

            MacroGeometryCacheStore store = new MacroGeometryCacheStore();
            store.Save(result);
            MacroGeometryResult loaded = store.TryLoad(hash, "macro-path");
            True(loaded != null, "Cache should load");
            True(loaded.FromCache, "FromCache should be true");
            Near(370, loaded.BoundingBox.Width, "Cached width");
        }

        private static void PlacementPlanQuantityOneCenters()
        {
            PlacementPlan plan = new SmartPlacementEngine().Plan(
                Input(30, 70, 400, 270, -20, -200, 350, 0),
                Area(0, 40, 400, 280),
                1);

            Equal("FULL_FIT", plan.Status, "Status");
            Equal(1, plan.FittedQuantity, "FittedQuantity");
            Near(35, plan.Items[0].InsertX, "InsertX");
            Near(260, plan.Items[0].InsertY, "InsertY");
        }

        private static void PlacementPlanQuantityFourStaysInOneRow()
        {
            PlacementPlan plan = new SmartPlacementEngine().Plan(Input(0, 0, 50, 40, 0, 0, 50, 40), Area(0, 0, 260, 200), 4);
            Equal("FULL_FIT", plan.Status, "Status");
            Equal(4, plan.Columns, "Columns");
            Equal(1, plan.Rows, "Rows");
            Equal("horizontal-single-row", plan.Strategy, "Strategy");
        }

        private static void PlacementPlanQuantityFiveHorizontalPartial()
        {
            PlacementPlan plan = new SmartPlacementEngine().Plan(Input(0, 0, 60, 50, 0, 0, 60, 50), Area(0, 0, 240, 160), 5);
            Equal("PARTIAL_FIT", plan.Status, "Status");
            Equal(3, plan.FittedQuantity, "FittedQuantity");
            Equal(1, plan.Rows, "Rows");
        }

        private static void PlacementPlanPartialFit()
        {
            PlacementPlan plan = new SmartPlacementEngine().Plan(Input(0, 0, 120, 100, 0, 0, 120, 100), Area(0, 0, 250, 220), 10);
            Equal("PARTIAL_FIT", plan.Status, "Status");
            Equal(2, plan.FittedQuantity, "FittedQuantity");
            Equal(8, plan.RemainingQuantity, "RemainingQuantity");
            Equal(1, plan.Rows, "Rows");
        }

        private static void PlacementPlanAppliesOffsets()
        {
            PlacementPlan plan = new SmartPlacementEngine().Plan(Input(20, 30, 60, 70, -10, -20, 30, 20), Area(0, 0, 120, 120), 2);
            Equal("FULL_FIT", plan.Status, "Status");
            Near(plan.Items[0].InsertX - 10, plan.Items[0].PredictedMinX, "PredictedMinX");
            Near(plan.Items[0].InsertY - 20, plan.Items[0].PredictedMinY, "PredictedMinY");
        }

        private static void ExecutionPartialFitPreview()
        {
            PlacementPlan plan = new SmartPlacementEngine().Plan(Input(0, 0, 120, 100, 0, 0, 120, 100), Area(0, 0, 250, 220), 5);
            Equal("PARTIAL_FIT", plan.Status, "Status");
            Equal(2, plan.FittedQuantity, "FittedQuantity");
            Equal(3, plan.RemainingQuantity, "RemainingQuantity");
        }

        private static void ExecutionInsertFitOnly()
        {
            PlacementExecutionResult result = new PlacementExecutionPlanner().PlanExecution(Input(0, 0, 120, 100, 0, 0, 120, 100), Area(0, 0, 250, 220), 10, 5, "insert_fit_only");
            Equal("PARTIAL_INSERTED", result.Status, "Status");
            Equal(2, result.InsertedQuantity, "InsertedQuantity");
            Equal(3, result.SkippedQuantity, "SkippedQuantity");
        }

        private static void ExecutionCancel()
        {
            PlacementExecutionResult result = new PlacementExecutionPlanner().PlanExecution(Input(0, 0, 120, 100, 0, 0, 120, 100), Area(0, 0, 250, 220), 10, 5, "cancel");
            Equal("CANCELED", result.Status, "Status");
            Equal(0, result.InsertedQuantity, "InsertedQuantity");
            Equal(5, result.SkippedQuantity, "SkippedQuantity");
        }

        private static void ExecutionSplitFive()
        {
            PlacementExecutionResult result = new PlacementExecutionPlanner().PlanExecution(Input(0, 0, 120, 100, 0, 0, 120, 100), Area(0, 0, 250, 220), 10, 5, "split_to_next_page");
            Equal("SUCCESS", result.Status, "Status");
            Equal(5, result.InsertedQuantity, "InsertedQuantity");
            Equal(2, result.PagesCreated, "PagesCreated");
            Equal(3, result.Pages.Count, "Pages");
            Equal(2, result.Pages[0].InsertedQuantity, "Page 1 quantity");
            Equal(2, result.Pages[1].InsertedQuantity, "Page 2 quantity");
            Equal(1, result.Pages[2].InsertedQuantity, "Page 3 quantity");
        }

        private static void ExecutionSplitThirteen()
        {
            PlacementExecutionResult result = new PlacementExecutionPlanner().PlanExecution(Input(0, 0, 120, 100, 0, 0, 120, 100), Area(0, 0, 250, 220), 10, 13, "split_to_next_page");
            Equal("SUCCESS", result.Status, "Status");
            Equal(13, result.InsertedQuantity, "InsertedQuantity");
            Equal(6, result.PagesCreated, "PagesCreated");
            Equal(7, result.Pages.Count, "Pages");
            Equal(2, result.Pages[0].InsertedQuantity, "Page 1 quantity");
            Equal(2, result.Pages[1].InsertedQuantity, "Page 2 quantity");
            Equal(2, result.Pages[2].InsertedQuantity, "Page 3 quantity");
            Equal(2, result.Pages[3].InsertedQuantity, "Page 4 quantity");
            Equal(2, result.Pages[4].InsertedQuantity, "Page 5 quantity");
            Equal(2, result.Pages[5].InsertedQuantity, "Page 6 quantity");
            Equal(1, result.Pages[6].InsertedQuantity, "Page 7 quantity");
        }

        private static void ExecutionUnknownActionFails()
        {
            PlacementExecutionResult result = new PlacementExecutionPlanner().PlanExecution(Input(0, 0, 120, 100, 0, 0, 120, 100), Area(0, 0, 250, 220), 10, 5, "bad_action");
            Equal("FAILED", result.Status, "Status");
            True(result.Warnings.Count > 0, "Expected a clear warning");
        }

        private static MacroGeometry Geometry(double minX, double minY, double maxX, double maxY)
        {
            return new MacroGeometry
            {
                MacroId = 1,
                MinX = minX,
                MinY = minY,
                MaxX = maxX,
                MaxY = maxY
            };
        }

        private static PageLayoutProfile Page(double minX, double minY, double maxX, double maxY)
        {
            return new PageLayoutProfile
            {
                UsableMinX = minX,
                UsableMinY = minY,
                UsableMaxXValue = maxX,
                UsableMaxYValue = maxY,
                UsableWidth = maxX - minX,
                UsableHeight = maxY - minY
            };
        }

        private static UsableArea Area(double minX, double minY, double maxX, double maxY)
        {
            return new UsableArea { MinX = minX, MinY = minY, MaxX = maxX, MaxY = maxY };
        }

        private static MacroGeometryInput Input(double minX, double minY, double maxX, double maxY, double offsetMinX, double offsetMinY, double offsetMaxX, double offsetMaxY)
        {
            return new MacroGeometryInput
            {
                BoundingBox = new BoundingBoxInfo { MinX = minX, MinY = minY, MaxX = maxX, MaxY = maxY, IsKnown = true },
                OffsetFromInsertion = new OffsetFromInsertionInfo
                {
                    MinX = offsetMinX,
                    MinY = offsetMinY,
                    MaxX = offsetMaxX,
                    MaxY = offsetMaxY,
                    CenterX = (offsetMinX + offsetMaxX) / 2.0,
                    CenterY = (offsetMinY + offsetMaxY) / 2.0,
                    IsKnown = true
                }
            };
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL " + name + ": " + ex.Message);
            }
        }

        private static void Equal<T>(T expected, T actual, string name)
        {
            if (!object.Equals(expected, actual))
            {
                throw new InvalidOperationException(name + ": expected " + expected + ", got " + actual);
            }
        }

        private static void Near(double expected, double actual, string name)
        {
            if (Math.Abs(expected - actual) > 0.0001)
            {
                throw new InvalidOperationException(name + ": expected " + expected + ", got " + actual);
            }
        }

        private static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
