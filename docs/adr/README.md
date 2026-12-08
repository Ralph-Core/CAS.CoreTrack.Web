# Architecture Decision Records

Each decision gets a numbered file: `NNNN-short-title.md` (e.g. `0007-soft-delete-for-requests.md`). Copy `0000-template.md` to start a new one.

Never edit an accepted ADR. When a decision changes, write a new ADR and set the old one's status to "Superseded by NNNN".

| # | Title | Status | Date |
|---|-------|--------|------|
| [0001](0001-schema-of-record-in-references-database.md) | The schema of record lives in `references/database/` | Accepted; amended by 0008 | 2026-11-20 |
| [0002](0002-isdeleted-and-isactive-mean-availability.md) | `IsDeleted` and `IsActive` both mean "available on the frontend" | Accepted | 2026-11-20 |
| [0003](0003-ef-mapping-follows-the-schema-files.md) | EF Core mapping follows the schema files exactly | Accepted | 2026-11-20 |
| [0004](0004-module-generator-targets-coretrack-schema.md) | The module generator produces CoreTrack-shaped modules | Accepted | 2026-11-20 |
| [0005](0005-access-control-uses-the-app-schema.md) | Access control uses the `app` schema tables | Accepted; implemented | 2026-11-20 |
| [0006](0006-record-level-access-from-module-rbac.md) | Record-level access follows each module's RBAC matrix; out of scope is 404 | Accepted; amended 2026-11-26 | 2026-11-20 |
| [0007](0007-admin-role-previews-narrow-scope-and-are-read-only.md) | Admin role previews narrow scope and are read-only | Accepted | 2026-11-21 |
| [0008](0008-code-maps-the-deployed-schema-in-current.md) | Code maps the deployed schema in `references/database/Current/` (amends 0001) | Accepted | 2026-11-24 |
| [0009](0009-stored-times-are-manila-time-servers-run-utc-minus-8.md) | Every stored date and time is Manila time; the database servers run at UTC-8 | Accepted | 2026-11-24 |
| [0010](0010-who-columns-hold-the-hris-employee-id.md) | "Who" columns hold the HRIS EmployeeId; only HRIS employees change CoreTrack data | Accepted | 2026-11-24 |
| [0011](0011-team-and-employee-pickers-come-from-the-team-roster.md) | Team and employee pickers come from the Team Roster (ISS-001) | Proposed | 2026-12-09 |
