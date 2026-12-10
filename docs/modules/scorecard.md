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
- One live signature per role (BR-SIG-006), enforced by `RecordLifecycle` (409). The database index on
  `scr.Signatures` (ScorecardId, Role) is NOT in place yet; see Preconditions.

## Main entities

Schema `scr` (`references/database/Sql/Scorecard_Schema.sql`, DESIGN NOTES at its top):

- `scr.Scorecards` (entity `Scorecard`): the record, with Status (Pending / Completed, stored,
  BR-SIG-005; an EF concurrency token), `SnapshotAt`, the frozen `HasSfr3MetricsCard` and
  `HasSfr3AggregateCard` flags, supervisor comments and agent comments, soft delete (BR-SIG-007). It
  has no name columns.
- `scr.Signatures` (`ScorecardSignature`): one row per role (supervisor, employee), BR-SIG-006. The
  columns are `SignedByEmployeeId` and `Signature`, not the names `ISignature` expects, so an adapter
  maps them to `ISignature` for `RecordLifecycle`.
- `scr.AttendanceRecords`: the attendance snapshot, one row per ABSENT / LATE / UNDERTIME day.
- `scr.ScoreRecords`: the SFR3 score snapshot, tagged by source.
- `scr.ScoreSources` (SFR3_PERFORMANCE_METRIC, SFR3_SCORECARD_AGGREGATE) and
  `scr.DepartmentScoreSourceMap`: which departments get which source (BR-SCR-003).

The Summary Report builder is shared with Performance Evaluation (BR-PEV-010, registered in Plan 03).

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-SCR-001: required fields.
- BR-SCR-002: attendance counting.
- BR-SCR-003: SFR3 cards only for SFR3-metric departments.
- BR-SCR-004: employee comments and signature; signed PDF emailed.
- BR-SCR-005: Summary Report frozen when the employee signs.
- BR-SCR-006: no scored criteria.
- Related: BR-ACC-001 to BR-ACC-005, BR-ACC-007 (Home awaiting count), BR-SIG-001 to BR-SIG-009.
- Open questions: (d) HR-only access, (e) email permission for DL/STL/TL, (g) "Last 3 months",
  (o) empty-duration LATE row, (p) SFR3 cards on the acknowledgement page and the metrics window end,
  (q) email recipients, (r) 409 vs 403, (s) SFR3 cards hidden per page or per viewer, (t) BR-SIG-008
  names read live, (u) default department 19 per source.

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
  (Pending open question (g), as is "Last 3 months".)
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
| Agent | `scorecard.view` | Own scorecards only |

HR Personnel holds no `scorecard.*` permission (decision D2), so it has no scorecard access. The HR
My Records menu row exists but leads to Unauthorized. Whether to grant HR view access or drop the row
is open question (d) and Ralph's decision.

## Endpoints

Summary only; the Swagger/OpenAPI document is the full reference. Source:
`Web.Server/Controllers/ScorecardsController.cs`, base route `api/scorecards`. A record outside the
caller's scope answers 404, a refused action on a visible record 409, a missing permission 403.

| Method | Route | Permission | Behaviour |
|--------|-------|------------|-----------|
| POST | `/table` | `scorecard.view` | Server-side table of scorecards in scope. A read sent as POST, allowed during an Admin role preview. No-store. |
| GET | `/dashboard-summary` | `scorecard.view` | Dashboard tiles, all-time, over the same rows as `/table` (scope plus the `departmentId` / `businessUnitId` query; not the search box): Records, Completed, Pending, and SFR3 Employees = distinct employees with a scorecard whose frozen SFR3 card flags are set (Ralph, 2026-11-25). No-store. |
| GET | `/mine` | `scorecard.view` | The caller's own scorecards (My Records). No-store. |
| GET | `/{id}` | `scorecard.view` | Detail from the stored snapshot. No-store. |
| GET | `/summary-report` | `scorecard.create` | Live Summary Report for the entry form (employee, department, period as query); nothing is saved. No-store. |
| POST | `/` | `scorecard.create` | Submit: supervisor signature, Status Pending, snapshot saved. |
| PUT | `/{id}` | `scorecard.edit` | Edit and refresh the snapshot; 409 once the employee has signed. |
| DELETE | `/{id}` | `scorecard.delete` | Soft delete (BR-SIG-002). |
| POST | `/{id}/acknowledge` | `scorecard.acknowledge` | Employee comments, signature and the `version` read from the detail (400 if missing; 409 "This record changed after you opened it. Reload and review it before signing." if the scorecard was edited since, nothing saved, security M4); Completed; then a best-effort signed email. |
| GET | `/{id}/pdf` | `scorecard.view` | Signed-or-current PDF built from the stored snapshot, `Content-Disposition: attachment`, `nosniff`. No-store. |
| POST | `/{id}/email` | `scorecard.email` | Pending: to-sign email to the employee. Signed by the employee: re-send of the signed email. |
| GET | `/dropdowns/departments` | `scorecard.view` | Departments of the roster teams the caller reaches (BR-ACC-010). |
| GET | `/dropdowns/business-units` | `scorecard.view` | Active roster teams of `departmentId` that hold someone the caller reaches. |
| GET | `/dropdowns/employees` | `scorecard.view` | Roster members of `businessUnitId` (required, `[BindRequired]`: 400 without it) in the caller's scope, minus themselves, HRIS-active only. |

