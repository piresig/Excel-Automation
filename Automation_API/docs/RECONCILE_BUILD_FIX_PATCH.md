# Reconcile build fix patch

Correcoes sobre o patch de reconciliacao anterior:

- Remove a inclusao incorreta de `packages/.../SQLite.Interop.dll` como `None Include` no `.csproj`, que causava erro no Visual Studio porque o arquivo esta dentro da arvore do projeto.
- Corrige conflitos de DTOs `ManufacturerPartSearchRequest`/`ManufacturerPartSearchResult` entre `Automation_API.Services` e `Automation_API.Domain` no `ExaBridge.cs`.
- Adiciona `DefaultSchematicTitleBlock` em `Domain/UserConfigurations.cs`, usado pelo Page Layout Preview.

Arquivos alterados:

- `Automation_API.csproj`
- `Services/ExaBridge.cs`
- `Domain/UserConfigurations.cs`
