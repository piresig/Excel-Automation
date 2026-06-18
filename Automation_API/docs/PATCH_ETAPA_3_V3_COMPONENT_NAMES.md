# PATCH ETAPA 3 V3 - Component names from SQLite/BOM hints

Altera `Services/MacroVariableAnalyzer.cs` para resolver o nome/tag do componente associado às variáveis de peça de fabricante usando os vínculos reais do SQLite da macro.

Principais ajustes:
- Adiciona dicionário interno de hints `variableName -> ComponentTag/ComponentName`.
- Lê `tew_buildofmaterial` e cruza `bom_objectid` com `tew_component.com_id` e `tew_symbol.sym_com_id`.
- Mapeia variáveis como `%MANUFACTURER2%`, `%MANUFPART2%`, `%MANUFACTURER4%`, `%MANUFPART4%`, etc. para o componente correto.
- Mantém fallback por `tew_component`/`tew_symbol` já existente.
- Quando `com_tag` é variável, tenta resolver por `com_tagroot + índice da variável`, por exemplo `DJM + 2 -> DJM2`.

Teste esperado na macro enviada:
- `%MANUFACTURER1%` -> `DJM2 - TR-TELE002`
- `%MANUFACTURER2%`/`%MANUFPART2%` -> `DJM2 - TR-TELE002`
- `%MANUFACTURER4%`/`%MANUFPART4%` -> `K2 - TR-EL003`
- `%MANUFACTURER6%`/`%MANUFPART6%` -> `M2 - TR-EL092T`

