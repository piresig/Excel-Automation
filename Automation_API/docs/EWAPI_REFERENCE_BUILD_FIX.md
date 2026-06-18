# EWAPI Reference Build Fix

Este patch recria `Automation_API.csproj` e `Automation_API.sln` com resolução explícita do `EwAPI.dll`.

## Sintoma corrigido

Erros como:

- `O nome do tipo ou do namespace "EwAPI" não pode ser encontrado`
- `IEwApplicationX não pode ser encontrado`
- `EwErrorCode não pode ser encontrado`
- `O componente referenciado 'EwAPI' não foi encontrado`

## Como o projeto resolve EwAPI.dll

A propriedade `SWE_EWAPI_DLL` é resolvida nesta ordem:

1. `dll\EwAPI.dll` dentro da raiz do projeto.
2. Caminhos comuns de instalação do SOLIDWORKS Electrical.
3. Valor informado pelo MSBuild via propriedade `SWE_EWAPI_DLL`.

Se o build ainda não localizar o DLL, compile informando o caminho manualmente:

```powershell
MSBuild .\Automation_API.csproj /t:Compile /p:Configuration=ReleaseNoCom /p:Platform=x64 /p:SWE_EWAPI_DLL="C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS Electrical\bin\EwAPI.dll"
```

Ou copie `EwAPI.dll` do diretório de instalação do SOLIDWORKS Electrical para:

```text
dll\EwAPI.dll
```

## Observação

Este patch não altera a lógica do Bus Alignment, SQL R/S/T, UI ou Excel Automation. Ele corrige somente a estrutura de build e a referência `EwAPI`.
