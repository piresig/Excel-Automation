# Project Manager flow patch

This patch changes both start actions to use the native SOLIDWORKS Electrical Project Manager:

- Create Project opens the SWE Project Manager. The user should click New, complete the native wizard, open the new project, then close the Project Manager.
- Modify Existing Project opens the SWE Project Manager. The user should select/open an existing project, then close the Project Manager.

After the native dialog closes, the bridge resolves the selected project ID using `getSelectedProjectID`. If no selected ID is returned, it checks the current open project through `getEwProjectCurrent`. When a valid project is found, EXA advances to the configurator.

Files changed:

- Services/ExaBridge.cs
- ui/index.html
- ui/app.js
- ui/style.css included for complete UI replacement

Apply steps:

1. Close SOLIDWORKS Electrical completely.
2. Kill `SOLIDWORKSElectrical.exe` in Task Manager if it remains open.
3. Copy `Services/ExaBridge.cs` into the project `Services` folder.
4. Replace the project `ui` folder with this patch `ui` folder.
5. Copy the same `ui` folder to `bin/Debug/ui` for local Debug testing.
6. Rebuild in Visual Studio as Administrator.
