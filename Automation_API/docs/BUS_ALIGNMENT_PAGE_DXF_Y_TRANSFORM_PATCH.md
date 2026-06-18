# Bus alignment - page DXF Y transform fallback

This patch fixes a failure mode where the page drawing DXF coordinate system is inverted or offset relative to the Excel Automation insertion coordinate system.

Observed case:

- Page DXF and bus wires were detected correctly.
- Macro anchors were detected from DXF text.
- Raw bus Y coordinates produced an out-of-usable-area suggestion.
- The UI correctly blocked the apply action, but the diagnostic could not recover.

Change:

- The diagnostic now evaluates two page-DXF coordinate modes for Y:
  - `raw`
  - `flipped-y`, using the parsed page DXF max Y as the transform base.
- If raw Y produces an out-of-area placement but flipped Y fits, the diagnostic uses flipped-y and marks the suggestion reliable with lower confidence.
- The SVG preview draws bus wires in the selected coordinate mode so the diagnostic matches the suggestion.
- The UI shows the selected coordinate mode as a badge and in details.

Safety:

- If neither raw nor flipped-y fits the usable area, the suggestion remains disabled.
- Excel Automation is not executed automatically.
- User still has to click Apply bus alignment suggestion and then review before Add Macro.
