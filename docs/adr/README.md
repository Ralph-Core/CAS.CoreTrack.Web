# Architecture Decision Records

Each decision gets a numbered file: `NNNN-short-title.md` (e.g. `0007-soft-delete-for-requests.md`). Copy `0000-template.md` to start a new one.

Never edit an accepted ADR. When a decision changes, write a new ADR and set the old one's status to "Superseded by NNNN".

| # | Title | Status | Date |
|---|-------|--------|------|
| [0001](0001-schema-of-record-in-references-database.md) | The schema of record lives in `references/database/` | Accepted | 2026-11-20 |
| [0002](0002-isdeleted-and-isactive-mean-availability.md) | `IsDeleted` and `IsActive` both mean "available on the frontend" | Accepted | 2026-11-20 |
| [0003](0003-ef-mapping-follows-the-schema-files.md) | EF Core mapping follows the schema files exactly | Accepted | 2026-11-20 |
| [0004](0004-module-generator-targets-coretrack-schema.md) | The module generator produces CoreTrack-shaped modules | Accepted | 2026-11-20 |
| [0005](0005-access-control-uses-the-app-schema.md) | Access control uses the `app` schema tables | Accepted; implemented | 2026-11-20 |
| [0006](0006-record-level-access-from-module-rbac.md) | Record-level access follows each module's RBAC matrix; out of scope is 404 | Accepted | 2026-11-20 |
| [0007](0007-admin-role-previews-narrow-scope-and-are-read-only.md) | Admin role previews narrow scope and are read-only | Accepted | 2026-11-21 |
