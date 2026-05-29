# EXA Project Manager Monitor Patch

Este patch altera o fluxo inicial para que `Create Project` e `Modify Existing Project` abram o Gerenciador de Projetos nativo do SOLIDWORKS Electrical e mantenham o EXA monitorando a seleção/abertura do projeto.

## O que muda

- `Create Project` abre o Project Manager nativo e aguarda o usuário criar/abrir um projeto.
- `Modify Existing Project` abre o Project Manager nativo e aguarda o usuário selecionar/abrir um projeto.
- A ponte C# mantém a referência do diálogo e consulta `getSelectedProjectID()` repetidamente.
- Se a seleção não vier pelo diálogo, tenta detectar o projeto atual via `getEwProjectCurrent()`.
- Para criação, também compara a lista de projetos antes/depois via `getEwProjectArray()` para detectar projetos recém-criados.

## Como aplicar

1. Feche o SOLIDWORKS Electrical.
2. Finalize `SOLIDWORKSElectrical.exe` no Gerenciador de Tarefas.
3. Substitua `Services/ExaBridge.cs`.
4. Substitua a pasta `ui` na raiz do projeto.
5. Copie a pasta `ui` também para `bin/Debug/ui`.
6. Recompile o projeto no Visual Studio como Administrador.
7. Abra o SWE, clique em EXA e teste Create/Modify.

## Observação

Se o projeto já está aberto na árvore, mas a API não expõe como projeto atual, use o Project Manager nativo, selecione o projeto e mantenha-o selecionado/aberto por alguns segundos. O EXA passa a consultar a seleção enquanto o diálogo está ativo.
