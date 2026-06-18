# Etapa 3 - Nome real dos componentes

Arquivos alterados:
- Services/MacroVariableAnalyzer.cs
- Services/MacroComponentSlotBuilder.cs

Objetivo:
- Resolver nomes de slots de fabricante usando a relacao do SQLite da macro entre tew_symbol e tew_component.
- Exibir preferencialmente: com_tag - sym_blockname.
- Preservar fallback para Component N quando os dados nao estiverem disponiveis.

Implementacao:
- MacroVariableAnalyzer agora executa uma leitura especifica de tew_symbol LEFT JOIN tew_component antes da varredura generica.
- Quando variaveis sao encontradas em campos do componente, elas recebem ComponentTag = com_tag e ComponentName = sym_blockname.
- MacroComponentSlotBuilder agora monta DisplayName como tag + " - " + nome quando ambos existem.

Teste esperado:
- Componentes com dados no SQLite devem aparecer como, por exemplo, DJM2 - TR-TELE002.
- Variaveis gerais e selecao de manufacturer parts nao devem mudar.
- Se a macro nao tiver tew_symbol/tew_component, o fallback Component N continua funcionando.
