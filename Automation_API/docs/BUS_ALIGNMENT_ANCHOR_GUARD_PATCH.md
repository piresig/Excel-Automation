# Bus Alignment Anchor Guard Patch

Este patch impede que o diagnóstico `Bus wire alignment` gere uma posição sugerida deslocada quando as âncoras R/S/T da macro ainda forem provisórias/heurísticas.

Arquivos alterados:

- `Services/BusWireAlignmentDiagnosticService.cs`
- `Domain/BusWireAlignmentResult.cs`
- `ui/app.js`

## Comportamento esperado

Quando o barramento é detectado, mas as âncoras da macro ainda são provisórias:

- `SuggestedX/SuggestedY` permanecem na posição atual da macro.
- `DeltaX/DeltaY` ficam em `0`.
- `PlacementSuggestionReliable=false`.
- `HasReliableMacroAnchors=false`.
- `MacroAnchorSource=provisional/heuristic`.
- A UI mostra `Suggestion: disabled`.
- O SVG usa destaque âmbar para indicar diagnóstico, não posição final confiável.

Quando futuramente houver âncoras reais da macro com confiança >= 0.5:

- A sugestão volta a poder ser calculada.
- `PlacementSuggestionReliable=true`.

## Observação

Este patch não altera Excel Automation, não altera projeto SWE e não aplica posicionamento automático.
