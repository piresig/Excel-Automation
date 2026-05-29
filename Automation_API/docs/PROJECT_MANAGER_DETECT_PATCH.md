# EXA Project Manager detect patch

This patch keeps Create Project and Modify Existing Project routed through the native SOLIDWORKS Electrical Project Manager, but also detects an already active project when the EXA window opens.

## Behavior

- On EXA startup, the bridge calls `application.getEwProjectCurrent(...)`.
- If a project is already open, EXA advances directly to the configurator.
- Create Project and Modify Existing Project still open the native SWE Project Manager.
- If the Project Manager closes without returning a selected ID, EXA checks the current active project again.

## Files

- `Services/ExaBridge.cs`
- `ui/app.js`
- `ui/index.html`
- `ui/style.css`
