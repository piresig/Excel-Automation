# Motor starter feeder pattern diagnostic

## SQL R/S/T data already available

`ProjectRstSqlBusReader` reads the active project database `tew_project_data_<ProjectId>` and requires:

- `dbo.tew_line`
- `dbo.tew_equipotential`
- optionally `dbo.tew_linktype`
- optionally `dbo.tew_file` to infer the current page file id when the payload does not provide it

The R/S/T identity comes from `tew_equipotential.equ_text IN ('R', 'S', 'T')`, joined with `tew_line.lin_equ_id = tew_equipotential.equ_id`.

Fields currently extracted:

- line/page: `lin_id`, `lin_fil_id`, `lin_mes_id`, `lin_handle`
- coordinates: `lin_ptstartx`, `lin_ptstarty`, `lin_ptendx`, `lin_ptendy`
- electrical identity: `lin_equ_id`, `equ_id`, `equ_text`
- styling/metadata: `equ_color`, `equ_sectionorgauge`, `lin_lty_id`, `lin_linetype`, `lin_txtwire`
- link type: `lty_name`, `lty_color`, `lty_wireformula`, `lty_sectionorgauge`

No component origin/destination fields are currently extracted by this reader. The diagnostic reports those as empty instead of inventing data.

## SQL to geometry relationship

The SQL reader already returns segment coordinates from `tew_line`, so R/S/T page geometry can be obtained without relying on loose text labels in DXF. It filters by `lin_fil_id` when a page file id is known.

When `PageFileId` is missing, the reader attempts to infer it from:

- payload `pageFileId`
- numeric token in `pageDwgPath`
- `tew_file` metadata matched against page tag/mark/name
- highest R/S/T segment count among matching `tew_file.fil_id` candidates

`BusWireAlignmentDiagnosticService` now treats SQL R/S/T as authoritative when at least three SQL candidates are available. In that case it skips page DXF resolver/conversion as the primary bus source to avoid false positives from another drawing path. DXF remains useful for page preview and for cases where SQL is unavailable.

## Macro pattern findings

The existing macro-side diagnostic reads macro drawings via `MacroFolderResolver`, ODA conversion when needed, and DXF parsing. It prefers geometry-based anchors:

- vertical conductor segments
- in the top band of the macro drawing
- top endpoints as R/S/T incoming anchors
- ordered left-to-right for R/S/T

If that fails, it can fall back to R/S/T or L1/L2/L3 text/attribute labels and nearest vertical conductor endpoints. If neither is reliable, it marks anchors as provisional and disables reliable automatic placement.

## Recommended placement rule

Only suggest deterministic placement when:

- current page R/S/T is complete;
- phases are ordered R, S, T in the detected feeder set;
- spacing is consistent within tolerance;
- there is a single unambiguous R/S/T set, or the user confirms the set;
- macro R/S/T anchors come from real DXF conductor endpoints, not provisional top-edge heuristics;
- all three macro anchors match page phases;
- calculated X/Y remains inside the usable page area.

Recommended formula:

```text
For each matched phase:
    deltaX = pagePhaseX - macroAnchorX
    deltaY = pagePhaseY - macroAnchorY

If deltaY spread is within tolerance and all three phases match:
    suggestedX = currentPlacementX + representativeDeltaX
    suggestedY = currentPlacementY + representativeDeltaY
Else:
    diagnostic only; do not apply automatically.
```

Automatic apply should stay disabled unless confidence is high and there are no multiple R/S/T sets.

## New diagnostic action

Bridge action:

```text
diagnoseMotorStarterFeederPattern
```

It returns:

- `detectedPhases`
- `pattern`
- `macroPattern`
- `suggestedRule`
- `warnings`
- `logs`

It writes:

```text
%LOCALAPPDATA%\SKA\Automation_API\motor-starter-pattern-diagnostic.log
```

The action is read-only and does not apply placement.

## SQL bus placement and macro export anchor

The Excel Automation export writes `CircuitConfiguration.PositionX` and `PositionY` directly to `#mac_posx` and `#mac_posy`. Existing automatic placement calculates those values as an export insertion position, then predicts the occupied box as:

```text
predictedBox = exportPosition + offsetFromInsertion
```

For `Partida Direta` / `MacroId = 54`, the current geometry cache reports a 15 x 195 box, `Insertion base = 230,270`, and a placement hint at `X=202.5,Y=257.5` with predicted box `202.5,62.5 - 217.5,257.5`. That means the value written to `#mac_posx/#mac_posy` is the project export position used by the placement hint, not the raw insertion base. The raw insertion base remains useful diagnostic data, but it is not the point currently exported by this add-in.

The first SQL bus rule used:

```text
Position = pageAnchor + offset
```

That aligned the export position itself with the R phase/center anchor, which is insufficient when the desired macro point is inside the macro box. Later visual validation clarified a simpler fact for `Partida Direta / MacroId = 54`: the macro export insertion point is already the R input endpoint.

