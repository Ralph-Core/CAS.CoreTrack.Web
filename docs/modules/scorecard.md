# Scorecard

## Purpose

A lean record of an employee's attendance and, for SFR3-metric departments, SFR3 scores over an
evaluation period. A supervisor (Team Lead and above) fills in the employee, the evaluation date
and the period, reviews the Summary Report, adds comments and signs; the scorecard is then
Pending. The employee reads it, adds comments or commitments and signs; it is then Completed and
locked, and the signed PDF is emailed (BR-SCR-004). It has no scored criteria (BR-SCR-006). Plan
02 (Dec 3 to 4, 2026). Prototype: `docs/superpowers/specs/2026-11-20-coretrack/prototype-reference.md`
section 2, Scorecard.

## Carried over vs new

Old portal paths are under `C:\Users\Ralph.Magat\repos\core-ops-portal` (read only), server in
`Core.Agile.OpsPortal.Web.Server`, client in `cas.opsportal.web.client/src/features/scorecard`.

Carried over (each verified in the old code):

| Behaviour | Rule | Old code |
|-----------|------|----------|
| Six required fields (department, employee, evaluation date, period with start <= end, supervisor comments, supervisor signature) | BR-SCR-001 | `utils/formSchema.js:19-21`, `:22-54`, `:57-64`; `components/forms/ScorecardForm.jsx:286-294` |
| Attendance rows: tags ABSENT, LATE, UNDERTIME; shift date within the period at both ends; a LATE under 1 minute dropped; ordered by shift date | BR-SCR-002 | `Persistence/Repositories/EmployeeSummaryReportRepository.cs:15`, `:25-33`, `:46` |
| SFR3 cards only for department 19 (hard-coded) | BR-SCR-003 | `EmployeeSummaryReportRepository.cs:50`, `:68`; `Persistence/Helpers/ScorecardDocumentHelper.cs:199`; client `constants/index.js:7-9`, `components/sections/SummaryReport.jsx:67`, `:168`, `:283` |
| Employee must add comments and a signature; signing sets Completed and stores the comments | BR-SCR-004 | `pages/EmployeeAcknowledgement.jsx:27-36`; `Persistence/Repositories/ScorecardRecordRepository.cs:181-198` |
| PDF and email after signing are best-effort and never undo the signature | BR-SCR-004 | `Persistence/Applications/ScorecardService.cs:208-218` |
| Supervisor signature stored at submit with Status Pending; position and department of the employee copied onto the record | BR-SIG-001 | `ScorecardRecordRepository.cs:17-44` |
| No edit once the employee has signed; edit by record admin (Admin, OM, BPM) or the creator | BR-SIG-002 | `ScorecardService.cs:233-251` |
| Delete: record admin any, creator only while unsigned | BR-SIG-002 | `ScorecardService.cs:284-311` |
| Dashboard row is editable only if unsigned and the caller is a record admin or the evaluator | BR-SIG-002 | `ScorecardService.cs:64` |
| Permissions `scorecard.view/create/edit/delete/acknowledge/email` on the endpoints | | `Controllers/ScorecardController.cs:23`, `:59`, `:104`, `:146`, `:174`, `:204`, `:226`, `:256`, `:286`, `:317`, `:353` |

New in CoreTrack:

- The Summary Report snapshot, saved at submit, refreshed on edit and frozen when the employee
  signs (BR-SCR-005, BR-SIG-008). The old portal recomputed it live on open and on every PDF
  (`ScorecardService.cs:131-132`, `:152`; `ScorecardDocumentHelper.cs:123-124`).
- The SFR3-metrics setting (`scr.DepartmentScoreSourceMap`) replaces the hard-coded department 19
  (BR-SCR-003); 19 stays the default when nothing is mapped.
- The SFR3 cards never show on the employee acknowledgement page (open question (p)); the old
  page did show them (`pages/EmployeeAcknowledgement.jsx:243-246`).
