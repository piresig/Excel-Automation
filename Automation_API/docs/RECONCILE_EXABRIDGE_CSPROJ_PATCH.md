# Reconciliation patch - ExaBridge + csproj

Objetivo: alinhar o backend com as actions que `ui/app.js` ja chama, sem substituir a UI.

Arquivos alterados:

- `Services/ExaBridge.cs`
- `Automation_API.csproj`

## Actions adicionadas no ExaBridge

- `generatePageLayoutPreview`
- `diagnoseBusWireAlignment`
- `resolvePageDrawingPath`
- `discoverPageDrawingApi`
- `searchManufacturerPartLibrary`
- `getManufacturerPartLibraryFacets`
- `applyManufacturerPartFromLibrary`
- `discoverManufacturerPartApi`
- `testManufacturerPartApiCall`

## Arquivos incluidos no csproj

O `.csproj` foi atualizado para incluir todos os `.cs` existentes em `Domain` e `Services`, incluindo os DTOs e servicos de:

- Page Layout Preview
- Bus Wire Alignment
- Page Drawing Path Resolver
- Macro SVG Preview
- Manufacturer Part Library/Search/API Discovery
- RST Detection Audit

## Validacoes realizadas neste ambiente

- XML do `Automation_API.csproj`: OK
- `ui/app.js`: `node --check` OK
- Conferencia de actions chamadas pela UI versus `case` no ExaBridge: sem faltantes
- Conferencia de `Domain/*.cs` e `Services/*.cs` versus `Compile Include` no csproj: sem faltantes

Nao foi possivel rodar MSBuild/dotnet neste ambiente Linux sem toolchain .NET Framework.
