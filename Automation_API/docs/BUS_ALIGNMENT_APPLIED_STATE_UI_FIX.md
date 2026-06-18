# Bus Alignment Applied State UI Fix

This patch fixes the UI lifecycle for the Bus wire alignment diagnostic action panel.

## Changes

- Renders the `Apply bus alignment suggestion` action from `renderBusWireAlignment`, not only from page-layout preview refresh.
- Keeps the button/action panel visible after a bus diagnostic result.
- Stores applied bus alignment metadata in `state.busWireAlignment` and `state.appliedBusWireAlignment`.
- Re-renders the diagnostic panel after page preview refresh, so `Applied` does not revert visually.
- Shows applied coordinates in the badge: `Applied: yes (X / Y)`.
- Changes the button label to `Reapply bus alignment suggestion` after a suggestion has been applied.

## Scope

No backend/SWE/Excel Automation behavior is changed. This is a UI state fix only.