Business Unit is required on the entry form ("Business Unit is required."). `POST /` and `GET /summary-report` about an employee with no active roster row answer 409 "This employee is not on the Team Roster. Add them to a team before creating a record about them." (BR-ACC-010). The dashboard Business Unit filter (`businessUnitId` on `POST /table` and `dashboard-summary`) is the subject's current active roster team; the Department filter stays the current HRIS department.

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
  Report reads, always `WHERE IsCurrent = 1` (BR-SFR3-005, registered in Plan 08); employee matching by
  system name (BR-SFR3-004, registered in Plan 08). Until the SFR3 module is built, the cards are empty for the department.
- Attendance: `app.StaffingLogsView` (entity `VwStaffing`, ADR 0008), the source of ABSENT / LATE /
  UNDERTIME rows (BR-SCR-002).
- Performance Evaluation (Plan 03): shares the Summary Report builder (BR-PEV-010, registered in Plan 03).
- Access (Plan 01): `IRecordScope` and the signature lifecycle (BR-ACC-001 to BR-ACC-005,
  BR-SIG-001 to BR-SIG-009).
- Portal Home: the awaiting count and recent activity sources (BR-ACC-007, BR-ACC-008) and the My
  records page `/scorecards/my-records` (`docs/modules/dashboard.md`).
- Decided: D3 = QuestPDF Community, rendered locally, layout rebuilt in code from the old Word
  template (Ralph, 2026-11-24). D9 (sender address): `Email:From` and `Email:Smtp:Host`, see gotchas.

## Preconditions before merge or deploy

All are Ralph's steps (the SQL under `references/database/` is his, ADR 0008 section 5):

1. Run `Manual/scr_align_1_Sfr3CardFlags.sql` and `Manual/scr_align_2_SignatureRoleUnique.sql` on dev
   (the second stops and lists case-insensitive duplicate signatures if there are any).
   **Done on dev, 2026-11-25.** Still needed on every other database (UAT, production) before this
   code reaches it.
2. Refresh `Current/scr_tables.sql`. **Done 2026-11-25:** the two flag columns and
   `UX_Signatures_ScorecardId_Role_Live` are in `Current/`, and the index is now mapped in
   `ScorecardSignatureConfiguration.cs` (ADR 0008 section 3). The Status and `IsDeleted`
   concurrency tokens stay as the app-side guard for the double-acknowledge and
   edit-versus-acknowledge races; the index is the database's last line of defence.
3. Add `HasSfr3MetricsCard` and `HasSfr3AggregateCard` to the INSERT in
   `Migration/06_Scorecard_Migration.sql` (value `CASE WHEN CurrentDepartmentId = 19`) before the next
   reset.
4. Re-run `Sql/App_Menus_And_Grants.sql`. It turns Scorecard into a sidebar group (`#scorecard`, not a
   route) with three pages, as in the old portal: **Data Entry** (`/scorecards/new`, only the six types
   with `scorecard.create`), **Dashboard** (`/scorecards`) and **My Records** (`/scorecards/my-records`;
   HR sees only this one). An existing `/scorecards` row is renamed to Dashboard and moved under the
   group on the same run. Performance Evaluation, Coaching and PIP should follow the same pattern in
   their own plans.
