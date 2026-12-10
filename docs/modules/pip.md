# PIP (Performance Improvement Plan)

## Purpose

A PIP records a supervisor's formal improvement plan for one employee: the managers involved
(L1, L2), the PIP period and review length, the duration, the month-end review dates, the
performance issues in rich text, and the supervisor's signature. The PIP is then Pending. The
employee reads it and signs. While the plan runs, the supervisor or manager adds weekly
check-ins: four dates, a note against each review objective and the manager's signature; the
employee signs each check-in, which locks it. The PIP is Completed only when the employee has
signed the PIP and every live check-in (BR-PIP-004). One PDF carries the PIP followed by its
check-ins.
Plan 05. Prototype: `docs/superpowers/specs/2026-11-20-coretrack/prototype-reference.md`
section 2, PIP.

A PIP is not a scorecard, a performance evaluation or a coaching log: it has no scores and no
rating (see the glossary). Nobody creates a PIP about themselves (BR-ACC-004).

## Carried over vs new

Old portal paths are under `C:\Users\Ralph.Magat\repos\core-ops-portal` (read only), client in
`cas.opsportal.web.client/src/features/pip`, server in `Core.Agile.OpsPortal.Web.Server`
(`PipController`, `PipSessionService`, `PipSessionRepository`, `AccessPolicy`).

Carried over (verified in the old code):

- Four empty performance-issue cards, add and remove, Issue and Issue Details required together,
  at least one complete issue (BR-PIP-002; `DataEntry.jsx:51-56, 103-106`; `validation.js:48-72`).
- The form fields and which are required: Employee, L1 and L2 Manager, Period Start and End,
  Duration Start and End, 1st Month Review, supervisor signature; 2nd Month Review optional
  (`validation.js:5-47`).
- Review length from the period start and end only (BR-PIP-001; `DataEntry.jsx:75-86`).
- A weekly check-in: four required dates, a note for every review objective, manager signature
  on create, employee and manager ids set by the server (BR-PIP-003;
  `WeeklyCheckinLogModal.jsx:46-70`, `PipSessionService.cs:344-359`).
- Completed = employee signed the PIP and no live check-in lacks an employee signature; a new
  unsigned check-in turns a Completed PIP back to Pending (BR-PIP-004;
  `PipSessionRepository.cs:63-69`).
- Who adds, edits and deletes a check-in (BR-PIP-005, BR-PIP-008; `AccessPolicy.cs:42-58`), and
  that signing a check-in does not wait for the PIP to be signed.
- The employee signs with a signature only, no comment (BR-PIP-006; `PipSessionService.cs:799-837`).
- No email and no attachments on a PIP (`PipController`, `PipSessionService`: none).
- Dashboard columns: ID, Employee Name, Position, Department, Report Date, Status, Evaluator
  (`PipTable.jsx`, `dashboard.jsx`).

New in CoreTrack:

- The review length counts the end date (inclusive), is kept to two decimals and is computed by
  the server; the old client rounded exclusive days to a whole week and the server stored what it
  was sent (BR-PIP-001, open question (ae)).
- Stored Pending / Completed status, recomputed after every change that can affect it; the old
  portal worked it out on each read (BR-PIP-004, BR-SIG-005).
- The PIP can be edited until the employee signs it (BR-SIG-002); the old portal had no PIP edit
  endpoint (open question (ah)).
- A PIP delete follows the role table; the old delete had no role, creator or signed check
  (BR-PIP-008).
- Check-in delete through the API follows the same table (the old portal had it too).
- One signature per role per record, set by the server (BR-PIP-006, BR-SIG-006).
- Department saved on each PIP, resolved by the server (BR-PIP-007).
- The server enforces a note per objective and snapshots each objective's name (BR-PIP-003).
- A version check on every acknowledge and a concurrency token on the PIP and each check-in, so a
  race answers 409 (BR-SIG-005, BR-SIG-006).
- Record reach by access type and the senior-staff overlay, enforced on every action
  (BR-ACC-001, BR-ACC-003, BR-ACC-005): a PIP outside the caller's scope answers 404.
