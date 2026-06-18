# Patch Etapa 3 v4 - Component names

Este patch deixa de depender apenas do MacroVariableAnalyzer para nomear os cards.

Alterações:
- Services/ExaBridge.cs: após `analyzeMacroVariables`, os slots são enriquecidos diretamente a partir do SQLite da macro.
- O enriquecimento lê `tew_component`, `tew_symbol` e `tew_buildofmaterial`, mapeando variáveis como `%MANUFACTURERn%` / `%MANUFPARTn%` para `com_tag` + `sym_blockname`.
- ui/app.js: quando a UI reconstrói slots depois de alterar variáveis/peças, preserva `displayName`, `componentTag` e `componentName` já resolvidos.

Resultado esperado na macro de teste:
- Component 1 -> DJM2 - TR-TELE002
- Component 2 -> DJM2 - TR-TELE002
- Component 4 -> K2 - TR-EL003
- Component 6 -> M2 - TR-EL092T
