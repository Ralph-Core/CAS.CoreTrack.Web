# 0010. "Who" columns hold the HRIS EmployeeId; only HRIS employees change CoreTrack data

- **Status:** Accepted
- **Date:** 2026-11-24
- **Deciders:** Ralph Magat

## Context

CoreTrack has two kinds of person id:

- the **login id** (`login_credentials.id`, the JWT `user_id` claim, `ICurrentUser.UserId`);
- the **HRIS EmployeeId**, which every record uses for its subject, signers and team.

`app.CombinedUserInformationView` links them: an employee login (`user_type` 1) carries its
EmployeeId in `user_reference_id`. A client login (`user_type` 2) carries a `client_informations` id
in the same column, from an overlapping range of numbers.

Until now, the audit interceptor stamped the **login id** into `CreatedBy` / `UpdatedBy`, and "own
record" (BR-SIG-002: DL/STL/TL edit and delete only records they created) compared `CreatedBy` with
the login id. Meanwhile the old Ops Portal rows being migrated hold the creator's **EmployeeId**. So
the same column held both kinds of id.

A fallback was also considered ("EmployeeId, or the login id when there is none"). That puts two
ranges of numbers in one column with no way to tell them apart later. A login whose id equals some
employee's id would appear to "own" that employee's records.

Ralph confirmed on 2026-11-24:

- everyone who uses CoreTrack is an HRIS employee;
- for every employee login, `login_credentials.id = user_reference_id`
  (`SELECT COUNT(*) ... WHERE user_type = 1 AND id <> user_reference_id` returned 0).

## Decision

1. **Every `CreatedBy` / `UpdatedBy` holds the actor's HRIS EmployeeId.** The audit interceptor
   stamps `ICurrentUser.GetEmployeeIdAsync()` into every row that has an INT column of that name,
   `IAuditableRecord` or not (e.g. `app.UserAccessTypeMenus`). Services never assign them.
2. **No fallback to the login id. Only HRIS employees write.** When a signed-in caller adds, changes
   or deletes anything, whether or not the row has a "who" column, the caller must resolve to an HRIS
   EmployeeId, or the whole save is refused with 403 before anything is written. An authenticated
   caller without a usable login id is refused the same way, never treated as a background job. A
   refused login can still read what its permissions allow.
3. **Nobody signed in** (a background job) stamps NULL, never a placeholder. A table whose
   `CreatedBy` is NOT NULL (`RosterTeams`, `EmployeeRosters`) refuses such a save with 409.
4. **"Own" (BR-SIG-002) compares `CreatedBy` with the caller's EmployeeId.** A caller with no
   EmployeeId owns nothing.
5. **The login id is used only where the column is a login id by design:** `app.UserAccess.UserId`
   (the key a grant is attached to) and the checks against it, such as "you cannot change your own
   grant".
6. A signed-in caller's saves use `SaveChangesAsync`. Resolving the EmployeeId queries the
   database, and blocking on it deadlocks the retry-on-failure execution strategy, so the
   synchronous path throws. A failed lookup is never reused within the request, so the retry
   strategy can recover from a transient error.
7. A policy's `ExtraEditors` sees the caller's EmployeeId only (`RecordCaller` has no login id), so a
   module cannot compare a record's person columns with the login id by mistake.

## Alternatives considered

- **EmployeeId with a fallback to the login id.** Rejected: two id ranges in one column, and nothing
  can tell them apart later (the collision described above).
- **Store the login id as a negative number when there is no employee.** Unambiguous, but only
  useful if non-employee logins must write, which Ralph ruled out.
- **A separate `CreatedByUserId` column.** Rejected: a schema change on every table, for a case that
  does not occur.

## Consequences

- No stored value changes. Login id = EmployeeId for every employee login, so existing `app.*` rows
  and old Ops Portal rows already hold EmployeeIds, and the data migrations need no id conversion for
  "who" columns.
- The code no longer relies on that equality. If HRIS and login ids ever diverge, CoreTrack keeps
  stamping and comparing EmployeeIds.
- An employee missing from `app.TraineeEmployeeView` (the employee directory) has no EmployeeId and
  cannot write. This is one more reason the view must LEFT JOIN Departments (ADR 0008).
- Display code resolves a `CreatedBy` / `UpdatedBy` to a name through the employee directory, not
  through the login view.