- A refused action on a visible PIP answers 409; the old portal answered 403 and ran the
  check-in rule in shadow mode (open question (ah)).
- One PDF (PIP plus its check-ins) rendered by CoreTrack; the old portal merged two Word templates
  and zipped the PDFs.
- Rich text is sanitised and size-bounded.

## Main entities

Schema `pip` (`references/database/Sql/PIP_Schema.sql`, DESIGN NOTES at its top):

- `pip.Sessions`: the PIP. Employee, department, L1 and L2 managers, their position titles at the
  time, period, review length (`DECIMAL(5,2)`), duration, month-end reviews, soft delete
  (BR-SIG-007). `StatusId` and `pip.Statuses` are mapped but never written or shown (open question
  (af)); the PIP's status is the new `Status` column.
- `pip.Issues`: the performance issues (rich text), no soft delete; on an edit the set is
  replaced.
- `pip.Signatures`: one row per role (`Supervisor`, `Employee`) on the PIP.
- `pip.WeeklyCheckInLogs`: a check-in, with its four dates, the PIP's subject, the manager and a
  soft delete.
- `pip.WeeklyCheckInSignatures`: one row per role (`Manager`, `Employee`) per check-in.
- `pip.ReviewObjectives`: the objectives reviewed at each check-in (name, order, active); not
  seeded, filled from the old database.
- `pip.ReviewObjectiveRecords`: one note per objective per check-in, with the objective's name
  copied at save.
- `pip.Templates`: mapped, not used (the old generator ignored it too).
- Plan 05 adds (align script Ralph runs: `pip_align_1_SessionStatus.sql`):
  - `pip.Sessions.Status` (`Pending` or `Completed`, CHECK constraint, default Pending), backfilled
    as BR-PIP-004.
  - `UpdatedAt` is the concurrency token on `pip.Sessions` and `pip.WeeklyCheckInLogs`.
  - The one-signature-per-role indexes already exist (`UQ_Signatures_Session_Role`,
    `UQ_WeeklyCheckInSignatures_CheckIn_Role`); no script is needed for them.

### Fields and what is required

Enforced as the old form does (sources in BR-PIP-001 to BR-PIP-003), plus the CoreTrack rules.

Supervisor, on data entry (the PIP is Pending when saved):

| Field | Required? | Notes |
|-------|-----------|-------|
| Department | No (saved by the server, BR-PIP-007); the picker's Department narrows the Business Unit list | BR-ACC-010 |
| Business Unit | Yes | "Business Unit is required" (no period). A roster team; narrows the Employee list, not saved (BR-ACC-010) |
| Employee | Yes | Not oneself (BR-ACC-004); on the Team Roster (BR-ACC-010) |
| L1 Manager, L2 Manager | Yes | Must be valid employees |
| Period Start, Period End | Yes | End not before Start |
| Review Length (weeks) | Not a field to fill | Computed, read-only (BR-PIP-001) |
| Duration Start, Duration End | Yes | End not before Start |
| 1st Month Review | Yes | A date |
| 2nd Month Review | No | A date |
| Performance Issue and Performance Issue Detail, per card | At least one complete card | BR-PIP-002; rich text; at most 20 |
| Supervisor signature | Yes | |

Check-in, added by Admin, OM, BPM or the PIP's creator:

| Field | Required? | Notes |
|-------|-----------|-------|
| Check-In Date, Weekly Check-out Date | Yes | |
| Evaluation Period Start, End | Yes | End not before Start |
| A note per active review objective | Yes, every one | BR-PIP-003; rich text |
| Manager signature | Yes on create | Not asked again on edit |

Employee, on acknowledgement (the PIP and each check-in): a signature only; there is no comment.

## Lifecycle

1. Create: the supervisor (Admin, OM, BPM, DL, STL or TL) saves the PIP with their signature (role
   `Supervisor`); status Pending (BR-SIG-001). The server sets the review length, the department
   and the position titles.