- Period presets This month / Last month / Last 3 months (BR-SCR-001). The old picker offered
  Today, Last 7 days, Last 30 days, This month and This year
  (`shared/components/_custom/hook-form/RHFDateRangePicker.jsx:104-141`).
- Record visibility by access type and the senior-staff overlay, enforced on every action
  (BR-ACC-001, BR-ACC-003, BR-ACC-005): a record outside the caller's scope answers 404.
- A refused action on a visible record answers 409 (old: 403, `ScorecardService.cs:236-237`; open
  question (r)).
- One live signature per role, backed by a database index for Scorecard (BR-SIG-006).

## Main entities

Schema `scr` (`references/database/Sql/Scorecard_Schema.sql`, DESIGN NOTES at its top):

- `scr.Scorecards`: the record, with Status (Pending / Completed, stored, BR-SIG-005),
  `SnapshotAt`, supervisor comments and agent comments, soft delete (BR-SIG-007).
- `scr.Signatures`: one row per role (supervisor, employee), BR-SIG-006.
- `scr.AttendanceRecords`: the attendance snapshot, one row per ABSENT / LATE / UNDERTIME day.
- `scr.ScoreRecords`: the SFR3 score snapshot, tagged by source.
- `scr.ScoreSources` (SFR3_PERFORMANCE_METRIC, SFR3_SCORECARD_AGGREGATE) and
  `scr.DepartmentScoreSourceMap`: which departments get which source (BR-SCR-003).

The Summary Report builder is shared with Performance Evaluation (BR-PEV-010).

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-SCR-001: required fields.
- BR-SCR-002: attendance counting.
- BR-SCR-003: SFR3 cards only for SFR3-metric departments.
- BR-SCR-004: employee comments and signature; signed PDF emailed.
- BR-SCR-005: Summary Report frozen when the employee signs.
- BR-SCR-006: no scored criteria.
- Related: BR-ACC-001 to BR-ACC-005, BR-ACC-007 (Home awaiting count), BR-SIG-001 to BR-SIG-009.
- Open questions: (e) email permission for DL/STL/TL, (g) "Last 3 months", (o) empty-duration LATE
  row, (p) SFR3 cards on the acknowledgement page and the metrics window end, (q) email recipients,
  (r) 409 vs 403.

### Acceptance criteria

Test names use the rule ID, e.g. `BR_SCR_002_LateUnderOneMinute_IsDropped`.

- BR-SCR-001: Given a submit with no supervisor comments, when it is sent, then it is refused with
  the message "Supervisor comments are required." and nothing is saved.
- BR-SCR-001: Given a submit with comments "   " (spaces), when it is sent, then it is refused with
  "Supervisor comments are required."
- BR-SCR-001: Given a period start of 2026-11-15 and an end of 2026-11-10, when it is submitted,
  then it is refused with "Evaluation period is required."
- BR-SCR-001: Given no supervisor signature, when it is submitted, then it is refused with
  "Supervisor signature is required."
- BR-SCR-001: Given today is 2026-12-03, when the user picks "Last month", then the period is
  2026-11-01 to 2026-11-30; when the user picks "This month", then 2026-12-01 to 2026-12-31.
  ("Last 3 months" is open question (g).)
- BR-SCR-002: Given an employee with ABSENT on 2026-11-01 (period start) and UNDERTIME on 2026-11-30
  (period end) for the period 2026-11-01 to 2026-11-30, when the Summary Report is built, then both
  rows are listed.
- BR-SCR-002: Given an ABSENT on 2026-10-31 and another on 2026-12-01 for that period, when the
  report is built, then neither is listed.
- BR-SCR-002: Given a LATE of 00:00:45, when the report is built, then it is not listed; given a
  LATE of exactly 00:01:00, then it is listed.
- BR-SCR-002: Given a row with Tag "PRESENT", when the report is built, then it is not listed.
- BR-SCR-002: Given rows for 2026-11-20 and 2026-11-03, when the report is built, then 2026-11-03
  comes first.
- BR-SCR-003: Given an employee in department 19 and an empty SFR3-metrics setting, when the report
  is built, then the SFR3 cards are included.
