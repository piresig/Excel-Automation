# Bus alignment - applied state and phase pairing patch

## Purpose

This patch refines the experimental Bus wire alignment diagnostic/apply flow.

## Changes

- Keeps the applied bus alignment state attached to `state.busWireAlignment` after the Apply button is clicked.
- Re-renders the Bus wire alignment panel after the page layout preview refresh so the UI does not fall back to `Applied: -`.
- Adds visible badges/debug fields for:
  - `Bus used`
  - `Bus ignored`
  - `busPhasesUsed`
  - `busPhasesIgnored`
  - `busWireCountUsed`
  - `busWireCountIgnored`
- When the selected bus group has extra wires, for example `R,S,T,Phase4`, and the macro has reliable `R,S,T` anchors, placement is calculated only from the matched anchor phases.
- Extra bus candidates are reported as ignored rather than participating in the placement delta.

## Safety

- Does not execute Excel Automation.
- Does not change the SWE project directly.
- Does not create/remove pages.
- Applies only to the UI/manual position/selected placement plan.
- The diagnostic still marks that electrical connection must be validated in SWE.