2. Edit: until the employee has signed the PIP itself (check-ins do not count), by Admin, OM or BPM
   on any PIP and DL, STL or TL on their own (BR-SIG-002). The managers, period, duration, month
   reviews and issues can change; the employee, the department and the supervisor signature do not.
   A signed PIP answers 409.
3. Check-in: added by Admin, OM, BPM or the PIP's creator (not the subject), signed by the manager,
   whether or not the PIP is signed or Completed (BR-PIP-005). The PIP returns to Pending. With no active review objective, or 26 live check-ins already, the add is 409.
4. Check-in edit: by Admin, OM, BPM or the PIP's creator until the employee signs that check-in; then it is locked (409).
5. Acknowledge: only the PIP's subject (BR-ACC-002), for the PIP and for each check-in, with the
   version read; role `Employee`. Each signature may come in any order.
6. Completion: after each acknowledge, add and delete the status is recomputed (BR-PIP-004).
7. Delete: Admin, OM and BPM any PIP, even signed; DL, STL and TL their own and only while it is
   not signed, where signed means the employee signed the PIP or any live check-in (BR-PIP-008).
   Soft delete; check-ins are kept and unreachable with the PIP (BR-SIG-007). A check-in is deleted
   by Admin, OM or BPM at any time, even signed, and by the PIP's creator only while the employee
   has not signed that check-in (409 otherwise).
8. PDF: one document, the PIP then each live check-in in the order created.

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-PIP-001: review length, inclusive weeks to 2 decimals, server computed.
- BR-PIP-002: four default issue cards; add and remove; at least one complete issue; at most 20.
- BR-PIP-003: a check-in needs the dates, a note for every objective and the manager's signature; no active objective is 409.
- BR-PIP-004: Completed = employee signed the PIP and every live check-in.
- BR-PIP-005: who adds and edits check-ins; locks when the employee signs; at most 26 live check-ins.
- BR-PIP-006: one signature per role on the PIP and on each check-in.
- BR-PIP-007: department saved on each PIP.
- BR-PIP-008: delete follows the role table; for DL/STL/TL a live employee-signed check-in counts as signed.
- Related: BR-ACC-001 to BR-ACC-005, BR-SIG-001 to BR-SIG-009.

### Acceptance criteria

Test names start with the rule ID, e.g. `BR_PIP_001_ReviewLength_InclusiveDays`,
`BR_PIP_004_UnsignedCheckIn_StaysPending`, `BR_PIP_008_CreatorCannotDeleteSigned`
(`tests/CAS.CoreTrack.Application.Tests/Pip/`).

- BR-PIP-001: Given a period 2026-12-01 to 2026-12-11 (11 days), then the review length is 1.57,
  not 2.
- BR-PIP-001: Given a period 2026-12-01 to 2026-12-14 (14 days), then it is 2.00.
- BR-PIP-001: Given a period of one day (2026-12-01 to 2026-12-01), then it is 0.14.
- BR-PIP-001: Given a create request that carries a review length of 9, then the stored length is
  the computed one.
- BR-PIP-001: Given a PeriodEnd before PeriodStart, then it is refused (400) on PeriodEnd.
- BR-PIP-001: Given a period longer than 999.99 weeks, then it is refused (400).
- BR-PIP-002: Given the form is read, then `defaultIssueCount` is 4.
- BR-PIP-002: Given a create with 1 complete issue, then it succeeds; given 6 complete issues, then
  it succeeds with 6 rows.
- BR-PIP-002: Given a create with no complete issue, then it is refused (400).
- BR-PIP-002: Given a card with an Issue and an empty Issue Details (`<p><br></p>`), then it is
  refused (400) on that card; given a card with both empty, then it is dropped and the others are
  saved.
- BR-PIP-002: Given 21 issues, then it is refused (400).
- BR-PIP-003: Given a check-in with notes for only five of the six active objectives, then it is
  refused (400) keyed to the missing objective and nothing is saved.
- BR-PIP-003: Given a check-in with notes for all six objectives, the four dates and a manager
  signature, then it is saved with the manager set to the caller and the employee set to the PIP's
  subject, whatever ids the client sent.
