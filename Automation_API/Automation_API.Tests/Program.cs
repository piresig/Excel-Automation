using Automation_API.Domain;
using Automation_API.Services;
using System;
using System.Linq;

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
            Run("motor starter complete RST suggests placement", MotorStarterCompleteRstSuggestsPlacement);
            Run("motor starter missing phase blocks suggestion", MotorStarterMissingPhaseBlocksSuggestion);
            Run("motor starter out of order blocks suggestion", MotorStarterOutOfOrderBlocksSuggestion);
            Run("motor starter multiple RST sets requires confirmation", MotorStarterMultipleRstSetsRequiresConfirmation);
            Run("motor starter no coordinates stays diagnostic", MotorStarterNoCoordinatesStaysDiagnostic);
            Run("sql bus placement applies offsets", SqlBusPlacementAppliesOffsets);
            Run("sql bus placement missing phase falls back", SqlBusPlacementMissingPhaseFallsBack);
            Run("sql bus placement exposes horizontal rule diagnostics", SqlBusPlacementExposesHorizontalRuleDiagnostics);
            Run("sql bus placement inconsistent spacing falls back", SqlBusPlacementInconsistentSpacingFallsBack);
            Run("macro top center anchor uses export position", MacroTopCenterAnchorUsesExportPosition);
            Run("partida direta anchor uses insertion point as R", PartidaDiretaAnchorUsesInsertionPointAsR);
            Run("insertion base anchor can be derived for diagnostics", InsertionBaseAnchorCanBeDerivedForDiagnostics);
            Run("sql bus placement subtracts macro anchor", SqlBusPlacementSubtractsMacroAnchor);
            Run("sql bus placement subtracts macro anchor with offsets", SqlBusPlacementSubtractsMacroAnchorWithOffsets);
            Run("sql bus placement exposes macro anchor diagnostics", SqlBusPlacementExposesMacroAnchorDiagnostics);
            Run("sql bus placement warns on incompatible ST spacing", SqlBusPlacementWarnsOnIncompatibleStSpacing);
            Run("sql bus insertion point warns when project R X is outside range", SqlBusInsertionPointWarnsWhenProjectRXIsOutsideRange);
            Run("sql bus quantity one builds one instance", SqlBusQuantityOneBuildsOneInstance);
            Run("sql bus quantity three builds three instances", SqlBusQuantityThreeBuildsThreeInstances);
            Run("sql bus quantity applies manual offset directly", SqlBusQuantityAppliesManualOffsetDirectly);
            Run("sql bus quantity warns when instance exceeds R range", SqlBusQuantityWarnsWhenInstanceExceedsRRange);
            Run("sql bus quantity keeps macro geometry", SqlBusQuantityKeepsMacroGeometry);
            Run("sql bus anchor calibration detects vertical macro segments", SqlBusAnchorCalibrationDetectsVerticalMacroSegments);
            Run("sql bus anchor calibration chooses upper endpoint", SqlBusAnchorCalibrationChoosesUpperEndpoint);
            Run("sql bus anchor calibration calculates relative anchors", SqlBusAnchorCalibrationCalculatesRelativeAnchors);
            Run("sql bus anchor calibration compares hardcoded and measured", SqlBusAnchorCalibrationComparesHardcodedAndMeasured);
            Run("sql bus anchor calibration falls back to X order without phases", SqlBusAnchorCalibrationFallsBackToXOrderWithoutPhases);
            Run("sql bus anchor calibration does not update resolver", SqlBusAnchorCalibrationDoesNotUpdateResolver);
            Run("manufacturer slots detect base and numeric indexes", ManufacturerSlotsDetectBaseAndNumericIndexes);
            Run("manufacturer slots detect normalized names", ManufacturerSlotsDetectNormalizedNames);
            Run("manufacturer slots keep incomplete reference", ManufacturerSlotsKeepIncompleteReference);
            Run("manufacturer slots keep incomplete manufacturer", ManufacturerSlotsKeepIncompleteManufacturer);
            Run("manufacturer slots ignore normal macro variables", ManufacturerSlotsIgnoreNormalMacroVariables);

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

        private static void MotorStarterCompleteRstSuggestsPlacement()
        {
            MotorStarterFeederPatternDiagnosticResult result = MotorStarterFeederPatternAnalyzer.Analyze(
                MotorStarterRequest(),
                MotorStarterAudit(true, true),
                MotorStarterAlignment(true, false));

            True(result.Pattern.IsCompleteRst, "RST should be complete");
            True(result.Pattern.OrderedRst, "RST should be ordered top-down");
            True(result.MacroPattern.HasReliableRstAnchors, "Macro anchors should be reliable");
            True(result.SuggestedRule.CanSuggestPlacement, "Placement should be suggestable");
            True(result.SuggestedRule.CanApplyAutomatically, "High-confidence single-set placement can be automatic later");
        }

        private static void MotorStarterMissingPhaseBlocksSuggestion()
        {
            ProjectRstSqlBusAuditResult audit = MotorStarterAudit(true, true);
            audit.Phases.RemoveAll(p => p.Phase == "T");
            audit.Segments.RemoveAll(s => s.Phase == "T");
            BusWireAlignmentResult alignment = MotorStarterAlignment(true, false);
            alignment.SelectedBusGroup.Wires.RemoveAll(w => w.GuessedPhase == "T");

            MotorStarterFeederPatternDiagnosticResult result = MotorStarterFeederPatternAnalyzer.Analyze(MotorStarterRequest(), audit, alignment);

            True(!result.Pattern.IsCompleteRst, "RST should be incomplete");
            True(!result.SuggestedRule.CanSuggestPlacement, "Missing phase must block suggestion");
        }

        private static void MotorStarterOutOfOrderBlocksSuggestion()
        {
            MotorStarterFeederPatternDiagnosticResult result = MotorStarterFeederPatternAnalyzer.Analyze(
                MotorStarterRequest(),
                MotorStarterAudit(true, false),
                MotorStarterAlignment(true, false));

            True(result.Pattern.IsCompleteRst, "RST should be complete");
            True(!result.Pattern.OrderedRst, "RST should be out of order");
            True(!result.SuggestedRule.CanSuggestPlacement, "Out-of-order phases must block suggestion");
        }

        private static void MotorStarterMultipleRstSetsRequiresConfirmation()
        {
            MotorStarterFeederPatternDiagnosticResult result = MotorStarterFeederPatternAnalyzer.Analyze(
                MotorStarterRequest(),
                MotorStarterAudit(true, true),
                MotorStarterAlignment(true, true));

            True(result.SuggestedRule.CanSuggestPlacement, "Suggestion can exist");
            True(!result.SuggestedRule.CanApplyAutomatically, "Multiple sets must block automatic apply");
            True(result.Pattern.HasMultipleRstSets, "Multiple RST sets should be flagged");
        }

        private static void MotorStarterNoCoordinatesStaysDiagnostic()
        {
            ProjectRstSqlBusAuditResult audit = MotorStarterAudit(true, true);
            foreach (ProjectRstSqlPhaseSummary phase in audit.Phases)
            {
                phase.HasMainHorizontal = false;
                phase.MainHorizontalXMin = 0;
                phase.MainHorizontalXMax = 0;
                phase.MainHorizontalY = 0;
            }
            foreach (ProjectRstSqlLineSegment segment in audit.Segments)
            {
                segment.StartX = 0;
                segment.StartY = 0;
                segment.EndX = 0;
                segment.EndY = 0;
                segment.Length = 0;
                segment.IsHorizontal = false;
            }

            MotorStarterFeederPatternDiagnosticResult result = MotorStarterFeederPatternAnalyzer.Analyze(
                MotorStarterRequest(),
                audit,
                new BusWireAlignmentResult());

            True(!result.SuggestedRule.CanSuggestPlacement, "No coordinate-backed alignment must stay diagnostic");
        }

        private static void SqlBusPlacementAppliesOffsets()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(MotorStarterAudit(true, true), null, 3.2, -4.8);
            True(result.Success, "SQL placement should succeed");
            Equal(203, result.PositionX, "PositionX");
            Equal(295, result.PositionY, "PositionY");
            Equal("R", result.SelectedAnchor, "SelectedAnchor");
        }

        private static void SqlBusPlacementMissingPhaseFallsBack()
        {
            ProjectRstSqlBusAuditResult audit = MotorStarterAudit(true, true);
            audit.Phases.RemoveAll(p => p.Phase == "S");
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(audit, null, 0, 0);
            True(!result.Success, "SQL placement should fail");
            True(result.Fallback, "Missing phase should request fallback");
        }

        private static void SqlBusPlacementExposesHorizontalRuleDiagnostics()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(MotorStarterAudit(true, true), null, 0, 0);
            Equal("horizontal", result.BusOrientation, "BusOrientation");
            Equal("HorizontalBusCenterRule + LegacyPageAnchor", result.RuleName, "RuleName");
            Equal("LegacyPageAnchor", result.AnchorRuleName, "AnchorRuleName");
            Near(10, result.PhaseSpacingRS, "PhaseSpacingRS");
            Near(10, result.PhaseSpacingST, "PhaseSpacingST");
            Near(200, result.XOverlapWidth, "XOverlapWidth");
        }

        private static void SqlBusPlacementInconsistentSpacingFallsBack()
        {
            ProjectRstSqlBusAuditResult audit = MotorStarterAudit(true, true);
            audit.Phases.First(p => p.Phase == "T").MainHorizontalY = 240;
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(audit, null, 0, 0);
            True(!result.Success, "Inconsistent spacing should fail");
            True(result.Fallback, "Inconsistent spacing should request fallback");
        }

        private static void MacroTopCenterAnchorUsesExportPosition()
        {
            MacroPlacementAnchor anchor = MacroPlacementAnchorResolver.CreateTopCenterAnchor(54, "Partida Direta", 15, "test");
            Equal("MacroTopCenterAnchor", anchor.AnchorName, "AnchorName");
            Near(7.5, anchor.AnchorXRelativeToExportPosition, "AnchorXRelativeToExportPosition");
            Near(0, anchor.AnchorYRelativeToExportPosition, "AnchorYRelativeToExportPosition");
        }

        private static void PartidaDiretaAnchorUsesInsertionPointAsR()
        {
            MacroPlacementAnchor anchor = MacroPlacementAnchorResolver.Resolve(PartidaDiretaGeometry(), 54, "Partida Direta");
            Equal("MacroInsertionPointIsR", anchor.AnchorName, "AnchorName");
            Near(0, anchor.MacroRRelativeX, "MacroRRelativeX");
            Near(0, anchor.MacroRRelativeY, "MacroRRelativeY");
            True(anchor.ExportInsertionPointIsR, "ExportInsertionPointIsR");
            Near(0, anchor.DefaultOffsetX, "DefaultOffsetX");
            Near(0, anchor.DefaultOffsetY, "DefaultOffsetY");
        }

        private static void InsertionBaseAnchorCanBeDerivedForDiagnostics()
        {
            MacroPlacementAnchor anchor = MacroPlacementAnchorResolver.CreateInsertionBaseTopCenterAnchor(
                54,
                "Partida Direta",
                new BoundingBoxInfo { MinX = 202.5, MinY = 62.5, MaxX = 217.5, MaxY = 257.5, IsKnown = true },
                new InsertionBaseInfo { X = 230, Y = 270, IsKnown = true },
                "test");

            Equal("InsertionBaseTopCenterAnchor", anchor.AnchorName, "AnchorName");
            Near(-20, anchor.AnchorXRelativeToExportPosition, "AnchorXRelativeToExportPosition");
            Near(-12.5, anchor.AnchorYRelativeToExportPosition, "AnchorYRelativeToExportPosition");
        }

        private static void SqlBusPlacementSubtractsMacroAnchor()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(RealSqlBusAudit(), PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta");
            True(result.Success, "SQL placement should succeed");
            Near(207.445, result.PageAnchorX, "PageAnchorX");
            Near(269.85, result.PageAnchorY, "PageAnchorY");
            Near(202.945, result.ProjectRX, "ProjectRX");
            Near(269.85, result.ProjectRY, "ProjectRY");
            Near(0, result.MacroAnchorXRelativeToExportPosition, "MacroAnchorXRelativeToExportPosition");
            Near(0, result.MacroAnchorYRelativeToExportPosition, "MacroAnchorYRelativeToExportPosition");
            Near(0, result.MacroRRelativeX, "MacroRRelativeX");
            Near(0, result.MacroRRelativeY, "MacroRRelativeY");
            Near(0, result.DefaultOffsetX, "DefaultOffsetX");
            Near(0, result.DefaultOffsetY, "DefaultOffsetY");
            Near(0, result.UserOffsetX, "UserOffsetX");
            Near(0, result.UserOffsetY, "UserOffsetY");
            Near(202.945, result.FinalPositionX, "FinalPositionX");
            Near(269.85, result.FinalPositionY, "FinalPositionY");
            Near(0, result.DeltaR, "DeltaR");
            Near(0, result.DeltaS, "DeltaS");
            Near(0, result.DeltaT, "DeltaT");
            Equal(203, result.PositionX, "PositionX");
            Equal(270, result.PositionY, "PositionY");
            Equal(1, result.QuantityPlan.Count, "QuantityPlan count");
            Equal(203, result.QuantityPlan[0].RoundedPositionX, "QuantityPlan[0].X");
            Equal(270, result.QuantityPlan[0].RoundedPositionY, "QuantityPlan[0].Y");
            Equal("HorizontalBusRInsertionPointRule", result.RuleName, "RuleName");
            Equal("R endpoint", result.InsertionPointRole, "InsertionPointRole");
            Equal(0, result.Warnings.Count, "Warnings");
        }

        private static void SqlBusPlacementSubtractsMacroAnchorWithOffsets()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(RealSqlBusAudit(), PartidaDiretaGeometry(), 10, -2, 54, "Partida Direta");
            True(result.Success, "SQL placement should succeed");
            Near(212.945, result.FinalPositionX, "FinalPositionX");
            Near(267.85, result.FinalPositionY, "FinalPositionY");
            Equal(213, result.PositionX, "PositionX");
            Equal(268, result.PositionY, "PositionY");
            Near(0, result.DefaultOffsetX, "DefaultOffsetX");
            Near(0, result.DefaultOffsetY, "DefaultOffsetY");
            Near(10, result.UserOffsetX, "UserOffsetX");
            Near(-2, result.UserOffsetY, "UserOffsetY");
            Near(10, result.OffsetX, "OffsetX");
            Near(-2, result.OffsetY, "OffsetY");
        }

        private static void SqlBusPlacementExposesMacroAnchorDiagnostics()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(RealSqlBusAudit(), PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta");
            Equal("MacroInsertionPointIsR", result.AnchorRuleName, "AnchorRuleName");
            True(!string.IsNullOrWhiteSpace(result.MacroAnchorSource), "MacroAnchorSource should be present");
            Near(0, result.DefaultOffsetY, "DefaultOffsetY should be zero when R endpoint is known");
            Near(0, result.UserOffsetY, "UserOffsetY should be separate");
            True(result.RuleName != "center-single", "SQL rule must not return center-single");
            Equal("HorizontalBusRInsertionPointRule", result.RuleName, "RuleName");
            True(result.Message.IndexOf("insertion point is R endpoint", StringComparison.OrdinalIgnoreCase) >= 0, "Message should mention insertion point");
        }

        private static void SqlBusPlacementWarnsOnIncompatibleStSpacing()
        {
            ProjectRstSqlBusAuditResult audit = RealSqlBusAudit();
            audit.Phases.First(p => p.Phase == "S").MainHorizontalY = 265.5;
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(audit, PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta");
            True(result.Success, "SQL placement should still succeed with R as master");
            True(result.Warnings.Any(w => w.IndexOf("S/T validation", StringComparison.OrdinalIgnoreCase) >= 0), "S/T mismatch should warn");
        }

        private static void SqlBusInsertionPointWarnsWhenProjectRXIsOutsideRange()
        {
            ProjectRstSqlBusAuditResult audit = RealSqlBusAudit();
            audit.Phases.First(p => p.Phase == "R").MainHorizontalXMin = 300;
            audit.Phases.First(p => p.Phase == "R").MainHorizontalXMax = 369.96;
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(audit, PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta");
            True(result.Warnings.Any(w => w.IndexOf("ProjectR.X is outside R bus horizontal range", StringComparison.OrdinalIgnoreCase) >= 0), "ProjectR.X outside range should warn");
        }

        private static void SqlBusQuantityOneBuildsOneInstance()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(RealSqlBusAudit(), PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta", 1);
            True(result.Success, "SQL placement should succeed");
            Equal(1, result.Quantity, "Quantity");
            Equal(1, result.QuantityPlan.Count, "QuantityPlan count");
            Equal("HorizontalBusRInsertionPointRule", result.RuleName, "RuleName");
            Equal(203, result.QuantityPlan[0].RoundedPositionX, "Instance 1 X");
            Equal(270, result.QuantityPlan[0].RoundedPositionY, "Instance 1 Y");
            True(result.QuantityPlanAllInsideRBusRange, "Quantity plan should fit");
        }

        private static void SqlBusQuantityThreeBuildsThreeInstances()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(RealSqlBusAudit(), PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta", 3);
            True(result.Success, "SQL placement should succeed");
            Equal(3, result.Quantity, "Quantity");
            Equal(3, result.QuantityPlan.Count, "QuantityPlan count");
            Equal("HorizontalBusRInsertionPointRule", result.RuleName, "RuleName");
            Near(25, result.QuantitySpacingX, "QuantitySpacingX");
            Equal(203, result.PositionX, "PositionX");
            Equal(270, result.PositionY, "PositionY");
            Equal(203, result.QuantityPlan[0].RoundedPositionX, "Instance 1 X");
            Equal(228, result.QuantityPlan[1].RoundedPositionX, "Instance 2 X");
            Equal(253, result.QuantityPlan[2].RoundedPositionX, "Instance 3 X");
            Equal(270, result.QuantityPlan[2].RoundedPositionY, "Instance 3 Y");
            True(result.QuantityPlan.All(item => item.InsideRBusRange), "All quantity instances should fit R range");
        }

        private static void SqlBusQuantityAppliesManualOffsetDirectly()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(RealSqlBusAudit(), PartidaDiretaGeometry(), 5, -2, 54, "Partida Direta", 2);
            True(result.Success, "SQL placement should succeed");
            Near(207.945, result.FinalPositionX, "FinalPositionX");
            Near(267.85, result.FinalPositionY, "FinalPositionY");
            Equal(208, result.QuantityPlan[0].RoundedPositionX, "Instance 1 X");
            Equal(268, result.QuantityPlan[0].RoundedPositionY, "Instance 1 Y");
            Equal(233, result.QuantityPlan[1].RoundedPositionX, "Instance 2 X");
        }

        private static void SqlBusQuantityWarnsWhenInstanceExceedsRRange()
        {
            ProjectRstSqlBusAuditResult audit = RealSqlBusAudit();
            audit.Phases.First(p => p.Phase == "R").MainHorizontalXMax = 210;
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(audit, PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta", 3);
            True(result.Success, "SQL placement should still calculate");
            True(!result.QuantityPlanAllInsideRBusRange, "Quantity plan should report out of range");
            True(result.QuantityPlan.Any(item => !item.InsideRBusRange), "At least one instance should be outside R range");
            True(result.Warnings.Any(w => w.IndexOf("quantity exceeds R bus horizontal range", StringComparison.OrdinalIgnoreCase) >= 0), "Out of range quantity should warn");
        }

        private static void SqlBusQuantityKeepsMacroGeometry()
        {
            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(RealSqlBusAudit(), PartidaDiretaGeometry(), 0, 0, 54, "Partida Direta", 3);
            Near(15, result.MacroWidth, "MacroWidth");
            Near(195, result.MacroHeight, "MacroHeight");
            True(!string.IsNullOrWhiteSpace(result.MacroGeometrySource), "MacroGeometrySource should be present");
        }

        private static void SqlBusAnchorCalibrationDetectsVerticalMacroSegments()
        {
            SqlBusMacroAnchorCalibrationResult result = CalibrateAnchors(CalibrationAudit(258, 253, 248));
            True(result.Success, "Calibration should find R/S/T");
            True(result.Candidates.Any(c => c.Phase == "R" && c.LineId == 1001), "R vertical macro segment should be a candidate");
            True(!result.Candidates.Any(c => c.LineId == 9001), "Horizontal bus must be ignored");
        }

        private static void SqlBusAnchorCalibrationChoosesUpperEndpoint()
        {
            SqlBusMacroAnchorCalibrationResult result = CalibrateAnchors(CalibrationAudit(258, 253, 248));
            Equal(1001, result.MeasuredAnchors.R.LineId, "R LineId");
            Near(203, result.MeasuredAnchors.R.ChosenEndpointX, "R endpoint X");
            Near(258, result.MeasuredAnchors.R.ChosenEndpointY, "R endpoint Y");
            True(result.MeasuredAnchors.R.ChosenEndpointReason.IndexOf("upper endpoint", StringComparison.OrdinalIgnoreCase) >= 0, "Endpoint reason");
        }

        private static void SqlBusAnchorCalibrationCalculatesRelativeAnchors()
        {
            SqlBusMacroAnchorCalibrationResult result = CalibrateAnchors(CalibrationAudit(258, 253, 248));
            Near(3, result.MeasuredAnchors.R.RelativeX, "R RelativeX");
            Near(-36, result.MeasuredAnchors.R.RelativeY, "R RelativeY");
            Near(8, result.MeasuredAnchors.S.RelativeX, "S RelativeX");
            Near(-41, result.MeasuredAnchors.S.RelativeY, "S RelativeY");
            Near(13, result.MeasuredAnchors.T.RelativeX, "T RelativeX");
            Near(-46, result.MeasuredAnchors.T.RelativeY, "T RelativeY");
        }

        private static void SqlBusAnchorCalibrationComparesHardcodedAndMeasured()
        {
            SqlBusMacroAnchorCalibrationResult result = CalibrateAnchors(CalibrationAudit(258, 253, 248));
            Near(3, result.Differences.R.DifferenceX, "R DifferenceX");
            Near(-36, result.Differences.R.DifferenceY, "R DifferenceY");
            True(result.Differences.R.Relevant, "R difference should be relevant");
            True(result.Warnings.Any(w => w.IndexOf("Hardcoded macro anchors", StringComparison.OrdinalIgnoreCase) >= 0), "Hardcoded mismatch warning");
            True(result.Recommendation.IndexOf("R=3,-36", StringComparison.OrdinalIgnoreCase) >= 0, "Recommendation should include measured R");
        }

        private static void SqlBusAnchorCalibrationFallsBackToXOrderWithoutPhases()
        {
            SqlBusMacroAnchorCalibrationResult result = CalibrateAnchors(CalibrationAuditWithoutPhases());
            True(result.Success, "Fallback should classify three near-macro verticals");
            Equal("sql:near-macro-vertical-segments-x-order", result.DetectionSource, "DetectionSource");
            Near(3, result.MeasuredAnchors.R.RelativeX, "R RelativeX");
            Near(8, result.MeasuredAnchors.S.RelativeX, "S RelativeX");
            Near(13, result.MeasuredAnchors.T.RelativeX, "T RelativeX");
            True(result.Warnings.Any(w => w.IndexOf("classified by X order", StringComparison.OrdinalIgnoreCase) >= 0), "X-order fallback warning");
            True(result.Recommendation.IndexOf("R=3,-36", StringComparison.OrdinalIgnoreCase) >= 0, "Recommendation should include measured R");
        }

        private static void SqlBusAnchorCalibrationDoesNotUpdateResolver()
        {
            CalibrateAnchors(CalibrationAudit(258, 253, 248));
            MacroPlacementAnchor anchor = MacroPlacementAnchorResolver.Resolve(PartidaDiretaGeometry(), 54, "Partida Direta");
            Near(0, anchor.MacroRRelativeY, "Resolver MacroRRelativeY must remain insertion-point hardcoded");
        }

        private static MotorStarterFeederPatternRequest MotorStarterRequest()
        {
            return new MotorStarterFeederPatternRequest
            {
                ProjectId = 123,
                PageFileId = 456,
                PageMark = 3,
                PageTag = "03",
                MacroId = 10,
                MacroName = "Starter",
                CurrentPlacementX = 20,
                CurrentPlacementY = 30,
                MacroWidth = 60,
                MacroHeight = 80
            };
        }

        private static ProjectRstSqlBusAuditResult MotorStarterAudit(bool complete, bool ordered)
        {
            ProjectRstSqlBusAuditResult result = new ProjectRstSqlBusAuditResult
            {
                Success = true,
                ProjectId = 123,
                PageFileId = 456,
                PageFileIdSource = "test",
                PageMark = 3,
                DatabaseName = "tew_project_data_123"
            };

            string[] phases = complete ? new[] { "R", "S", "T" } : new[] { "R", "S" };
            double[] y = ordered ? new[] { 300.0, 290.0, 280.0 } : new[] { 290.0, 300.0, 280.0 };
            for (int i = 0; i < phases.Length; i++)
            {
                result.Phases.Add(new ProjectRstSqlPhaseSummary
                {
                    Phase = phases[i],
                    EquipotentialId = 100 + i,
                    SegmentCount = 1,
                    HorizontalCount = 1,
                    HasMainHorizontal = true,
                    MainHorizontalY = y[i],
                    MainHorizontalXMin = 100,
                    MainHorizontalXMax = 300
                });
                result.Segments.Add(new ProjectRstSqlLineSegment
                {
                    Phase = phases[i],
                    EquipotentialId = 100 + i,
                    PageFileId = 456,
                    LineId = 200 + i,
                    Handle = "H" + i,
                    StartX = 100,
                    StartY = y[i],
                    EndX = 300,
                    EndY = y[i],
                    IsHorizontal = true,
                    Length = 200
                });
            }
            result.TotalRows = result.Segments.Count;
            return result;
        }

        private static ProjectRstSqlBusAuditResult RealSqlBusAudit()
        {
            ProjectRstSqlBusAuditResult result = new ProjectRstSqlBusAuditResult
            {
                Success = true,
                ProjectId = 123,
                PageFileId = 456,
                PageFileIdSource = "test",
                PageMark = 3,
                DatabaseName = "tew_project_data_123"
            };

            AddPhase(result, "R", 269.85, 39.93, 369.96);
            AddPhase(result, "S", 264.85, 44.93, 369.96);
            AddPhase(result, "T", 259.85, 49.93, 369.96);
            result.TotalRows = result.Segments.Count;
            return result;
        }

        private static void AddPhase(ProjectRstSqlBusAuditResult result, string phase, double y, double xMin, double xMax)
        {
            int index = result.Phases.Count;
            result.Phases.Add(new ProjectRstSqlPhaseSummary
            {
                Phase = phase,
                EquipotentialId = 100 + index,
                SegmentCount = 1,
                HorizontalCount = 1,
                HasMainHorizontal = true,
                MainHorizontalY = y,
                MainHorizontalXMin = xMin,
                MainHorizontalXMax = xMax
            });
            result.Segments.Add(new ProjectRstSqlLineSegment
            {
                Phase = phase,
                EquipotentialId = 100 + index,
                PageFileId = result.PageFileId,
                LineId = 200 + index,
                Handle = "H" + index,
                StartX = xMin,
                StartY = y,
                EndX = xMax,
                EndY = y,
                IsHorizontal = true,
                Length = xMax - xMin
            });
        }

        private static MacroGeometryResult PartidaDiretaGeometry()
        {
            return new MacroGeometryResult
            {
                Success = true,
                Geometry = new MacroGeometry
                {
                    MacroId = 54,
                    MacroName = "Partida Direta",
                    MinX = 202.5,
                    MinY = 62.5,
                    MaxX = 217.5,
                    MaxY = 257.5,
                    Source = "cache:SQLITE+ODA-DXF"
                },
                BoundingBox = new BoundingBoxInfo
                {
                    MinX = 202.5,
                    MinY = 62.5,
                    MaxX = 217.5,
                    MaxY = 257.5,
                    IsKnown = true,
                    Source = "cache:SQLITE+ODA-DXF"
                },
                InsertionBase = new InsertionBaseInfo
                {
                    X = 230,
                    Y = 270,
                    IsKnown = true,
                    Source = "INSBASE"
                },
                OffsetFromInsertion = new OffsetFromInsertionInfo
                {
                    MinX = -27.5,
                    MinY = -207.5,
                    MaxX = -12.5,
                    MaxY = -12.5,
                    CenterX = -20,
                    CenterY = -110,
                    IsKnown = true
                }
            };
        }

        private static SqlBusMacroAnchorCalibrationResult CalibrateAnchors(ProjectRstSqlBusAuditResult audit)
        {
            return new SqlBusMacroAnchorCalibrationService().Calibrate(
                new SqlBusMacroAnchorCalibrationRequest
                {
                    ProjectId = 123,
                    PageFileId = 456,
                    PageMark = 3,
                    MacroId = 54,
                    MacroName = "Partida Direta",
                    PositionX = 200,
                    PositionY = 294,
                    MacroWidth = 15,
                    MacroHeight = 195,
                    XTolerance = 10,
                    YTolerance = 50,
                    MinVerticalLength = 5
                },
                audit);
        }

        private static ProjectRstSqlBusAuditResult CalibrationAudit(double rTop, double sTop, double tTop)
        {
            ProjectRstSqlBusAuditResult result = RealSqlBusAudit();
            AddLine(result, "R", 9001, 39.93, 269.85, 369.96, 269.85);
            AddLine(result, "R", 1001, 203, 218, 203, rTop);
            AddLine(result, "S", 1002, 208, 218, 208, sTop);
            AddLine(result, "T", 1003, 213, 218, 213, tTop);
            return result;
        }

        private static ProjectRstSqlBusAuditResult CalibrationAuditWithoutPhases()
        {
            ProjectRstSqlBusAuditResult result = new ProjectRstSqlBusAuditResult
            {
                Success = true,
                ProjectId = 123,
                PageFileId = 456,
                PageMark = 3,
                DatabaseName = "tew_project_data_123"
            };
            AddLine(result, "", 2001, 203, 218, 203, 258);
            AddLine(result, "", 2002, 208, 218, 208, 253);
            AddLine(result, "", 2003, 213, 218, 213, 248);
            AddLine(result, "", 2004, 150, 269.85, 360, 269.85);
            return result;
        }

        private static void AddLine(ProjectRstSqlBusAuditResult result, string phase, int lineId, double x1, double y1, double x2, double y2)
        {
            double dx = Math.Abs(x2 - x1);
            double dy = Math.Abs(y2 - y1);
            result.Segments.Add(new ProjectRstSqlLineSegment
            {
                Phase = phase,
                PageFileId = 456,
                LineId = lineId,
                Handle = "C" + lineId,
                StartX = x1,
                StartY = y1,
                EndX = x2,
                EndY = y2,
                IsHorizontal = dy <= 0.5 && dx > 0.001,
                IsVertical = dx <= 0.5 && dy > 0.001,
                Length = Math.Sqrt(dx * dx + dy * dy)
            });
        }

        private static BusWireAlignmentResult MotorStarterAlignment(bool reliableAnchors, bool multipleGroups)
        {
            BusWireAlignmentResult result = new BusWireAlignmentResult
            {
                BusSource = "sql-server tew_line + tew_equipotential",
                SelectedBusGroup = new BusWireGroupCandidate
                {
                    Id = "group-1",
                    Confidence = 0.88,
                    AverageSpacing = 10,
                    Wires = new System.Collections.Generic.List<BusWireCandidate>
                    {
                        new BusWireCandidate { Id = "R", GuessedPhase = "R", X1 = 100, X2 = 300, Y1 = 300, Y2 = 300, Confidence = 0.96, Source = "sql-server tew_line + tew_equipotential" },
                        new BusWireCandidate { Id = "S", GuessedPhase = "S", X1 = 100, X2 = 300, Y1 = 290, Y2 = 290, Confidence = 0.96, Source = "sql-server tew_line + tew_equipotential" },
                        new BusWireCandidate { Id = "T", GuessedPhase = "T", X1 = 100, X2 = 300, Y1 = 280, Y2 = 280, Confidence = 0.96, Source = "sql-server tew_line + tew_equipotential" }
                    }
                },
                BusGroups = new System.Collections.Generic.List<BusWireGroupCandidate>(),
                HasReliableMacroAnchors = reliableAnchors,
                MacroAnchorSource = reliableAnchors ? "top-wire-endpoints" : "provisional/heuristic",
                MacroDxfPath = reliableAnchors ? "macro.dxf" : string.Empty,
                PlacementSuggestionReliable = reliableAnchors,
                SuggestedX = 140,
                SuggestedY = 220,
                Confidence = reliableAnchors ? 0.88 : 0.35
            };
            result.BusGroups.Add(result.SelectedBusGroup);
            if (multipleGroups)
            {
                result.BusGroups.Add(new BusWireGroupCandidate { Id = "group-2", Confidence = 0.70, Wires = result.SelectedBusGroup.Wires });
            }
            result.MacroAnchors.Add(new MacroConnectionAnchor { Phase = "R", X = 10, Y = 80, Confidence = reliableAnchors ? 0.82 : 0.25, Source = reliableAnchors ? "top-wire-endpoints" : "heuristic top edge" });
            result.MacroAnchors.Add(new MacroConnectionAnchor { Phase = "S", X = 30, Y = 80, Confidence = reliableAnchors ? 0.82 : 0.25, Source = reliableAnchors ? "top-wire-endpoints" : "heuristic top edge" });
            result.MacroAnchors.Add(new MacroConnectionAnchor { Phase = "T", X = 50, Y = 80, Confidence = reliableAnchors ? 0.82 : 0.25, Source = reliableAnchors ? "top-wire-endpoints" : "heuristic top edge" });
            return result;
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

        private static void ManufacturerSlotsDetectBaseAndNumericIndexes()
        {
            System.Collections.Generic.List<MacroComponentSlot> slots = new MacroComponentSlotBuilder().Build(new[]
            {
                Var("%MANUFPART%"),
                Var("%MANUFACTURER%"),
                Var("%MANUFPART2%"),
                Var("%MANUFACTURER2%"),
                Var("%MANUFPART14%"),
                Var("%MANUFACTURER14%"),
                Var("%MANUFPART999%"),
                Var("%MANUFACTURER999%")
            });

            Equal(4, slots.Count, "slot count");
            Equal(0, slots[0].SlotIndex, "base slot index");
            Equal(2, slots[1].SlotIndex, "slot 2 index");
            Equal(14, slots[2].SlotIndex, "slot 14 index");
            Equal(999, slots[3].SlotIndex, "slot 999 index");
            Equal("%MANUFPART2%", slots[1].ReferenceVariableName, "slot 2 reference");
            Equal("%MANUFACTURER2%", slots[1].ManufacturerVariableName, "slot 2 manufacturer");
        }

        private static void ManufacturerSlotsKeepIncompleteReference()
        {
            System.Collections.Generic.List<MacroComponentSlot> slots = new MacroComponentSlotBuilder().Build(new[]
            {
                Var("%MANUFPART999%")
            });

            Equal(1, slots.Count, "slot count");
            Equal(999, slots[0].SlotIndex, "slot index");
            True(slots[0].HasReferenceVariable, "reference variable should be present");
            True(!slots[0].HasManufacturerVariable, "manufacturer variable should be missing");
        }

        private static void ManufacturerSlotsDetectNormalizedNames()
        {
            System.Collections.Generic.List<MacroComponentSlot> slots = new MacroComponentSlotBuilder().Build(new[]
            {
                Var("MANUFPART14"),
                Var("MANUFACTURER14")
            });

            Equal(1, slots.Count, "slot count");
            Equal(14, slots[0].SlotIndex, "slot index");
            Equal("MANUFPART14", slots[0].ReferenceVariableName, "reference variable");
            Equal("MANUFACTURER14", slots[0].ManufacturerVariableName, "manufacturer variable");
        }

        private static void ManufacturerSlotsKeepIncompleteManufacturer()
        {
            System.Collections.Generic.List<MacroComponentSlot> slots = new MacroComponentSlotBuilder().Build(new[]
            {
                Var("%MANUFACTURER12%")
            });

            Equal(1, slots.Count, "slot count");
            Equal(12, slots[0].SlotIndex, "slot index");
            True(slots[0].HasManufacturerVariable, "manufacturer variable should be present");
            True(!slots[0].HasReferenceVariable, "reference variable should be missing");
        }

        private static void ManufacturerSlotsIgnoreNormalMacroVariables()
        {
            System.Collections.Generic.List<MacroComponentSlot> slots = new MacroComponentSlotBuilder().Build(new[]
            {
                Var("%DESC_DISJ%")
            });

            Equal(0, slots.Count, "slot count");
        }

        private static MacroVariableAssignment Var(string name)
        {
            return new MacroVariableAssignment { Name = name, Value = string.Empty, Source = "test" };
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
