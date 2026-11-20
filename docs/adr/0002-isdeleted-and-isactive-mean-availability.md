# 0002. `IsDeleted` and `IsActive` both mean "available on the frontend"

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ralph Magat

## Context

The template uses one soft-delete flag, `IsActive`. Its list endpoints return inactive rows so
an admin can reactivate them; only dropdowns filter them out.

The CoreTrack database uses both flags:

- records (scorecards, evaluations, PIPs, OVRs, …) carry `IsDeleted`;
- lookup tables carry `IsActive`, and most also carry `IsDeleted`.

Without a rule, each module could treat the two flags differently.

## Decision

`IsDeleted` and `IsActive` carry the same meaning: **whether the row is available on the
frontend**.

- A row is available when `IsDeleted = 0`, if the table has that column, **and** `IsActive = 1`,
  if the table has that column. A table with both needs both.
- Deleting from the UI makes a row unavailable: `IsDeleted = 1` on records, `IsActive = 0` on
  lookups. Nothing is hard-deleted.
- Unavailable rows are not shown on the frontend, in lists, pickers or detail pages.
- Uniqueness guards in services and unique indexes in SQL are both scoped to available rows. The
  index uses the same filter in the SQL script and in the EF configuration (`.HasFilter(...)`).
  This keeps the template's "scope both halves" rule.

## Alternatives considered

- **Template behaviour: list endpoints return unavailable rows for reactivation.** Not adopted
  for CoreTrack. Both flags mean "not on the frontend". If an admin screen ever needs to restore a
  row, that is a separate, explicit feature with its own rule.
- **Different meanings: `IsDeleted` = removed, `IsActive` = retired from pickers only.**
  Rejected: two meanings for nearly identical flags invites inconsistent modules.

## Consequences

- The template rule "list endpoints return every row; dropdown endpoints return active rows only"
  (`docs/CONVENTIONS.md`) does not apply to CoreTrack modules. CoreTrack endpoints return
  available rows only.
- Signed records still keep their snapshots. A lookup that becomes unavailable disappears from
  pickers, but existing records keep the name they captured.
- Confirm dialogs say the item will be removed and no longer available. They don't say it will
  be "deactivated for reactivation".
- The template's own sample modules (`Categories`, `Items`) keep their template behaviour until
  they are removed.
