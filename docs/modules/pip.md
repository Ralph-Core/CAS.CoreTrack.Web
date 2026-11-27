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
| Department | No (filters the employee list; saved by the server) | BR-PIP-007 |
| Employee | Yes | Not oneself (BR-ACC-004) |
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
   whether or not the PIP is signed or Completed (BR-PIP-005). The PIP returns to Pending.
4. Check-in edit: by Admin, OM, BPM or the PIP's creator until the employee signs that check-in; then it is locked (409).
5. Acknowledge: only the PIP's subject (BR-ACC-002), for the PIP and for each check-in, with the
   version read; role `Employee`. Each signature may come in any order.
6. Completion: after each acknowledge, add and delete the status is recomputed (BR-PIP-004).
7. Delete: Admin, OM and BPM any PIP, even signed; DL, STL and TL their own and only while the
   employee has not signed it (BR-PIP-008). Soft delete; check-ins are kept and unreachable with
   the PIP (BR-SIG-007). A check-in is deleted by Admin, OM or BPM at any time, even signed, and by the PIP's creator only while the employee has not signed that check-in (409 otherwise).
8. PDF: one document, the PIP then each live check-in in the order created.

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-PIP-001: review length, inclusive weeks to 2 decimals, server computed.
- BR-PIP-002: four default issue cards; add and remove; at least one complete issue; at most 20.
- BR-PIP-003: a check-in needs the dates, a note for every objective and the manager's signature.
- BR-PIP-004: Completed = employee signed the PIP and every live check-in.
- BR-PIP-005: who adds and edits check-ins; locks when the employee signs.
- BR-PIP-006: one signature per role on the PIP and on each check-in.
- BR-PIP-007: department saved on each PIP.
- BR-PIP-008: delete follows the role table.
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

To be completed by the backend task (Plan 05 Task 3). Planned shape, under `api/pips`: table,
dashboard summary, mine, detail, form (`defaultIssueCount`, active review objectives), create,
edit, delete, acknowledge, check-in add, edit, delete and acknowledge, PDF, scoped pickers. Status
codes as in the other modules: 404 missing, deleted or out of scope; 403 missing permission; 409 a
rule broken on a visible record; 400 validation keyed by field.

## Dependencies on other modules

To be completed by the backend task. Expected, as for Coaching:

- Access (Plan 01): `IRecordScope` with `ScopePolicies.EmployeeRecord` (HR reach None) plus
  `ExtraEditors` for check-ins, and `IRecordLifecycle` for the signatures (BR-ACC-001 to
  BR-ACC-005, BR-SIG-001 to BR-SIG-009).
- Rich text: the shared sanitiser and size caps (BR-SCR-007 pattern).
- PDF: `QuestPdfRenderer` and `RichTextPdf`.
- Scorecard: the department-placement helper and the scoped pickers.
- Portal Home: PIP awaiting and recent sources (BR-ACC-007, BR-ACC-008), the `pip` key, the Open
  PIPs tile and My Records at `/pips/my-records` (`docs/modules/dashboard.md`).
- No email and no file store: the old portal had neither for PIP.

## Known gotchas

To be completed after the build. Known now:

- Step 0 of any test guide, and a merge precondition: run `pip_align_1_SessionStatus.sql`
  (`references/database/Manual/`) and `App_Menus_And_Grants.sql` (`references/database/Sql/`) twice;
  the second run reports 0/0/0/0.
- "Signed" means the EMPLOYEE signed the PIP itself (glossary); a supervisor-signed PIP is Pending
  and editable, and a signed check-in does not lock the PIP.
- The PIP's `StatusId` (the old "PIP status") is never used; Pending / Completed is `Status`.
- The review objective names are not in the repository; the old database holds them, so a fresh
  build has no objectives until they are copied (BR-PIP-003).
- Migrated check-ins carry old user ids in `CreatedBy` (open question (ag)).

## Open questions

The lettered items are in `docs/BUSINESS-RULES.md` under "Open questions for Ralph".

- (c) Creator visibility after the subject moves teams (BR-PIP-005 / BR-ACC-001).
- (d) HR-only My Records (BR-ACC-001, BR-ACC-002).
- (ae) Review length: inclusive days (CoreTrack) or the old exclusive count.
- (af) `Migration/03_PIP_Migration.sql` run on dev unconfirmed; `pip_align_1_SessionStatus.sql`
  pending.
- (ag) Migrated `WeeklyCheckInLogs.CreatedBy` holds old user ids.
- (ah) The added PIP edit and check-in delete endpoints; 409 instead of the old 403.
