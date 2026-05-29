# Patch - Pagina principal EXA orientada por API do SWE

Este patch remodela a pagina principal para trabalhar como gerenciador do Excel Automation, reduzindo preenchimento manual.

## Arquivos alterados

- `Services/ExaBridge.cs`
- `ui/index.html`
- `ui/style.css`
- `ui/app.js`

## Acoes implementadas

- Salvar tensao de potencia e tensao de comando no arquivo EXA (`EXA_Config`).
- Adicionar macro usando o seletor oficial do SOLIDWORKS Electrical: `IEwApplicationX.getEwDialogMacroSelector` + `IEwDialogMacroSelectorX.show`.
- Adicionar multiplas macros usando o mesmo seletor do SWE e quantidade informada pelo usuario.
- Remover macros selecionadas da planilha EXA.
- Remover todas as macros da planilha EXA.
- Duplicar macros selecionadas.
- Filtrar macros por texto na lista.
- Executar Excel Automation usando a API atual do projeto.
- Exibir agrupamento logico de paginas com as macros que serao criadas.

## O que nao foi inventado

- Nao foi criado seletor proprio fake de macros.
- Nao foi criado seletor fake de pecas de fabricante.
- Nao foi gravada tensao diretamente em propriedades especificas do projeto SWE, pois ainda falta definir o mapeamento oficial dos campos/variaveis do cliente.

## Limite atual conhecido

O seletor oficial de macros retorna IDs de macros. Este patch grava o ID real retornado pelo SWE e usa o nome `Macro ID <id>` enquanto nao houver metodo confirmado para ler nome/descricao da macro a partir do ID.

Para enriquecer automaticamente `Nome da macro` e `Descricao`, precisamos confirmar no Object Browser/SDK qual interface deve ser usada para localizar macro por ID e ler seus metadados.
