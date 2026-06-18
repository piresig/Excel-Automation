# RST Detection Audit - projeto de teste

Este build adiciona um recurso de auditoria visual de R/S/T sem aplicar posicionamento automático.

## O que foi adicionado

- `Domain/RstDetectionAudit.cs`
- `Services/RstDetectionAuditService.cs`
- action no bridge: `auditRstDetection`
- painel na UI: `RST detection audit`
- botões:
  - `Audit macro R/S/T`
  - `Audit page R/S/T`
- preview SVG com círculos/caixas nos textos/atributos aceitos como R/S/T/L1/L2/L3
- arquivo DXF de auditoria com overlay em layer `EXA_AUDIT_RST`
- log: `%LOCALAPPDATA%\SKA\Automation_API\rst-detection-audit.log`

## Regra de segurança

Este recurso não altera o projeto SWE, não executa Excel Automation, não salva macro e não aplica posição. Ele apenas mostra onde o sistema encontrou R/S/T para validação visual.

## Uso sugerido

1. Abrir a macro desejada no EXA.
2. Clicar em `Audit macro R/S/T`.
3. Revisar o SVG e a tabela de marcadores.
4. Para a página, informar manualmente o caminho do EWG/DWG/DXF da página no campo de auditoria e clicar em `Audit page R/S/T`.
5. Abrir o `Audit DXF` gerado se quiser validar no CAD/SWE.

## Próxima etapa

Só depois de confirmar visualmente que os marcadores R/S/T estão corretos deve-se pensar em calibração de âncoras reais para alinhamento automático.
