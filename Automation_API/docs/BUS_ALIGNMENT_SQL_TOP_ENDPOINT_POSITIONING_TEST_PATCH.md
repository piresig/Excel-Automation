# Bus alignment - SQL bus + top-wire endpoint positioning test

Este patch foi aplicado sobre o ZIP atual recebido e mantém a estratégia segura para testes de posicionamento:

1. A identidade e a posição dos barramentos R/S/T da página vêm primeiro do SQL Server do projeto (`tew_line + tew_equipotential`).
2. Se o SQL R/S/T for encontrado, o resolvedor/conversor DXF da página é ignorado para evitar falso positivo de outra pasta/projeto.
3. A macro é analisada pelo DXF da própria macro, usando os endpoints superiores dos condutores verticais como anchors.
4. O diagnóstico calcula o deslocamento vertical (`deltaY`) entre os endpoints superiores da macro e os barramentos SQL.
5. A sugestão só fica confiável se os deltas R/S/T forem consistentes dentro da tolerância configurada.
6. Nada é importado automaticamente no SWE.

Arquivos alterados/novos neste patch:

- `Automation_API.csproj`
- `Automation_API.sln`
- `Domain/BusWireAlignmentResult.cs`
- `Services/BusWireAlignmentDiagnosticService.cs`
- `ui/app.js`
- `docs/BUS_ALIGNMENT_SQL_TOP_ENDPOINT_POSITIONING_TEST_PATCH.md`

Validações feitas no ambiente do ChatGPT:

- XML do `.csproj`: OK
- `node --check ui/app.js`: OK

Compilação MSBuild/.NET Framework não foi executada neste ambiente.

## Resultado esperado no diagnóstico

Quando `diagnoseBusWireAlignment` for executado em uma página com R/S/T no SQL, o painel deve mostrar algo como:

- `Bus source: sql-server tew_line + tew_equipotential`
- `SQL page: <lin_fil_id>`
- `SQL segments: 6`
- `Anchor source: top-wire-endpoints`
- `DeltaY spread: <valor>`
- `DeltaY: consistent` ou `DeltaY: check`

Se `DeltaY: consistent`, a sugestão de Y é matematicamente coerente para o teste de posicionamento.
Se `DeltaY: check`, o sistema bloqueia a sugestão confiável e mostra os deltas por fase para análise.