5. Fill `Email:*` per environment (`From`, `Smtp:*`, `AppUrl`); committed settings hold empty values.
6. Run `npm run verify:templates` once the working tree is clean (it was skipped on a dirty tree).
7. Production IIS `maxAllowedContentLength` must be at least 16,000,000 bytes, to match the API's
   `[RequestSizeLimit(16_000_000)]` on create and update (rich Supervisor Comments with screenshots).
   Below that, IIS refuses a large comment with its own 404.13 page before the API can answer.

## Known gotchas

- **Supervisor Comments are rich text (BR-SCR-007).** Limits: visible text at most 4,000 characters; 6
  images (PNG or JPEG, 1 MB and 2,000 x 4,000 pixels each); 10 tables and 600 cells; 10,000,000
  characters of HTML in total; nesting depth 100 and 5,000 tags. On create and edit the service runs
  `RichText.PreCheck` on the raw value first, then the sanitiser, then `RichText.Check`; the validators
  only keep "required" and a 12,000,000-character raw ceiling. In `UpdateAsync` the comments are cleaned
  after the scope and signed checks, so 404 and 409 win over 400. Only editor-style HTML is accepted:
  every other markup (scripts, event attributes, comments, `style`, unknown tags) is refused as
  "Supervisor comments contain formatting that cannot be saved". Size, depth and tag-count refusals say
  "too large". The legacy rule: a value that does not start with p, ol, ul, table or img is plain text,
  and is stored escaped, one paragraph per line (migrated comments are saved this way on their next
  edit). Create and update take up to 16,000,000 bytes (`[RequestSizeLimit]`). PreCheck also bounds
  the size the value will have once escaped and serialised (ruling R19): plain text counts `&` +4,
  `<` `>` +3, `"` `'` +5, a no-break space +5, each line +7 (an empty line +11 and two tags); HTML
  counts `&` +4, `>` +3, a no-break space +5. Over 10,000,000 it is "too large" before anything
  escapes or parses it, so a comment near 10 MB that is heavy in entities is refused.

- **Supervisor Comments in the PDF.** Only a stored value that is HTML by the legacy rule AND passes
  `RichText.PreCheck` is drawn as formatted text (ruling R12). A row that fails PreCheck prints as its
  stored string, tags and all; it is never parsed. That covers unchecked legacy or migrated rows
  (comments, `style`, unbalanced tags) and, until open item R21 is fixed, also a comment saved through
  the service that sits near 10 MB and is mostly entities or no-break spaces: the escaped-size bound
  counts its stored `&nbsp;`/`&amp;` again (see "Open items" below). A table too wide to draw (more than about 17 columns on A4)
  prints each row as one `a | b | c` text line, with that row's images below the line. A tall image is
  scaled to one page and moves whole to the next page when it does not fit in the space left, leaving
  white space at the bottom of the previous page (ruling R13).

- **Dev note: run the align scripts before testing this module against a database.** Without
  `scr_align_1`, the list page loads but opening any record fails with "Could not load the
  scorecard. An unexpected error occurred. Reference: …". The server log (`Web.Server/logs/log-*.txt`,
  search for the reference) shows `SqlException: Invalid column name 'HasSfr3MetricsCard'` /
  `'HasSfr3AggregateCard'`. Create, edit, acknowledge, PDF and email fail the same way. Fix: run
  precondition step 1 on that database; no API restart is needed. (Seen on dev 2026-11-25, record 61.)
- The snapshot is frozen. `HasSfr3MetricsCard` and `HasSfr3AggregateCard` are stored columns written
  with the snapshot; no read path (detail, PDF, email) recomputes cards or rows from the live setting
  or views. Changing `scr.DepartmentScoreSourceMap` affects only scorecards submitted or edited
  afterwards.
- `ISummaryReportBuilder.BuildAsync` takes the department explicitly (BR-SCR-003). The caller resolves
  it once; the builder does not look it up, so create, edit and the live preview must pass the same one.
- SFR3 metrics window end: the old metrics query excludes the period end date
  (`EmployeeSummaryReportRepository.cs:54`), the aggregate query includes it (`:72-75`). CoreTrack keeps
  both as they were (metrics exclusive, aggregates inclusive). Open question (p).
- A LATE row with an empty duration is kept; only a known duration under 1 minute is dropped (old
  `:31-33`). Open question (o).
