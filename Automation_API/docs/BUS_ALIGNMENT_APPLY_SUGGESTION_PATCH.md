# Bus alignment apply suggestion patch

This patch adds the first safe application step for the Bus wire alignment diagnostic.

## Behavior

When `diagnoseBusWireAlignment` returns:

- `placementSuggestionReliable=true`
- `hasReliableMacroAnchors=true`
- valid `suggestedX` / `suggestedY`

The UI shows an `Apply bus alignment suggestion` button.

Clicking the button:

1. enables manual position;
2. writes the suggested X/Y into `modalPositionX` and `modalPositionY`;
3. stores a single selected placement plan item with `placementMode=bus-alignment`;
4. refreshes the page layout preview using the manual position;
5. does not run Excel Automation;
6. does not alter the SWE project;
7. does not automatically save the macro.

The user must still review the preview and click Add Macro/Save.

## Safety rules

The button remains disabled if the diagnostic suggestion is not reliable or if the macro anchors are still provisional.

For this first version, applying bus alignment supports only one macro at a time. Sequential placement along the bus is intentionally left for the next step.
