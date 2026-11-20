# Glossary

Terms that mean different things to Ops, Finance, Admin, and IT. When a term is ambiguous, define it here and use it consistently in code, UI, and docs.

| Term | Definition in CoreTrack | Used by | Not to be confused with |
|------|-------------------------|---------|-------------------------|
| Access type | A named grant set an employee holds (Admin, OM, BPM, HR Personnel, Department Lead, Senior Team Lead, Team Lead, Agent), identified by a stable `AccessTypeCode` in `app.UserAccessTypes`. It decides which actions are allowed and, with scope, which records are reachable. | Admin, IT, HR | Job title or HRIS position; a person's title does not grant access. "Role" in older docs means the same as access type. |
| Scope | The set of records an access type may reach: all, own department, own team (and sub-team for Senior Team Lead), or own records (BR-ACC-001). Enforced by one shared scoping service (ADR 0006). | Ops, Admin, IT | The action permission (`[HasPermission]`), which only says whether an action is allowed at all. |
| Senior staff | OM, BPM and Senior Team Lead. Records about them are visible only to higher ranks, Admin and HR (BR-ACC-003). | Ops, HR | Any employee with "senior" in their title. |
| Own record | Two meanings, always said in full. A record about the caller (open, comment and sign, BR-ACC-002), or a record the caller created (edit and delete, BR-SIG-002). | Ops | A record in the caller's team or department. |
| Pending | A record the supervisor has filled in and signed, awaiting the employee's comment and signature (BR-SIG-001). Stored on the record (BR-SIG-005). | Ops, HR | A draft. A draft is not yet signed by the supervisor. |
| Completed | A record the employee has signed. It is locked for edit (BR-SIG-001, BR-SIG-002). | Ops, HR | Closed or archived, which are not CoreTrack states. |
| Signed / locked | Signed means a signature has been recorded for a role. Locked means the employee has signed, so the record can no longer be edited and its snapshot is frozen (BR-SIG-008). | Ops, HR | Deleted. A signed record can still be deleted by Admin, OM or BPM. |
| Available (ADR 0002) | A row is available on the frontend when `IsDeleted = 0` and `IsActive = 1`, for the columns the table has. Both flags carry the same meaning. Unavailable rows are not shown and are never hard-deleted. | IT, Ops | Template behaviour, where inactive rows are listed so an admin can reactivate them. Also not an employment status. |
| Snapshot | Values copied onto a record at submit (scores, names, attendance) and frozen when the employee signs (BR-SIG-008). Later changes to lookups do not alter it. | Ops, IT | A backup or a version history. |
| Saved signature | A reusable signature image stored for an employee in `app.EmployeeSavedSignatures`; at most 3 active per person (BR-SIG-003). | Ops, HR | The signature on a record, which is picked from the saved ones or drawn fresh. |
| Team Roster | The portal-owned list of teams (`app.RosterTeams`) and the active team and team lead for each employee (`app.EmployeeRosters`). It is the source for team scope, not HRIS team data. | Ops, Admin | The HRIS organisation chart. |
| Direct report | An employee whose roster team lead is the caller. Used for team scope (BR-ACC-001). Whether sub-team members count as direct reports for a Senior Team Lead is not defined yet. | Ops | Anyone in the caller's department. |
