# Project R/S/T SQL bus audit - warning cleanup

This patch removes the premature warning that said PageFileId could not be inferred before the SQL fallback had run.

Expected result after the SQL lookup succeeds:

- `pageFileId=28` or the resolved page id
- `pageFileIdSource=tew_file lookup + tew_line R/S/T count`
- no orange warning saying PageFileId could not be inferred

No positioning is applied by this patch.