- BR-SCR-003: Given an employee in department 7 and an empty setting, when the report is built, then
  no SFR3 cards are included.
- BR-SCR-003: Given department 7 is added to the setting, when a report is built for a department 7
  employee, then the SFR3 cards are included, and department 19 is no longer included unless it is
  also in the setting.
- BR-SCR-003: Given a department 19 employee, when the acknowledgement page loads, then no SFR3 card
  is shown; on data entry and the detail page the cards are shown.
- BR-SCR-004: Given a Pending scorecard, when the employee submits comments "I will arrive on time"
  and a signature, then the status is Completed and the comments are saved.
- BR-SCR-004: Given the employee submits no comments (or no signature), then the submit is refused
  and the scorecard stays Pending.
- BR-SCR-004: Given the PDF build or the email send fails after the employee signs, then the
  scorecard is still Completed and the failure is logged.
- BR-SCR-004: Given the employee signs, then one email goes to the evaluator with the employee on
  Cc and the PDF attached (recipients per open question (q)).
- BR-SCR-005: Given a Pending scorecard with 2 ABSENT rows at submit, when 3 more ABSENT rows are
  added to the source view and the supervisor edits the scorecard, then the snapshot holds 5 rows.
- BR-SCR-005: Given the employee has signed with 2 ABSENT rows in the snapshot, when the SFR3 file
  is re-uploaded with different scores and the scorecard is opened or downloaded, then the same 2
  ABSENT rows and the same scores are shown.
- BR-SCR-006: Given the scorecard detail, then it shows no criteria, no weights and no overall
  score.
- BR-SIG-002 (carried here for the module): Given the employee has signed, when a Team Lead edits or
  deletes it, then the call is refused (409); when Admin deletes it, then it is deleted.

## Roles and permissions

Grants are in `references/database/Sql/App_Menus_And_Grants.sql`. Reach per access type is
BR-ACC-001; the table shows the action permissions only.

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin, OM, BPM, DL, STL, TL | `scorecard.view` | List and open scorecards in their scope, download the PDF |
| Admin, OM, BPM, DL, STL, TL | `scorecard.create` | Submit a scorecard for someone else (BR-ACC-004) |
| Admin, OM, BPM, DL, STL, TL | `scorecard.edit` | Edit until the employee signs (Admin/OM/BPM any, DL/STL/TL their own, BR-SIG-002) |
| Admin, OM, BPM, DL, STL, TL | `scorecard.delete` | Delete (Admin/OM/BPM any, even signed; DL/STL/TL their own, unsigned only, BR-SIG-002) |
| Admin, OM, BPM, DL, STL, TL | `scorecard.email` | Send the scorecard to the employee to sign (open question (e)) |
| Every access type including Agent | `scorecard.acknowledge` | Open and sign scorecards about themselves (BR-ACC-002) |
| HR Personnel | `scorecard.view` | View all, read only |
| Agent | `scorecard.view` | Own scorecards only |

## Endpoints

Summary only; the Swagger/OpenAPI document is the full reference. Plan 02 fixes the routes; the
old portal's routes are in `Controllers/ScorecardController.cs` (submit, dashboard, user_dashboard,
details, summary_report, download_record, send_employee_scorecard, details_acknowledgement,
submit_employee_acknowledgement, update, delete).

| Method | Route | Permission | Purpose |
|--------|-------|------------|---------|
| | | | To be listed when Plan 02 builds the API |

### Email recipients in the old portal (Plan 02 Task 4 input)

Template `email_template/EmailTemplate.html`, filled in by `Persistence/Helpers/ScorecardDocumentHelper.cs`.

Signed-scorecard email, sent after the employee signs (`SendScorecardEmployeeSigned`,
`ScorecardDocumentHelper.cs:82-116`; called from `ScorecardService.cs:213`):

