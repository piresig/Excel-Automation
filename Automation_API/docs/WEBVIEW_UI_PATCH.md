# Patch de UI moderna com WebView2

Este pacote troca a entrada visual do add-in para uma tela HTML/CSS/JS hospedada em WebView2.

## Arquivos adicionados

- `Comandos/Frm_ExaWebHost.cs`
- `Services/ExaBridge.cs`
- `ui/index.html`
- `ui/style.css`
- `ui/app.js`

## Arquivos alterados

- `Comandos/Frm_Start.cs`
- `Comandos/AppPaths.cs`
- `Automation_API.csproj`
- `packages.config`

## Como aplicar

1. Feche o SOLIDWORKS Electrical.
2. Confirme no Gerenciador de Tarefas que `SOLIDWORKSElectrical.exe` não está rodando.
3. Copie os arquivos deste ZIP por cima dos arquivos do projeto.
4. No Visual Studio, restaure os pacotes NuGet.
5. Instale/garanta o runtime do Microsoft Edge WebView2 nas máquinas dos usuários.
6. Recompile como Administrador.
7. Abra o SWE e clique em EXA.

## Observação

A UI nova já salva projeto/circuitos no Excel padrão em `ProgramData` e chama a importação do SWE.
A seleção nativa de macros/peças na biblioteca do SWE ainda deve ser conectada em etapa posterior, porque depende de mapear os métodos EwAPI disponíveis para essas bibliotecas no ambiente instalado.
