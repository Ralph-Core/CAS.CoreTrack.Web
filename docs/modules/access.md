# Access and signature (cross-cutting)

## Purpose

Defines who may reach, create, edit, sign and delete employee records in every module, and the
signature lifecycle they share. Record-level access is applied by one shared scoping service
(ADR 0006) on top of the `app` access tables (ADR 0005). Modules declare their rules; they do not
re-implement them.

## Main entities

- `app.UserAccessTypes` (stable `AccessTypeCode`), `app.Permissions`, `app.UserAccessTypePermissions`
- `app.UserAccess` (which user holds which access type)
- `app.SystemMenus`, `app.UserAccessTypeMenus`
- `app.EmployeeSavedSignatures` (max 3 active per employee)
- `app.RosterTeams`, `app.EmployeeRosters` (team and team lead; the source for team scope)

## Business rules

- Access and scope: BR-ACC-001, BR-ACC-002, BR-ACC-003, BR-ACC-004, BR-ACC-005, BR-ACC-006 (open, decision #3)
- Signature lifecycle: BR-SIG-001, BR-SIG-002, BR-SIG-003, BR-SIG-004, BR-SIG-005, BR-SIG-006, BR-SIG-007, BR-SIG-008, BR-SIG-009

## Roles and permissions

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin (`ADMIN`) | See `app.Permissions` seed (61 codes) | All records; create; edit until signed; delete any |
| OM (`OPERATIONS_MANAGER`) | See `app.Permissions` seed | As Admin |
| BPM (`BUSINESS_PROCESS_MANAGER`) | See `app.Permissions` seed | As Admin |
| HR Personnel (`HR_PERSONNEL`) | See `app.Permissions` seed | All records, view only (decision #2 may narrow this) |
| Department Lead (`DEPARTMENT_LEAD`) | See `app.Permissions` seed | Own department; create; edit own until signed; delete own unsigned |
| Senior Team Lead (`SENIOR_TEAM_LEAD`) | See `app.Permissions` seed | Own team and sub-team (decided by Ralph, 2026-11-20, BR-ACC-001; sub-team definition pending his confirmation); create; edit own until signed; delete own unsigned |
| Team Lead (`TEAM_LEAD`) | See `app.Permissions` seed | Own team; create; edit own until signed; delete own unsigned |
| Agent (`AGENT`) | See `app.Permissions` seed | Own records only; no create, edit or delete |

A user holding several access types may do an action if any one type allows it; they are read-only only when every type is read-only (BR-ACC-001). Records about anyone holding a senior code (OM, BPM, STL) follow BR-ACC-003 even if the subject also holds a higher code. Open questions are listed in `docs/BUSINESS-RULES.md`.

Exact permission strings are per module and live in each module's doc and the `app.Permissions` seed.

## Endpoints

None of its own. The rules apply to every module's endpoints.

## Dependencies on other modules

- Every employee-record module (Scorecard, PEV, Coaching, PIP, OVR) applies these rules.
- Team Roster and HRIS employee data for team and department scope (ADR 0006).
- System Settings for BR-SIG-009 (checklist items, signers, templates, metric sources).

## Known gotchas

<!-- The most valuable section over time. Add an entry whenever something surprises you. -->
