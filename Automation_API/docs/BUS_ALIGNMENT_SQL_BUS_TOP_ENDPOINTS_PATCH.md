# Bus alignment: SQL bus source + top-wire macro endpoints

## Objetivo

Este patch troca a fonte principal dos barramentos R/S/T da pagina para SQL Server do projeto (`tew_project_data_<ProjectId>.dbo.tew_line` + `tew_equipotential`) e muda a prioridade das ancoras da macro para endpoints superiores dos condutores verticais.

## Arquivos alterados

- `Domain/BusWireAlignmentRequest.cs`
- `Domain/BusWireAlignmentResult.cs`
- `Services/BusWireAlignmentDiagnosticService.cs`
- `Services/ExaBridge.cs`
- `ui/app.js`

## Mudancas principais

1. `diagnoseBusWireAlignment` recebe `projectId`, `pageFileId` e `pageMark` no payload.
2. `ExaBridge` preenche `ProjectId` pelo projeto ativo quando a UI nao enviar.
3. `BusWireAlignmentDiagnosticService` tenta carregar R/S/T da pagina por SQL usando `ProjectRstSqlBusReader`.
4. Quando o SQL retorna R/S/T da pagina, o diagnostico usa esses segmentos como `WireCandidates` e marca `BusSource=sql-server tew_line + tew_equipotential`.
5. O DXF da pagina continua sendo lido para diagnostico/preview, mas deixa de ser fonte primaria da identidade eletrica R/S/T quando o SQL esta disponivel.
6. A deteccao de ancoras da macro agora prioriza `top-wire-endpoints`: segmentos verticais da macro e seus maiores valores de Y.
7. A conversao das ancoras da macro usa a insertion base fornecida pela geometria da macro/request, evitando deslocamentos causados por insertion base reportada pelo DXF.
8. Para bus SQL, o calculo usa coordenadas raw SQL e nao tenta `flipped-y`.

## Resultado esperado

No painel Bus wire alignment diagnostic:

- `Bus source: sql-server tew_line + tew_equipotential`
- `SQL page: <lin_fil_id>`
- `SQL segments: 6` ou equivalente
- `Anchor source: top-wire-endpoints`
- `Coord: sql-server`

Se o calculo couber na area util, `Suggestion: reliable`; se nao couber, permanece desabilitado com warning claro.

## Observacao

Este patch ainda nao executa Excel Automation automaticamente. Ele apenas melhora a base tecnica do diagnostico de alinhamento.
