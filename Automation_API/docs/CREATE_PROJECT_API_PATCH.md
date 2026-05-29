# Patch - Create Project pela API

Este patch mantém o fluxo de criação de projeto pelo botão **Create Project**.

## Arquivos incluídos

- `Services/ExaBridge.cs`
  - altera o método `CreateProject()` para criar o projeto via `newEwProject()` e abrir pelo ID com `application.openEwProjectID(projectId)`.
  - mantém fallback para `project.open(EwOpenProjectMode.kOpenForWrite)`.
  - retorna mensagem detalhada caso a criação funcione mas a abertura falhe.

- `ui/index.html`, `ui/style.css`, `ui/app.js`
  - incluídos para facilitar a substituição/cópia da UI junto com o patch.
  - não mudam a regra de criação do projeto; a ação continua sendo `createProject`.

## Como aplicar

1. Feche o SOLIDWORKS Electrical.
2. Finalize `SOLIDWORKSElectrical.exe` no Gerenciador de Tarefas ou execute:

   ```bat
   taskkill /IM SOLIDWORKSElectrical.exe /F
   ```

3. Copie `Services/ExaBridge.cs` para a pasta `Services` do projeto.
4. Copie a pasta `ui` para a raiz do projeto.
5. Copie também a pasta `ui` para `bin\Debug\ui` enquanto estiver testando em Debug.
6. Abra o Visual Studio como Administrador.
7. Execute Clean Solution e Rebuild Solution.
8. Abra o SWE e teste o botão Create Project.

## Observação

Se o projeto for criado mas não abrir, a mensagem agora deve informar:

- Project ID
- resultado de `openEwProjectID`
- resultado de `project.open`

Esses dados ajudam a identificar se o problema é permissão, template, estado do Project Manager ou método de abertura.
