# Patch - Botões de seleção da biblioteca

Este patch faz os botões **Selecionar macro na biblioteca** e **Selecionar peça de fabricante** abrirem seletores funcionais dentro da UI.

Por enquanto as opções são listas locais temporárias no `app.js`, mas a UI já fica preparada para substituir essas listas por dados vindos da API/banco/SOLIDWORKS Electrical.

Arquivos alterados:
- `ui/index.html`
- `ui/style.css`
- `ui/app.js`

Como aplicar:
1. Substitua a pasta `ui` do projeto.
2. Copie a mesma pasta para `bin/Debug/ui` se estiver testando direto pelo build Debug.
3. Não é necessário rebuildar C# quando só trocar HTML/CSS/JS.
4. Feche e abra novamente a janela EXA no SWE.
