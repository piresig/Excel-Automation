# Patch: home restaurada + página principal nova

Este patch restaura a home visual/fluxo de entrada para a versão anterior em inglês (`Hello`, `Create Project`, `Modify Existing Project`, `Import Project`) e mantém a página principal com o novo fluxo:

- tensões de potência e comando;
- lista de circuitos/macros;
- lista de páginas calculadas;
- duplicar/remover/filtrar macros;
- executar Excel Automation.

## Observação sobre Adicionar macro

O backend tenta abrir o seletor/gerenciador de macros do SWE por API via reflexão usando `getEwDialogMacroSelector`. Isso evita erro de compilação se o SDK local tiver variação de interface. Se o método não existir nesta versão do SDK, a mensagem de erro vai listar métodos relacionados a `Macro/Dialog` encontrados no objeto `IEwApplicationX`. Nesse caso, envie essa mensagem/assinatura para mapearmos o método oficial correto sem inventar classe.

## Aplicação

1. Feche o SWE e finalize `SOLIDWORKSElectrical.exe`.
2. Substitua `Services/ExaBridge.cs`.
3. Substitua a pasta `ui` na raiz do projeto.
4. Copie a pasta `ui` para `bin\Debug\ui`.
5. Rebuild como Administrador.
