# EXA - Home Detect Open Project Fix

Este patch mantém a homepage anterior e a página principal nova, mas corrige a detecção de projeto aberto.

Correção principal em `Services/ExaBridge.cs`:

1. Continua tentando `IEwApplicationX.getEwProjectCurrent`.
2. Se não retornar projeto, enumera `IEwProjectManagerX.getEwProjectArray`.
3. Para cada projeto, chama `IEwApplicationX.isEwProjectOpened(projectId)`.
4. Quando encontra um projeto aberto, chama `IEwApplicationX.setEwProjectCurrent(projectId)` e libera a UI para a página principal.
5. Como fallback, tenta `IEwApplicationX.getEwDocumentCurrent` e getters de projeto por reflexão.

Também ajusta `ui/app.js` para tentar autodetectar o projeto por até 12 segundos ao abrir o EXA.

Aplicação:

1. Feche o SOLIDWORKS Electrical.
2. Finalize `SOLIDWORKSElectrical.exe` no Gerenciador de Tarefas.
3. Substitua `Services/ExaBridge.cs`.
4. Substitua a pasta `ui` na raiz do projeto.
5. Copie a pasta `ui` para `bin\Debug\ui`.
6. Rebuild como Administrador.