- BR-PIP-003: Given EvaluationEnd before EvaluationStart, then it is refused (400).
- BR-PIP-003: Given a check-in edited after an objective was retired, then the retired objective's
  note stays and no new objective is added.
- BR-PIP-004: Given the employee has signed the PIP and has no check-ins, then the status is
  Completed.
- BR-PIP-004: Given the employee has signed the PIP and one of two live check-ins is unsigned,
  then the status is Pending.
- BR-PIP-004: Given a Completed PIP, when its creator adds a check-in, then the status is Pending;
  when the employee signs that check-in, then it is Completed.
- BR-PIP-004: Given a PIP whose only unsigned check-in is deleted and the PIP is signed, then the
  status becomes Completed.
- BR-PIP-005: Given a signed PIP, when its creator (a TL) adds a check-in, then it succeeds.
- BR-PIP-005: Given another TL of the same team who did not create the PIP, when they add a
  check-in, then the answer is 409.
- BR-PIP-005: Given the PIP's subject, when they add a check-in, then it is refused.
- BR-PIP-005: Given a check-in the employee has signed, when the PIP's creator (a TL) edits it, then the answer
  is 409; when Admin edits it, then the answer is 409 too (locked).
- BR-PIP-005: Given the employee acknowledges a check-in with a version that is no longer current,
  then the answer is 409.
- BR-PIP-006: Given an Employee signature already on the PIP, when a second one is sent, then the
  answer is 409 and one row remains.
- BR-PIP-006: Given a caller who is not the PIP's subject who can see it, when they acknowledge,
  then the answer is 409.
- BR-PIP-007: Given a PIP created for an employee placed in department 7, then it holds department
  7 and its name, whatever the form's Department was, and an edit does not change it.
- BR-PIP-008: Given a signed PIP, when its creator (a TL) deletes it, then the answer is 409.
- BR-PIP-008: Given a signed PIP, when Admin, OM or BPM deletes it, then it is deleted (soft).
- BR-PIP-008: Given an unsigned PIP, when its creator deletes it, then it is deleted, and its
  check-ins are no longer reachable.
- BR-PIP-008: Given a signed check-in, when the PIP's creator (a TL) deletes it, then the answer is 409; when
  Admin deletes it, then it is deleted and the status is recomputed.
- BR-PIP-008: Given an unsigned PIP with one employee-signed live check-in, when its creator (a TL)  deletes it, then the answer is 409, and the PIP still edits; when Admin deletes it, then it is  deleted. A signed check-in that Admin deleted no longer counts.- BR-PIP-003: Given no active review objective, when a check-in is added, then the answer is 409  "No review objectives are configured. Ask an administrator to set them up." and nothing is saved.- BR-PIP-005: Given a PIP with 26 live check-ins, when a 27th is added, then the answer is 409  "This PIP already has the maximum of 26 weekly check-ins."; after one is deleted it succeeds.- BR-PIP-001: Given an L1 or L2 outside the managers picker, or the PIP's subject, then it is  refused (400) on that field; given an unchanged migrated value on edit, then it is kept.- BR-PIP-001: Given a date before 2000-01-01 or after 2100-12-31 on a PIP or check-in, then it is  refused (400) on that field.
- BR-SIG-002: Given a PIP the employee has not signed, when its creator edits the period to
  2026-12-01 to 2026-12-14, then the review length is 2.00; given the employee has signed the PIP,
  then the edit answers 409.
- BR-ACC-004: Given a supervisor creates a PIP with themselves as the employee, then it is refused
  and nothing is saved.
- BR-ACC-005: Given a PIP outside the caller's scope, when they open it or its PDF, then the answer
  is 404.

## Roles and permissions

