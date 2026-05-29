# EXA - Escopo confirmado e pendencias

## Confirmado pela documentacao/API

- A API oficial do SOLIDWORKS Electrical e suportada via `EwAPI` e deve usar interfaces documentadas.
- O add-in pode obter a aplicacao ativa por `IEwInteropFactoryX.getEwApplication`.
- O projeto ativo pode ser obtido por `IEwApplicationX.getEwProjectCurrent`.
- A importacao por Excel Automation e oficialmente feita por `IEwProjectX.newEwProjectExcelAutomation`, `IEwProjectExcelAutomationX.setExcelFilePath` e `IEwProjectExcelAutomationX.doExcelAutomation`.
- O seletor de macros existe via `IEwDialogMacroSelectorX.show`.
- A selecao de pecas de fabricante existe via `IEwApplicationX.getEwDialogManufacturerPartSelector`, e o ambiente possui `IEwManufacturerPartManagerX`.
- O ambiente expõe conexao de banco por `IEwEnvironmentX.getHostname`, `getUserID` e `getPassword`, o que valida a abordagem atual de ler catalogo quando a API nao entrega um filtro suficiente.

## Confirmado pelo projeto atual

- O add-in ja registra ribbon/comando no SWE.
- O Excel Automation atual usa `Sheet1` e `Sheet2`, com dados iniciando na linha 6.
- O projeto ja seleciona macros, le variaveis, escreve no Excel e chama `doExcelAutomation`.
- O projeto ja lista circuitos, duplica, remove e edita linhas do Excel.
- O projeto ja busca catalogo de fabricantes nas bases `tew_catalog` e `tew_classification`.

## Decisoes de remodelagem

- O arquivo padrao sera sempre `exa.xlsx`.
- `Sheet1` e `Sheet2` continuam reservadas para o Excel Automation do SWE.
- Novas regras da aplicacao ficam em abas separadas:
  - `EXA_Config`: tensoes e dados globais da configuracao.
  - `EXA_Circuits`: circuitos adicionados com macro, corrente, fabricante, posicao e pagina/livro.
- Regra de negocio deve sair das telas WinForms e ir para `Domain` e `Services`.

## Ainda falta validar dentro do SWE

- Quais variaveis de macro representam tensao de comando e tensao de potencia em cada biblioteca usada pela SKA.
- Se a tensao deve ser gravada apenas no Excel Automation, em atributos do projeto, ou tambem em variaveis de macros especificas.
- Qual campo oficial da peca de fabricante representa corrente nominal para cada familia de componente.
- Regras reais de quebra automatica de pagina: limite de X/Y, espacamento entre macros e criacao de nova folha.
- Como a SKA quer versionar configuracoes: arquivo unico `exa.xlsx` com uma configuracao ativa ou multiplas configuracoes dentro do mesmo arquivo.

## Fontes principais

- SOLIDWORKS Electrical API Getting Started 2026: https://help.solidworks.com/2026/English/api/sldworkselecapihelp/index.html?id=a770fcc622964db5b797587e6a7517a5
- IEwProjectExcelAutomationX 2026: https://help.solidworks.com/2026/English/api/sldworkselecapihelp/interface_i_ew_project_excel_automation_x.html
- IEwProjectX 2026: https://help.solidworks.com/2026/English/api/sldworkselecapihelp/interface_i_ew_project_x.html
- IEwApplicationX 2026: https://help.solidworks.com/2026/English/api/sldworkselecapihelp/interface_i_ew_application_x.html
- IEwEnvironmentX 2025/2026: https://help.solidworks.com/2025/English/api/sldworkselecapihelp/interface_i_ew_environment_x.html
