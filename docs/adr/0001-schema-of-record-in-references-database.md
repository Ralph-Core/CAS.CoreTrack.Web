# 0001. The schema of record lives in `references/database/`

- **Status:** Accepted; amended by [0008](0008-code-maps-the-deployed-schema-in-current.md) (2026-11-24)
- **Date:** 2026-11-20
- **Deciders:** Ralph Magat

## Context

The CoreTrack database (`[cas.coretrack]`) was designed before the code. Its scripts were kept
outside the repo, in `Documents\Coretrack\Database\`. They come in three kinds:

- `Sql\` — one fresh-build schema file per module, each with DESIGN NOTES;
- `Manual\` — align scripts for tables that were first created by hand;
- `Migration\` — numbered data migration scripts from the old Ops Portal database.

The template expects `db/seed/*.sql` to be the schema of record. That folder was moved to
`references/template/db/` when the repo was initialised. Keeping the design outside the repo
meant it had no version history, and agents and teammates could not see it.

## Decision

`references/database/` is CoreTrack's schema of record. It keeps the same three folders: `Sql/`,
`Manual/` (including `Manual/Deferred/`) and `Migration/`.

- Every schema, align or migration change is made here and committed with the code that depends
  on it.
- The copy in `Documents\Coretrack\Database\` is no longer updated.
- `references/template/db/` stays as reference material only. It describes the template's own
  `dbo` tables and is not run against `[cas.coretrack]`.

## Alternatives considered

- **Keep the scripts in the Documents folder.** Rejected: no version history, invisible to the
  repo, and it drifts from the code.
- **Restore `db/seed/` and rewrite the design as numbered seed scripts.** Rejected: the
  per-module schema files with DESIGN NOTES, the align scripts and the migration run order don't
  fit a single numbered seed sequence.

## Consequences

- `tools/generate-module.mjs` (around line 117) and `tools/verify-templates.mjs` read `db/seed/`.
  Both will fail until they are pointed at the new layout. That change needs its own ADR, because
  the generator's SQL and entity templates also follow the template's `dbo` / snake_case
  conventions (see ADR 0003).
- The `README.md` "Database setup" section and `bootstrap.ps1` describe the template's flow, not
  CoreTrack's. They are reference only until rewritten.
- Run order for go-live stays as documented in the migration scripts' headers.
