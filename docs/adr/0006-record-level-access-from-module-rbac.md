# 0006. Record-level access follows each module's RBAC matrix; out of scope is 404

- **Status:** Accepted; amended 2026-11-26 (per-type department limits; HR reach narrowed, see Amendments)
- **Date:** 2026-11-20
- **Deciders:** Ralph Magat

## Context

`[HasPermission]` only answers whether a role may perform an action at all. CoreTrack's
record modules (Scorecard, Performance Evaluation, Coaching, PIP, OVR, and the others
in the RBAC matrix of 2026-10-14) also limit which records a user may see or change:

- **Scope by role.** Admin, OM and BPM see all records (HR was written here as seeing all
  records too; decision #2 narrowed it, see the amendment of 2026-11-26); Department Lead and STL see
  their department; TL sees their team; Agent sees only their own records.
- **Senior-staff overlay.** Records about OM, BPM or STL are visible only to higher
  ranks, Admin and, in Performance Evaluation only, HR (amendment of 2026-11-26).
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

## Amendments

These refine how the decision is applied. The decision above is unchanged.

**2026-11-20 (Ralph): STL reach is own team plus sub-team.** The Context line "Department Lead and
STL see their department" is refined: a Department Lead sees their department; a Senior Team Lead
sees their own team and its sub-teams. "Sub-team" means one level down: a team whose lead (the
employee's `TeamLeadId`, else the team's `DefaultTeamLeadId`) is an active member of the STL's own
team. The roster has no parent-team column, so the lookup is cycle-safe and stops at one level (STL,
then TL, then agent). If the org shape needs more levels, the change is in `EmployeeDirectory`.

**2026-11-20: Department reach is the subject's current department.** A Department Lead reaches a
record when the subject employee is in the department the lead belongs to now (`IEmployeeDirectory`),
as the old portal did. `IScopedRecord.DepartmentId` is a snapshot kept on the record and is not used
for reach. Department reach includes inactive employees, so records about former staff stay in scope.

**2026-11-21: the senior-staff overlay covers anyone holding a senior code (BR-ACC-003).** A subject
who holds any of OM, BPM or STL (even alongside a higher code such as ADMIN, or DL beside STL) is an
overlay subject. The caller must outrank the subject's best senior rank, or be Admin, HR or the
subject. Ranks: ADMIN 0; OM and BPM 1 (peers); DL 2; STL 3; TL 4; AGENT 5. HR sits outside the ranks
and, where it has reach at all (Performance Evaluation only, amendment of 2026-11-26), sees overlay
subjects read-only.

**Multi-type users are judged per type.** A caller may do an action if any one of their types allows
it; they are read-only only when every type is read-only. Each type must itself reach the subject to
count as a writer, so HR plus TL views everything but writes only where TL reaches. This is stricter
than ranking the caller as a whole when DL and TL are held across departments.

**Edit and delete of a record about yourself are refused for everyone (pending Ralph's
confirmation).** BR-ACC-004 says nobody creates a record about themselves; the record scope also
refuses edit and delete of a record whose subject is the caller, Admin, OM and BPM included (409).
Such records only arrive through migration. The subject comments and signs through
`EnsureCanSignAsync` with `SignerRole.Employee`.

**The module contract.** (1) Pass the lookup result straight into `IRecordScope`, null included: a
missing id and a hidden one then take the same path, and a module never throws its own
`NotFoundException` for a scoped entity (use `RecordRef.NotFound()` if it must). (2) Call
`EnsureCanCreateAboutAsync` before any FK or existence check on the subject employee, so an unknown
employee and an out-of-scope one both answer the same 404. (3) The subject comments on and signs
their own record through `EnsureCanSignAsync` with `SignerRole.Employee`, never through
`EnsureCanEditAsync`. (4) List and table queries go through `ApplyAsync` before paging. The caller's
access types come only from `ICurrentUser.GetAccessTypeCodesAsync`, so Admin previews (ADR 0007)
narrow scope automatically.

**2026-11-26: a policy can narrow an access type to a department set (`ScopePolicy.DepartmentLimits`).**
Added with Plan 03 (BR-PEV-011). A policy may map an access type to a named department set
(`RecordDepartmentSet.Sfr3Metrics`: the departments the SFR3-metrics setting maps, BR-SCR-003). Reach
through that type then also requires the record's department to be in the set.

- The limit is applied in both places: the list filter (the `ApplyAsync` overload that takes the
  department column, `e => e.DepartmentId`) and every single-record check (the record header carries
  its `DepartmentId`). It is judged on the department STORED on the record against the set as
  configured now, so a settings change moves the reach retroactively.
- The subject-only `ApplyAsync` overload throws `InvalidOperationException` for a policy that has
  limits, so a module cannot forget the department column.
- Types are still judged one by one (see "Multi-type users" above): the limit narrows only the type
  it names.

**2026-11-26: HR reach is decision #2 = D2.** HR_PERSONNEL has reach `None` in `EmployeeRecord`
(Scorecard, Coaching, PIP, OVR): HR reaches no record there. In `PerformanceEvaluation` HR has reach
`All` narrowed by `DepartmentLimits` to the SFR3-mapped departments, read-only, Pending included
(decision #5). This corrects the Context line that listed HR among the roles that see all records.
An email on the authorised-HR list makes the caller hold HR_PERSONNEL (BR-PEV-011), so a test
(`ScopePolicyHrReachGuardTests`) fails if any policy other than `PerformanceEvaluation` gives HR
reach. If decision #2 is re-answered as "all modules", widen `EmployeeRecord` and revisit how far the
list is trusted (`docs/SECURITY-NOTES.md`, Plan 03 residuals).
