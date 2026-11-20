# 0003. EF Core mapping follows the schema files exactly

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ralph Magat

## Context

The template maps `dbo` snake_case tables and gives every entity `BaseEntity.Id`.

The CoreTrack schema files in `references/database/Sql/` (ADR 0001) use:

- one schema per module (`app, scr, pev, cch, pip, ovr, sfr3, pol, fmg, evr`);
- PascalCase table and column names, without the module prefix;
- `<Table>Id` primary keys (`SessionId`, `ReportId`), with child FKs reusing the parent key's name.

## Decision

The schema files are authoritative, and the C# model follows them.

- Every configuration names the schema and table: `builder.ToTable("Sessions", "pip")`.
- Every column is named explicitly with `HasColumnName`, even when it matches the property name.
  Mapping still lives only in `IEntityTypeConfiguration<T>`, and `Domain` keeps zero attributes
  and zero package references.
- Entity properties carry the column names, including the key (`SessionId`, not `Id`). Module
  entities therefore do not inherit `BaseEntity`.
- CHECK constraint values, filtered indexes and nullability in the configuration match the SQL.

## Alternatives considered

- **Keep `BaseEntity.Id` and map it to `<Table>Id` in each configuration.** Rejected: the code
  would say `Id` where the database, the migration scripts and the docs say `SessionId`. That is
  one more translation to get wrong in joins and DTOs.
- **Rename the database to the template's conventions.** Rejected: the schema is designed,
  aligned and partly migrated.

## Consequences

- `tools/generate-module.mjs` and its templates produce `dbo` snake_case `Id` entities. Generated
  code is a skeleton to rework until the generator is adapted (follow-up ADR).
- Shared code that relies on `BaseEntity.Id` (e.g. generic `GetByIdAsync`) must work with
  module entities through their own key.
- Still open, and each needs its own ADR: INT `CreatedBy`/`UpdatedBy` vs the template's
  `string?` audit fields; moving access control to the `app.*` tables; record-level
  authorization.
