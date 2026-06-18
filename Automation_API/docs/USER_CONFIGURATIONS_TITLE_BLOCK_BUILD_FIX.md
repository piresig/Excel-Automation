# UserConfigurations DefaultSchematicTitleBlock build fix

Corrige erro de compilacao:

`UserConfigurations nao contem uma definicao para DefaultSchematicTitleBlock`

Alteracao:
- Adiciona `DefaultSchematicTitleBlock` em `Domain/UserConfigurations.cs`.
- Preserva o campo no default, normalize e DTO salvo.

Aplicar copiando os arquivos por cima da raiz do projeto.