- 409 after signing: edit or delete (non-admin) of an employee-signed scorecard answers 409, as does
  any concurrency conflict (two acknowledges, edit versus acknowledge; `UnitOfWork.SaveChangesAsync`
  maps `DbUpdateConcurrencyException` to 409 for every module).
- The employee signs the version they read (`ScorecardDetailDto.Version` = `UpdatedAt` else `CreatedAt`, `RecordVersion`, shared with Performance Evaluation; BR-SIG-001). A supervisor edit committing within milliseconds of the signature is not caught (SECURITY-NOTES).
- The email after acknowledge is best-effort: a PDF or send failure is logged and never undoes the
  signature. The failure text shown to callers is generic.
- `POST /{id}/email` depends on status: if the employee has signed (Completed, or a live employee
  signature on a migrated Pending row) it re-sends the signed email (To evaluator, Cc employee, PDF);
  otherwise it sends the to-sign email to the employee, without attachment.
- D9: when `Email:From` or `Email:Smtp:Host` is empty the send is skipped with a logged warning, with
  no exception; callers cannot tell. A throttle and a "not configured" message wait for Plan 12.
- `Email:AppUrl` (the login link in emails) counts only as an absolute https URL (http only in
  Development); otherwise the link is left out. `Email:Smtp:AllowPlaintext` must be `true` to send
  without TLS to a non-loopback host; credentials are never sent in clear text.
- Signature caps: PNG data URL only, at most 2000 x 1000 px (read from the IHDR header, pixels never
  decoded) and at most 500,000 characters (`Application/Common/Records/SignatureImage.cs`). The client
  mirrors them in `shared/coretrack/lib/signatureLimits.ts` and scales the pad down; keep both in step.
  The PDF renderer also shows a blank for a signature over the caps.
- Agent comments are at most 4,000 characters. Supervisor Comments are rich text: at most 4,000
  characters of visible text, and at most 10,000,000 characters of HTML in all (images included; see
  BR-SCR-007 above). The evaluation period is at most 366 days (it bounds the Summary Report queries).
- PDF and record GETs are no-store (`[NoStore]`), including `/summary-report`; keep it on new GETs that
  return personal data. Controllers never write on GET (preview read-only, SECURITY-NOTES).
- Names on the detail and PDF are read live from HRIS, not frozen, because `scr.Scorecards` has no name
  columns (open question (t)). The Business Unit is the subject's CURRENT active roster team
  (`RosterTeamNames`, BR-ACC-010), blank when they are on none; never the HRIS team, whose ids differ.
- The SFR3 cards are hidden per page (acknowledgement page only), not per viewer: the employee can
  still see them on the detail page and the PDF while Pending (open question (s)).
- The default department 19 applies per source: an unmapped metrics source defaults to 19 even if the
  aggregate source is mapped, and the reverse (open question (u)).
- The old Edit and Download buttons regenerated everything live; any test that compares a signed PDF
  before and after a re-upload must expect no difference (BR-SCR-005).
- "Signed" means the EMPLOYEE signed (glossary); a supervisor-signed scorecard is Pending and still
  editable.

## Open items

- **R21: the PDF can print a hostile Supervisor Comment as raw markup, and render it slowly (open,
  2026-11-26).** `RichTextPdf.RendersAsHtml` reuses `RichText.PreCheck`, including the escaped-size bound
  (R19). Stored HTML is already escaped, so a comment the service accepted near 10 MB that is mostly
  entities or no-break spaces fails the PDF's check and prints as its stored string. The worst measured
  case (`<p>a` + 1,666,000 no-break spaces, a 1.67 MB request) rendered for over 9 minutes. Real comments
  cannot reach it (at most 6 × 1 MB images, 4,000 visible characters); a deliberately built one can.
  Fix: a PreCheck mode for the PDF without the R19 growth term; a test that every value the service
  accepts gives `RendersAsHtml == true`; cap whitespace runs or the PDF's text size. Details and
  measurements: `docs/SECURITY-NOTES.md`, "Plan 02 residuals".
- **Deferred minors from the rich-comments review (2026-11-26):**
  - Data-URL images inside pasted HTML skip the editor's size and count checks; the server refuses them on
    submit.
  - `RichTextPdf` keeps its own copy of the Scorecard limits.
  - The PDF's plain-text fallback logs no warning (R14).
  - The comment is parsed twice per form validation, and after a failed submit it is re-parsed on every
    keystroke (laggy with large screenshots).
