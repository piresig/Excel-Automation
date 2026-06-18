# BUS_ALIGNMENT_REAL_MACRO_ANCHORS_PATCH

Patch experimental para detectar âncoras reais R/S/T da macro no diagnóstico de Bus wire alignment.

## Objetivo

Substituir, quando possível, as âncoras provisórias no topo da macro por âncoras lidas do DXF real da macro.

## Estratégias implementadas

1. Resolver pasta da macro pelo MacroFolderResolver.
2. Localizar drawing da macro em Drawings/ ou na pasta da macro.
3. Converter EWG/DWG para DXF via OdaDxfConverter.
4. Ler DXF expandindo INSERT/BLOCK com o parser já usado no diagnóstico da página.
5. Tentar detectar âncoras por TEXT/ATTRIB/ATTDEF/MTEXT com rótulos R/S/T, L1/L2/L3, BUS_R/BUS_S/BUS_T, ANCHOR_R/ANCHOR_S/ANCHOR_T.
6. Fallback real-dxf-geometry: detectar condutores verticais principais no topo da macro.
7. Converter coordenadas da macro para coordenadas da página usando INSBASE da macro e CurrentPlacementX/Y.

## Segurança

A sugestão só fica confiável quando pelo menos 3 âncoras reais com confiança >= 0.5 são detectadas. Se a detecção falhar, o diagnóstico continua usando âncoras provisórias e mantém suggestion disabled.

## Observação

A detecção geométrica é experimental. Validar visualmente o preview antes de usar o resultado para qualquer fluxo automático de posicionamento.
