# 0006. Record-level access follows each module's RBAC matrix; out of scope is 404

- **Status:** Accepted
- **Date:** 2026-11-20
- **Deciders:** Ralph Magat

## Context

`[HasPermission]` only answers whether a role may perform an action at all. CoreTrack's
record modules (Scorecard, Performance Evaluation, Coaching, PIP, OVR, and the others
in the RBAC matrix of 2026-10-14) also limit which records a user may see or change:

- **Scope by role.** Admin, OM, BPM and HR see all records; Department Lead and STL see
  their department; TL sees their team; Agent sees only their own records.
- **Senior-staff overlay.** Records about OM, BPM or STL are visible only to higher
  ranks, Admin and HR.
- **No self-records.** Nobody creates a record about themselves.
- **Edit and delete rules.** Records can be edited until the employee signs. The
  delete rules differ for signed and unsigned records.

The template has no record-level authorization, so every route id is currently an
IDOR risk.

## Decision

- Record-level access is **driven by each module's RBAC matrix**. Each module declares
  its rules: scope per access type, overlay, self-record rule, and the edit, sign and
  delete conditions. The rules are recorded as `BR-ACC-*` / module rules in
  `docs/BUSINESS-RULES.md`.
- **One shared scoping service** in `Application` applies those declarations on every
  read, list, table, export, download, edit, sign and delete. Modules don't
  re-implement the logic.
- **A record outside the caller's scope answers 404 Not Found**, the same as a record
  that does not exist (`NotFoundException`). The API never confirms that an
  out-of-scope record exists.
- **403 Forbidden stays for missing action permissions** (`[HasPermission]`): the user
  may not perform this kind of action at all.
- **Rule violations on a visible record** (e.g. editing after the employee signed)
  answer 409 Conflict, as other state conflicts do.

## Alternatives considered

- **403 for out-of-scope records.** Rejected: it tells the caller the record exists,
  which leaks information about other employees' HR records.
- **Scope checks written per module.** Rejected: copy-pasted access logic drifts, and a
  missed check is an IDOR.

## Consequences

- List and DataTable queries filter by scope before paging, so counts never include
  hidden records.
- Tests per module cover every access type in the matrix, including cross-team and
  cross-department ids (expect 404) and self-records (expect refusal).
- The scoping service depends on the `app` access tables (ADR 0005). It also needs
  employee, team and department data (Team Roster / HRIS) from the cross-schema pass.