Reach per access type is BR-ACC-001; the table shows the action permissions. Grants are in
`references/database/Sql/App_Menus_And_Grants.sql`.

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin, OM, BPM, DL, STL, TL | `pip.view` | List and open PIPs in their scope, download the PDF |
| Admin, OM, BPM, DL, STL, TL | `pip.create` | Save a PIP about someone else (BR-ACC-004) |
| Admin, OM, BPM, DL, STL, TL | `pip.edit` | Edit a PIP until the employee signs it (Admin/OM/BPM any, DL/STL/TL their own); add and edit check-ins (Admin/OM/BPM or the PIP's creator; BR-PIP-005) |
| Admin, OM, BPM, DL, STL, TL | `pip.delete` | Delete a PIP or a check-in (Admin/OM/BPM any; DL/STL/TL their own, unsigned only; BR-PIP-008) |
| Every access type except HR_PERSONNEL | `pip.acknowledge` | Open and sign PIPs and check-ins about themselves (BR-ACC-002) |
| Agent | `pip.view` | Own PIPs only |
| HR Personnel | none | No PIP permission (decision #2 = D2, BR-ACC-001). HR is granted the My Records menu row (BR-ACC-002), but an HR-only caller is refused (403) on view and acknowledge until open question (d) is answered, as for Scorecard, Performance Evaluation and Coaching. A person holding HR plus another access type uses that type's grants. |

Menus: a PIP group under Performance with Data Entry, Dashboard and My Records (HR sees the group
and My Records only). The record's creator is the extra editor for check-ins only
(`ExtraEditors`); every other action follows the shared policy.

## Endpoints

<!-- Summary only. The full API reference lives in Swagger/OpenAPI. -->

All under `api/pips` (`PipsController`). 404 = missing, deleted or out of scope (one message); 403 =
missing permission; 409 = a rule broken on a visible PIP or check-in; 400 = validation, errors keyed
by field. The PDF is a file, everything else is the `ApiResponse` envelope with JSON bodies.

| Method | Route | Permission | Purpose and codes |
|--------|-------|------------|-------------------|
| POST | `table` | `pip.view` | Paged list in scope; filters `departmentId` (current HRIS department), `businessUnitId` (current active roster team, BR-ACC-010). Rows carry `hasEmployeeSignature` (the PIP or a live check-in is employee-signed). 200 |
| GET | `dashboard-summary?departmentId=&businessUnitId=` | `pip.view` | Tiles: records, pending, completed, over the same rows as the table. 200 |
| GET | `mine` | `pip.view` | PIPs about the caller, newest first. 200 |
| GET | `{id}` | `pip.view` | Detail with issues, signatures, check-ins (notes, signatures, flags), the caller's `canEdit` / `canDelete` / `canAddCheckIn` / `canAcknowledge` and `version`. 200, 404 |
| GET | `form` | `pip.view` | `defaultIssueCount` 4, `maxIssues` 20 and the active review objectives. 200 |
| POST | `` (root) | `pip.create` | Create (JSON, up to 50,000,000 bytes). 200, 400, 404, 409 (about oneself, or in scope without a create access type) |
| PUT | `{id}` | `pip.edit` | Edit until the employee signs the PIP. 200, 400, 404, 409 (signed, not own for DL/STL/TL, about oneself, concurrency) |
| DELETE | `{id}` | `pip.delete` | Soft delete. 200, 404, 409 (DL/STL/TL: not own, or signed, including a live employee-signed check-in) |
| POST | `{id}/acknowledge` | `pip.acknowledge` | Signature and `version` (body up to 1,000,000 bytes). 200, 400, 404, 409 (not the subject, already signed, stale version) |
| POST | `{id}/check-ins` | `pip.edit` | Add a check-in; returns the PIP detail (up to 28,000,000 bytes). 200, 400 (`Notes.{objectiveId}` per objective; dates), 404, 409 (see below) |
| PUT | `{id}/check-ins/{checkInId}` | `pip.edit` | Edit a check-in; returns the PIP detail. 200, 400, 404 (not a live check-in of this PIP), 409 (employee signed it, even for Admin; not Admin/OM/BPM/creator; subject) |
| POST | `{id}/check-ins/{checkInId}/acknowledge` | `pip.acknowledge` | Signature and `version` (up to 1,000,000 bytes). 200, 400, 404, 409 |
| DELETE | `{id}/check-ins/{checkInId}` | `pip.delete` | Soft delete; status recomputed. 200, 404, 409 (creator on a signed check-in, not own) |
| GET | `{id}/pdf` | `pip.view` | The PIP then its live check-ins as `PIP-{id}.pdf`; nosniff. 200, 404 |
| GET | `dropdowns/departments` | `pip.view` | Roster picker (`IRosterPickerService`, BR-ACC-010). 200 |
| GET | `dropdowns/business-units?departmentId=` | `pip.view` | Roster picker. 200 |
| GET | `dropdowns/employees?departmentId=&businessUnitId=` | `pip.view` | Roster picker, never the caller; `businessUnitId` required (`[BindRequired]`). 200, 400 |
| GET | `dropdowns/managers` | `pip.create` | The L1 / L2 picker: active operations employees whose position contains "Team Lead" or "Manager"; not scoped. 200 |

Creating a PIP about an employee with no active roster row answers 409 "This employee is not on the Team Roster. Add them to a team before creating a record about them." (BR-ACC-010); adding a check-in to an existing PIP does not check the roster.
Check-in add answers 409 when: no review objective is active ("No review objectives are configured.
Ask an administrator to set them up."), the PIP already has 26 live check-ins ("This PIP already has
the maximum of 26 weekly check-ins."), the caller is the PIP's subject, or the caller is neither
Admin/OM/BPM nor the PIP's creator (BR-PIP-003, BR-PIP-005).

Other 400 cases: every PIP and check-in date must fall between 2000-01-01 and 2100-12-31 ("Enter a
date between January 1, 2000 and December 31, 2100."), keyed to the field. L1 and L2 (`L1ManagerId`,
`L2ManagerId`): the subject is refused ("The employee on the PIP cannot be their own L1 Manager."),
and a changed value outside the managers picker is refused ("Choose the L1 Manager from the list of
Team Leads and Managers."); L2 reads the same. An unchanged (migrated) value skips both checks.

A concurrent save answers 409 with the shared concurrency message; a stale `version` on an
acknowledge answers 409 with the shared changed-record message. Table, dashboard summary, mine,
detail and PDF are `no-store`.

## Dependencies on other modules

- Access (Plan 01): `IRecordScope` with `ScopePolicies.EmployeeRecord` (HR reach None) on every
  call. Check-ins use the same policy with `ExtraEditors` (the PIP's creator), and the PIP's subject,
  department and creator are handed to the scope. `IRecordLifecycle` handles the signatures (PIP roles
  `Supervisor` / `Employee`, check-in roles `Manager` / `Employee`; BR-ACC-001 to BR-ACC-005,
  BR-SIG-001 to BR-SIG-009).
- Rich text: the shared sanitiser and size caps (Scorecard Supervisor Comments pattern, BR-SCR-007)
  for issues, issue details and check-in notes.
- PDF: `QuestPdfRenderer` renders the `pip` document (`PipDocument`); `RichTextPdf` is shared, and
  PIP passes it one per-document image budget of 96,000,000 pixels.
- Scorecard: the department-placement helper. The pickers are the shared roster pickers
  (`IRosterPickerService`, ADR 0011), scoped by `EmployeeRecord`, under `pip.view`.
- Portal Home: `PipAwaitingSource` and `PipRecentSource` (BR-ACC-007, BR-ACC-008), the `pip` key in
  `DashboardModules`, the Open PIPs tile (`PipOpenTileSource`, key `open-pips`, hidden at 0) and My
  Records at `/pips/my-records` (`docs/modules/dashboard.md`).
- `IDateTimeProvider` for timestamps; the audit interceptor writes the audit columns.
- Database: schema `pip` (see Main entities), including `pip.Sessions.Status` from
  `references/database/Manual/pip_align_1_SessionStatus.sql`, and the PIP grants in
  `App_Menus_And_Grants.sql`.
- No email and no file store: the old portal had neither for PIP.

## Known gotchas

- Step 0 of any test guide, and a merge precondition: run `pip_align_1_SessionStatus.sql`
  (`references/database/Manual/`), then `App_Menus_And_Grants.sql` (`references/database/Sql/`) twice;
  the second run reports 0/0/0/0. Without `pip.Sessions.Status` the module fails. On any database,
  `references/database/Manual/pip_check_03_MigrationRan.sql` (read only) reports whether
  `Migration/03_PIP_Migration.sql` and `pip_align_1` have run. On dev .4 both had run as of
  2026-12-02 (open question (af)).
- The migrated PIP data is a snapshot (dev .4: as of 2026-11-17). Check-ins and signatures added
  in the old portal since then are not in CoreTrack, so a PIP signed there afterwards still shows as
  Pending here. Refresh before go-live by re-running 03 into empty pip tables, or with a catch-up
  script (open question (af)).
- "Signed" means the EMPLOYEE signed the PIP itself (glossary); a supervisor-signed PIP is Pending and
  editable, and a signed check-in does not lock the PIP. The exception is delete: for DL, STL and TL a
  live employee-signed check-in also counts as signed (BR-PIP-008), so the creator can edit such a PIP
  but not delete it.
- The PIP's `StatusId` (the old "PIP status") is never used; Pending / Completed is `Status`.
- The PIP's version moves on every check-in add, acknowledge and delete (the PIP row is written to
  recompute status). A client must refetch after each action; an acknowledge sent with the version
  read before a check-in change is 409.
- A fresh database has no review objectives (they are not seeded; the old database holds them), so a
  check-in add answers 409 until they are copied (BR-PIP-003).
- A PIP holds at most 26 live check-ins (open question (ai)).
- L1 and L2 must come from the managers picker and never be the subject; an unchanged migrated value
  survives an edit (open question (aj)). The picker needs `pip.create` while an edit needs `pip.edit`;
  all `pip.edit` holders hold `pip.create` today.
- Check-in and PIP dates are DATETIME columns stored at midnight; the API accepts 2000 to 2100 only.
- Review length is inclusive days / 7 at 2 decimals, so it differs from the old portal's number
  (open question (ae)).
- Deploy: create and edit of a PIP accept up to 50,000,000 bytes, above IIS's default
  `maxAllowedContentLength` of 30,000,000. Coaching's 70,000,000 precondition already covers it. Check-in
  add and edit (28,000,000) and acknowledges (1,000,000) fit under the default. An oversized body
  answers a bare 413 (project-wide).
- PDF: all issues, issue details and check-in notes share one image budget of 96,000,000 pixels per
  document. Images past it print the placeholder instead; the worst case renders in about 4 s.
  The PDF residuals shared with Scorecard (collapsed whitespace, plain text for rich text that fails
  the HTML check, cut at 4,000 characters) apply.
- Migrated check-ins hold old USER ids in `WeeklyCheckInLogs.CreatedBy` (open question (ag)); nothing
  authorises on that column.
- No CSV export on the dashboard (open question (al)). A PIP or check-in edit keeps the original
  supervisor or manager signature with no content history (open question (ak)).

## Open questions

The lettered items are in `docs/BUSINESS-RULES.md` under "Open questions for Ralph".

- (c) Creator visibility after the subject moves teams (BR-PIP-005 / BR-ACC-001).
- (d) HR-only My Records (BR-ACC-001, BR-ACC-002).
- (ae) Review length: inclusive days (CoreTrack) or the old exclusive count.
- (af) 03 and `pip_align_1` confirmed on dev .4 (2026-12-02). Open: how and when the PIP
  data is refreshed before go-live, since the old portal changed after the 2026-11-17 snapshot.
- (ag) Migrated `WeeklyCheckInLogs.CreatedBy` holds old user ids.
- (ah) The added PIP edit and check-in delete endpoints; 409 instead of the old 403.
- (ai) The 26-check-in cap (CoreTrack choice).
- (aj) L1 / L2 restricted to the managers picker and never the subject.
- (ak) PIP and check-in edits keep the original signature with no content history.
- (al) No CSV export on the PIP dashboard.
