# EXA - Create Project from SWE Template Patch

This patch changes project creation from `projectManager.newEwProject(...)` to the safer SWE flow based on a project template/archive:

```csharp
projectManager.unarchive(templatePath, true, out errorCode)
application.openEwProjectID(projectId)
```

## Files included

- `Services/ExaBridge.cs`
- `ui/index.html`
- `ui/style.css`
- `ui/app.js`

## What changed

### Backend

`Services/ExaBridge.cs` now supports:

- `selectProjectTemplate`: opens a native Windows file picker for `.tewzip` / `.proj.tewzip`.
- `createProject`: receives `projectName`, `templatePath`, and `language`, creates/imports the project from the selected SWE archive/template and opens it by project ID.

### UI

Clicking **Create Project** now opens a modal asking for:

- Project name
- SWE template/archive file
- Language

The user must select a template/archive before creating the project.

## Recommended template folder

Place SWE templates/base projects here:

```txt
C:\ProgramData\SKA\AutomateExcel.Pro\templates
```

The backend opens this folder first when it exists.

## How to apply

1. Close SOLIDWORKS Electrical.
2. Kill `SOLIDWORKSElectrical.exe` in Task Manager if it is still running.
3. Copy `Services/ExaBridge.cs` into your project `Services` folder.
4. Copy the full `ui` folder into the project root.
5. Also copy the full `ui` folder into `bin\Debug\ui` while testing from Debug.
6. Rebuild Visual Studio as Administrator.
7. Open SWE and click EXA.
8. Click **Create Project**, choose a `.tewzip` template/archive, then create.

## Notes

This patch does not try to create a blank project. Blank `newEwProject()` was the source of the invalid project ID/opening errors. The intended SWE-compatible workflow is to create from a template/archive so SWE inherits structure, settings, books, pages, and libraries.
