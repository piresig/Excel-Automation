# Bus alignment out-of-area guard

This patch prevents the Apply bus alignment flow from accepting a calculated placement that moves the macro bounding box outside the usable area.

Why: the first real-anchor test found R/S/T text anchors, but the computed suggested Y moved the macro outside the page. This means the detected text anchors are not yet safe to treat as the final electrical connection endpoints for automatic placement.

Changes:
- BusWireAlignmentDiagnosticService validates the suggested bounding box using offsetMin/offsetMax against usable area.
- If the suggested bbox is outside the usable area, the service resets SuggestedX/Y to the current placement and sets PlacementSuggestionReliable=false.
- UI sets manual X/Y inputs to step=any when applying a suggestion, avoiding browser validation failures with decimal positions.