The simplified SQL rule for `Partida Direta / MacroId = 54` is now:

```text
RuleName = HorizontalBusRInsertionPointRule
finalPositionX = ProjectR.X + UserOffsetX
finalPositionY = ProjectR.Y + UserOffsetY
```

For the calibrated macro:

```text
MacroId 54 / Partida Direta
AnchorRule = MacroInsertionPointIsR
MacroR.RelativeX = 0
MacroR.RelativeY = 0
InsertionPointRole = R endpoint
DefaultOffsetX = 0
DefaultOffsetY = 0
```

`ProjectR.Y` comes directly from SQL R main horizontal (`R.Y = 269.85` in the real sample). `ProjectR.X` is the chosen layout column for the macro R insertion point and must remain within `R.XMin - R.XMax`. The current implementation preserves the validated R layout column and warns if that column falls outside the R bus horizontal range.

With the real R/S/T sample:

```text
ProjectR.X = 202.945
ProjectR.Y = 269.85
UserOffsetX/Y = 0,0

FinalPositionX = 202.945
FinalPositionY = 269.85
PositionX = 203
PositionY = 270
```

This eliminates the need to calibrate `MacroR.RelativeX/Y` for positioning this macro. S/T still depend on the fixed internal geometry of the macro and can be shown as validation, but they do not move the macro.

When `Quantity > 1`, SQL bus placement does not use the old `SelectedPlacementPlan`. The calculator creates a SQL bus quantity plan from the same first insertion point:

```text
Instance 1: PositionX = ProjectR.X + UserOffsetX
Instance 2: PositionX = ProjectR.X + SpacingX + UserOffsetX
Instance 3: PositionX = ProjectR.X + 2 * SpacingX + UserOffsetX
PositionY = ProjectR.Y + UserOffsetY
```

For `MacroId=54`, `SpacingX = 25` from the macro-specific SQL bus quantity spacing configuration. That value represents the 15-unit macro width plus a 10-unit margin. Each instance is validated against the R bus range (`R.XMin <= PositionX <= R.XMax`). If any instance falls outside the R bus horizontal range, the diagnostic marks `QuantityPlanAllInsideRBusRange = false` and saving without explicit SQL fallback is blocked before Excel Automation export.

The Excel Automation export consumes `QuantityPlan` and writes one row per instance, with each row writing its own `#mac_posx/#mac_posy`. The saved circuit keeps `Quantity`, `PlacementStrategy=sql-bus-alignment`, `PlacementSource=sql-server`, the SQL diagnostic JSON, and the first instance in `PositionX/PositionY`.

Earlier diagnostic attempts observed imported macro conductors at:

```text
R: 203,218 -> 203,258
S: 208,218 -> 208,253
T: 213,218 -> 213,248
```

Against the SQL bus lines:

```text
R bus Y = 269.85
S bus Y = 264.85
T bus Y = 259.85
```

That `DefaultOffsetY=12` value is no longer part of the main rule for `MacroId=54`, and neither are `MacroR.RelativeX=3` / `MacroR.RelativeY=-24`. The manual UI offset remains available for fine tuning.

The diagnostic returns:

- `PageAnchorX` / `PageAnchorY`
- `ProjectRX` / `ProjectRY`
- `InsertionPointRole`
- `MacroRRelativeX` / `MacroRRelativeY`
- `MacroSRelativeX` / `MacroSRelativeY`
- `MacroTRelativeX` / `MacroTRelativeY`
- `DefaultOffsetX` / `DefaultOffsetY`
- `UserOffsetX` / `UserOffsetY`
- `FinalPositionX` / `FinalPositionY`
- `PositionX` / `PositionY`
- `Quantity`
- `QuantitySpacingX` / `QuantitySpacingSource`
- `QuantityPlan`
- `QuantityPlanAllInsideRBusRange`
- `DeltaR` / `DeltaS` / `DeltaT`
- `AnchorRuleName`
- `MacroAnchorSource`

Additional macro calibrations can be added in `MacroPlacementAnchorResolver`. Unknown macros keep `LegacyPageAnchor` with `0,0`, preserving the previous SQL behavior until a macro-specific anchor is known.

## Imported macro anchor calibration

The diagnostic action:

```text
calibrateSqlBusMacroAnchors
```

measures the actual R/S/T endpoints created by SWE after import. It is read-only and does not update `MacroPlacementAnchorResolver`.

In the UI, use:

```text
Bus wire alignment diagnostic > Calibrate imported SQL anchors
```

The button id is `calibrateSqlMacroAnchorsBtn`. The UI chooses an imported SQL circuit first from the selected row, then from the latest imported circuit matching the current macro, page, `PlacementStrategy=sql-bus-alignment`, `PlacementSource=sql-server`, and `ImportStatus=Imported`.

Inputs:

- `ProjectId`
- `PageFileId` / `PageMark`
- `CircuitId` or explicit `PositionX` / `PositionY`
- `MacroId` / `MacroName`
- optional `MacroWidth`, `MacroHeight`, and tolerances

The action reads the same SQL source as the R/S/T bus audit (`tew_line + tew_equipotential`) and filters candidate macro segments by:

- same page `lin_fil_id`;
- phase R/S/T;
- vertical geometry (`abs(dx)` within tolerance and minimum vertical length);
- X inside or near the exported macro box;
- Y inside or near the exported macro box;
- horizontal main bus lines are ignored.

If no complete R/S/T set is found, the backend runs a fallback SQL read for vertical segments near the exported macro box without requiring `equ_text IN ('R','S','T')`. When three compatible verticals are found, they are classified by X order:

```text
leftmost = R
middle = S
rightmost = T
```

The result marks `DetectionSource = sql:near-macro-vertical-segments-x-order` and returns a warning that X-order classification was used.

For each phase, the selected endpoint is the upper endpoint of the chosen vertical segment:

```text
chosenEndpointY = max(startY, endY)
```

Then the measured relative anchors are calculated from the exported Excel Automation position:

```text
MacroR.RelativeX = REndpoint.X - PositionX
MacroR.RelativeY = REndpoint.Y - PositionY
```

The result compares current configured anchors against measured SQL geometry and returns a recommendation such as:

```text
Recommended MacroId=54 anchors:
R=...
S=...
T=...
```

If the measured values differ materially from the configured hardcoded anchors, the action returns:

```text
Hardcoded macro anchors do not match imported SQL geometry.
```

The log is written to:

```text
%LOCALAPPDATA%\SKA\Automation_API\sql-bus-anchor-calibration.log
```

## SQL bus quantity optimization

For `sql-bus-alignment` with `MacroId = 54 / Partida Direta`, the validated connection rule remains:

```text
RuleName = HorizontalBusRInsertionPointRule
InsertionPointRole = R endpoint
PositionY = ProjectR.Y
```

For `Quantity > 1`, the exported rows are now planned with a compact-center quantity planner instead of using a fixed left-to-right repetition from the first point only. The planner computes an available X range from the R/S/T overlap and the R bus range, applies a side margin, chooses a balanced spacing bounded by the macro preferred spacing, and centers the group inside the available range.

Diagnostic fields include:

- `QuantityOptimizationMode`
- `QuantityAvailableStartX` / `QuantityAvailableEndX`
- `QuantityGroupStartX` / `QuantityGroupEndX`
- `QuantityGroupWidth`
- `QuantityMinSpacingX`
- `QuantityPreferredSpacingX`
- `QuantitySpacingX`
- `QuantityPlan`

Excel Automation still receives one row per planned instance, each with its own `#mac_posx` / `#mac_posy`. The connection rule is not changed by the quantity planner.

## SQL bus quantity overflow split

For `Partida Direta / MacroId = 54`, the validated rule remains `HorizontalBusRInsertionPointRule`: the Excel Automation export position is the R insertion point and `PositionY` is the SQL R bus Y.

When `Quantity > 1`, the SQL bus quantity plan first uses `compact-center` inside the usable R/S/T overlap. If the requested quantity does not fit on the current R bus range, the plan now switches to:

```text
QuantityOptimizationMode = compact-center-split-pages
QuantityOverflowMode = split-to-next-page
```

The first group is exported to the selected/current page. Remaining groups are exported as continuation pages, with each page using a compact-center plan inside the same R bus window and preserving the R insertion-point connection rule.

The exported Excel Automation rows contain one row per instance, including continuation page tags/descriptions for instances that overflow to the next page(s). This is specific to the SQL bus placement plan and does not re-enable the legacy `SelectedPlacementPlan` from generic SmartPlacement.

## SQL bus quantity overflow target selection

For `sql-bus-alignment` with `HorizontalBusRInsertionPointRule`, the user can now choose how quantity overflow is handled when not all `Partida Direta` instances fit in the current R bus range.

Supported modes:

- `current-page-only`: blocks the save/export when the quantity does not fit in the current R bus range.
- `split-to-next-page`: fills the current page and sends the remainder to the next available project page of the same file type when available; otherwise it uses the next page mark as a continuation page.
- `split-to-selected-page`: fills the current page and sends the remainder to the selected overflow target page.

The R insertion point rule is unchanged: each instance still uses the macro insertion point as the R endpoint and keeps `PositionY = R.Y`. The selected/next page option affects only which `PageMark`, `PageTag`, `PageDescription`, and Excel Automation row target are used for overflow instances.

## SQL quantity visual minimum spacing patch

For `MacroId=54 / Partida Direta`, SQL bus quantity planning must use a visual module spacing, not only the macro insertion-anchor width. The R insertion point remains the connection anchor, but quantity capacity and split-page planning now enforce a minimum horizontal spacing of 55 drawing units for each starter module. This applies to the current page and to split continuation pages, including selected target pages.
