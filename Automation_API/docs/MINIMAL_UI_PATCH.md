# Patch - UI mínima do AutomateExcel.Pro

Substitua a pasta `ui` atual pela pasta `ui` deste ZIP.

Objetivo:
- reduzir ao mínimo os campos do modal "Adicionar circuito";
- deixar visíveis apenas Tipo de macro, Identificação, Potência, Unidade e Descrição curta;
- manter Fases, FP, macro específica, peça, livro, página e posição dentro de "Opções avançadas";
- gerar valores automáticos temporários para macro, peça, livro, página e posição;
- preparar os botões "Selecionar macro na biblioteca" e "Selecionar peça de fabricante" para conexão futura com API/banco.

Depois de copiar:
1. Feche o SOLIDWORKS Electrical.
2. Finalize `SOLIDWORKSElectrical.exe` no Gerenciador de Tarefas.
3. Copie a pasta `ui` para a raiz do projeto e para `bin/Debug/ui` se necessário.
4. Recompile somente se os arquivos forem copiados para a raiz do projeto e o `.csproj` estiver copiando conteúdo.
5. Abra o SWE e clique em EXA.
