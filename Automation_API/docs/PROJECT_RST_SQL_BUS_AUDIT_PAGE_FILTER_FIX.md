# Project R/S/T SQL Bus Audit - page filter fix

This patch fixes the SQL R/S/T bus audit payload and backend page filtering.

## Changes

- `ui/app.js`
  - Sends `pageMark`, `pageFileType`, `pageTag`, `pageName`, and explicit `fileId/pageFileId` when available.
  - Stops using the old bus-alignment project-folder-scan path as the primary source for SQL audit page filtering.
  - Displays `pageFileIdSource` in badges and debug details.

- `Services/ProjectRstSqlBusReader.cs`
  - Resolves `PageFileId` in this order:
    1. explicit payload `pageFileId`
    2. numeric drawing filename from `pageDwgPath`
    3. SQL lookup in `dbo.tew_file` using selected page tag/mark/name and file type
  - If multiple candidates match, chooses the one with the highest R/S/T segment count in `tew_line`.
  - Keeps SQL audit read-only.

- `Services/ExaBridge.cs`
  - Adds `fileId/pageFileId` to `getProjectPages()` output when the SWE API exposes a readable file id.

- `Domain/ProjectRstSqlBusAudit.cs`
  - Adds fields for `PageMark`, `PageFileType`, and `PageFileIdSource`.

## Goal

The audit should filter `tew_line.lin_fil_id` by the selected project page instead of returning all R/S/T rows from the project database.

Expected result:

```text
DB: tew_project_data_13
Page file: 28
File source: tew_file lookup + tew_line R/S/T count
Segments: 6 (or the exact count on the selected drawing)
```

No automatic placement is performed by this patch.