- To: the evaluator's company email (`:105`, `scorecard.EvaluatorInformation.CompanyEmail`).
- Cc: the employee's company email (`:108`).
- Attachment: the scorecard PDF, `ops_portal/scorecard_records/{LastName} {FirstName} - {MMddyyyy}{ScorecardId}.pdf` (`:109`).
- Subject `Scorecard Acknowledgement | {employee first and last name}` (`:107`); body "Hi {evaluator first name}, ... {employee} has completed the acknowledgement." (`:95-101`).
- No HR recipient, and the sender address comes from the old email service (decision #9 for CoreTrack).
- No guard for a missing evaluator or employee email at this step; the failure is swallowed by the
  best-effort wrapper (`ScorecardService.cs:215-218`).

PDF (`GeneratePhysicalDocument`, `ScorecardDocumentHelper.cs:118-543`):

- Built from the Word template `ops_portal/scorecards/templates/Scorecard Template v2.docx` and
  converted to PDF (`:127`, `:532`); the PDF file is the one attached above and is also what
  "download" regenerates on every request (`ScorecardService.cs:145-158`, controller
  `ScorecardController.cs:203-212`, permission `scorecard.view`). Download name
  `{LastName} {FirstName} - Scorecard.pdf`.
- Contents: employee name, id, position and department (the values copied at submit,
  `:149-151`), evaluation date and period, absence and late counts (`:158-159`), the attendance
  table (shift date, shift start, shift end, late, undertime, tag; `:164-191`), the SFR3 section
  only for department 19 (`:197-211`; a grey italic "No available report" notice when an SFR3
  employee has no rows), supervisor and employee signature images with the signed time.
- The PDF is not read from the file saved at signing: the old download re-runs the build from the
  live record (this is what BR-SCR-005 fixes).

Employee-to-sign email, sent by `scorecard.email` (`SendScorecardEmployee`, `ScorecardDocumentHelper.cs:32-81`):

- To: the employee's company email (`:71`); Cc: the logged-in sender's company email if known (`:74`).
- Refused with "employee has no company email on record" when the employee's email is empty (`:50-51`).
- Subject `Scorecard Acknowledgement | {employee name}`; the body asks the employee to log in to
  the Core Agile System and acknowledge the scorecard in the OPS Portal (`:53-67`).
- No attachment. Not covered by a BR-SCR rule yet: open question (q).

## Dependencies on other modules

- SFR3 Analytics (Plan 08): the SFR3 Performance Metrics and Scorecard Aggregate rows the Summary
  Report reads, always `WHERE IsCurrent = 1` (BR-SFR3-005); employee matching by system name
  (BR-SFR3-004). Until the SFR3 module is built, the cards are empty for the department.
- Attendance: `app.StaffingLogsView` (entity `VwStaffing`, ADR 0008), the source of ABSENT / LATE /
  UNDERTIME rows (BR-SCR-002).
- Performance Evaluation (Plan 03): shares the Summary Report builder (BR-PEV-010).
- Access (Plan 01): `IRecordScope` and the signature lifecycle (BR-ACC-001 to BR-ACC-005,
  BR-SIG-001 to BR-SIG-009).
- Portal Home: the awaiting count and recent activity sources (BR-ACC-007, BR-ACC-008) and the My
  records page `/scorecards/my-records` (`docs/modules/dashboard.md`).
- Open decisions: D3 (PDF library) and D9 (sender address) for Task 4.

## Known gotchas

- The SFR3 metrics window end: the old metrics query excludes the period end date
  (`EmployeeSummaryReportRepository.cs:54`), the aggregate query includes it (`:72-75`). CoreTrack keeps
  both as they were (metrics exclusive, aggregates inclusive). Open question (p): Ralph can choose
  otherwise.
- The old attendance filter keeps a LATE row whose duration is empty (`:31-33`). Open question (o).
- The old Edit and Download buttons regenerated everything live; any test that compares a signed PDF
  before and after a re-upload must expect no difference (BR-SCR-005).
- "Signed" means the EMPLOYEE signed (glossary); a supervisor-signed scorecard is Pending and still
  editable.
