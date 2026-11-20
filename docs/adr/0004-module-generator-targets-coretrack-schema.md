# 0004. The module generator produces CoreTrack-shaped modules

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ralph Magat

## Context

`tools/generate-module.mjs` wrote a `dbo`, snake_case module with an `Id` key and
`IsActive` soft delete. It read `db/seed/` to number its SQL script and failed outright
once that folder moved to `references/template/db/` (ADR 0001). Its output also
contradicted ADRs 0002 and 0003. `remove-module.mjs` and `verify-templates.mjs` made
the same assumptions.

## Decision

The generator, its templates and both companion scripts follow CoreTrack's database.

- **`--schema=<schema>` is required.** The table is `<schema>.<Entities>`, with
  PascalCase columns and an `<Entity>Id` key.
- **Overrides.** `--table-name` and `--key` override the table and key, so class names
  stay unique across schemas (`PipSignature` → `pip.Signatures` / `SignatureId`).
- **Entities** use the column names as property names, key included, and don't
  inherit `BaseEntity` (ADR 0003).
- **Availability** is `IsDeleted` (ADR 0002). Services read through one available-rows
  query; delete sets `IsDeleted = true`; the uniqueness guard and the filtered index
  both use `IsDeleted = 0`. The client has no status column, and its confirm dialog
  says "Delete".
- **Audit columns.** Generated entities implement the new `IAuditableRecord`
  (`Domain/Common`), whose `CreatedBy`/`UpdatedBy` are `int?`, matching the INT
  columns. `AuditableEntityInterceptor` stamps it with `ICurrentUser.UserId`.
  `IAuditableEntity` (string) is unchanged, so the template's own tables keep working.
- **Permission codes** are all lowercase (`purchaseorder.view`), like the
  `app.Permissions` catalog.
- **The SQL draft** goes to `references/database/Sql/Generated/<schema>.<Entities>.sql`.
  It guards the schema, the table and the filtered unique index. It seeds the four
  permission codes, an ADMIN grant, the menu row and its ADMIN menu grant into the
  `app.*` tables (ADR 0005). It is folded into the module's `<Module>_Schema.sql`
  before it is run.
- **`verify-templates.mjs`** generates the probe with `--schema=probe`. It also checks
  the schema-qualified mapping, that no column is snake_case, the available-rows
  reads and filter, and the SQL draft.

## Alternatives considered

- **Keep the template generator and hand-convert its output.** Rejected: every module
  would start with the same manual rework, and drift between modules is likely.
- **Change `IAuditableEntity` itself to `int?`.** Not yet: the template's own tables
  (`categories`, `items`, the `dbo` access tables, `system_settings`, `audit_logs`)
  store `created_by` as NVARCHAR(50). That switch belongs to the move off those tables
  (ADR 0005). Once they are gone, the two interfaces can merge.

## Consequences

- Verified 2026-11-20: `verify-templates.mjs` passes both shapes; a generated module
  builds with 0 warnings and passes `eslint --max-warnings 0`; `dotnet test` passes
  (15/15).
- Generated code is a Name/Description skeleton. Each module's real columns come from
  its schema file and are added by hand.
- Generated permissions and menus are written to the `app.*` tables. They take effect
  only once the running code reads those tables (ADR 0005).
- The template's `Categories`/`Items` modules and their docs no longer match generated
  modules; they are reference-only until removed.
