# Project R/S/T SQL Bus Audit

Adds a read-only diagnostic that queries the active SOLIDWORKS Electrical project SQL Server database instead of inferring R/S/T from DXF text.

## Added

- `Domain/ProjectRstSqlBusAudit.cs`
- `Services/ProjectRstSqlBusReader.cs`
- ExaBridge action: `auditProjectRstSqlBus`
- UI button: `Audit R/S/T from SQL`

## Source of truth

The diagnostic reads:

- `tew_project_data_<ProjectId>.dbo.tew_equipotential`
- `tew_project_data_<ProjectId>.dbo.tew_line`
- optional `tew_linktype`

The electrical phase is read from `tew_equipotential.equ_text`, and geometry is read from `tew_line.lin_ptstartx`, `lin_ptstarty`, `lin_ptendx`, `lin_ptendy`.

## Safety

This diagnostic is read-only. It does not run Excel Automation, does not modify SWE, and does not apply placement.
