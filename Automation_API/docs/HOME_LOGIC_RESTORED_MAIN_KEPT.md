# EXA patch - home layout preserved, project detection restored

This patch keeps the previous home page layout and keeps the new main page flow.

Fix applied in `ui/app.js`:

- The home screen now auto-checks for an already opened SWE project when EXA starts.
- After Create Project / Modify Existing Project / Import Project, EXA keeps polling the SWE Project Manager and the current project.
- EXA only leaves the home screen when a real project is detected (`projectDetected`, `projectId`, or `sweProject.opened`).
- Waiting responses from the Project Manager are no longer treated as successful project detection.

Apply:

1. Close SOLIDWORKS Electrical.
2. Kill `SOLIDWORKSElectrical.exe` if still running.
3. Replace `Services/ExaBridge.cs`.
4. Replace the `ui` folder in the project root.
5. Copy the same `ui` folder to `bin/Debug/ui` for development tests.
6. Rebuild as Administrator.
