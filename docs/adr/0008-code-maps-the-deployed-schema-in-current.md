# 0008. Code maps the deployed schema in `references/database/Current/`

- **Status:** Accepted (amends 0001)
- **Date:** 2026-11-24
- **Deciders:** Ralph Magat

## Context

ADR 0001 made `references/database/` the schema of record, with `Sql/` holding one fresh-build
script per module and its DESIGN NOTES. The dev database `[cas.coretrack]` on 172.16.254.4 was then
built partly by hand, partly from those scripts, and partly through the `Manual/` align scripts.

On 2026-11-24 Ralph scripted what is actually deployed on the dev server into
`references/database/Current/`: one `<schema>_tables.sql` per module schema, `app_views.sql`, and a
database diagram. Comparing it with `Sql/` and with the EF mappings showed:

- **Tables:** all 84 match `Sql/` by name, column, type, nullability, default and constraint name.
  The only difference, `sfr3.IsCurrent`, closed once `Manual/sfr3_align_2_IsCurrent.sql` was run.
- **Views:** the deployed views have different names (`app.TraineeEmployeeView`, not
  `app.vw_evr_trainee_employees`), some alias snake_case columns, one was created in `dbo`, and two
  are new (`DepartmentsView`, `DepartmentTeamsView`). The code mapped the names in the design
  script, so every view mapping, including the two on the login path, named an object that did not
  exist. That kind of mapping builds and passes the unit tests, then fails at runtime.

So the design scripts can describe something different from what is deployed.

## Decision

1. **`Current/` is what is deployed on the dev server, and EF mappings follow it.** Table, view,
   schema and column names are copied from `Current/`.
2. **`Sql/` stays the design:** fresh-build scripts and DESIGN NOTES (why a table exists and what it
   improves). `Manual/` holds align scripts, `Migration/` the data migration, as before.
3. **A schema change goes through an align script.** The order is:
   1. Write a re-runnable script in `Manual/` (`<schema>_align_N_<What>.sql`, or
      `app_views_align_N_<View>.sql`).
   2. Ralph runs it on the dev server.
   3. Update `Current/` (and `Sql/` if the design changed).
   4. Then change the mapping.

   The same scripts later build production.
4. **`Current/app_views.sql` is runnable** (`CREATE OR ALTER VIEW`) with the deployed bodies, so
   production (172.16.254.3) gets the same views. All seven views live in `app`.
5. **SQL scripts, design files and diagrams under `references/database/` are not committed**
   (Ralph, 2026-11-24). Ralph keeps them in his working copy. This replaces ADR 0001's "committed
   with the code that depends on it". Code, docs and ADRs are committed as usual.

## Alternatives considered

- **Keep mapping from `Sql/` and change the dev server to match.** Rejected: the deployed view
  names are Ralph's choice, and renaming objects other people already query is a wider change than
  re-pointing a mapping.
- **Fold `Current/` into `Sql/`.** Rejected: `Sql/` carries the design history and DESIGN NOTES that
  a scripted-from-server file cannot keep.

## Consequences

- A mapping is checked against `Current/`, not `Sql/`. When the two disagree, `Current/` wins for
  code, and the difference is flagged to Ralph.
- `Current/` must be updated after every align script, or the next mapping will drift again.
- Because `references/database/` changes are not committed, the copy in git goes stale. Agents and
  teammates in another clone do not see the current scripts and must ask Ralph for them.
- Pending on the dev server at the time of writing: `OperationEmployeeView` moves from `dbo` to
  `app` (Ralph); `Manual/app_views_align_1_TraineeEmployeeView.sql` (LEFT JOIN Departments) and
  `Manual/app_align_2_EmployeeSystemName.sql` (one active roster row per SFR3 system name) are
  written and not yet run.
