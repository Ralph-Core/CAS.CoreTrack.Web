# Performance Evaluation

## Purpose

A scored evaluation of an employee over an evaluation period. A supervisor (Team Lead and above)
fills in the employee, the evaluation date and the period, reviews the Summary Report (attendance
and, for SFR3 departments, SFR3 cards), scores every criterion of the template from 0 to 5, writes
the Developmental Action Plan and signs; the evaluation is then Pending. The overall score and its
rating band come from the weighted template (BR-PEV-001 to BR-PEV-004). The employee opens it and
signs, with nothing else to fill in (BR-PEV-005); it is then Completed and locked, and the signed PDF
is emailed (BR-PEV-007). HR Personnel, through the authorised-email list, get a view-only window onto
SFR3 evaluations (BR-PEV-011). Plan 03. Prototype:
`docs/superpowers/specs/2026-11-20-coretrack/prototype-reference.md` section 2, Performance
Evaluation, and System Settings, HR Access.

It differs from the Scorecard (`docs/modules/scorecard.md`), the lean record with no scores
(BR-SCR-006), by adding the scored template, the Developmental Action Plan and the rating band.

## Carried over vs new

Old portal paths are under `C:\Users\Ralph.Magat\repos\core-ops-portal` (read only), server in
`Core.Agile.OpsPortal.Web.Server`, client in `cas.opsportal.web.client/src/features/performance_evaluation`.

Carried over (verified in the old code, except as noted in BR-PEV-007):

| Behaviour | Rule | Old code |
|-----------|------|----------|
| Template weights 30 / 35 / 35 stored per section; score scale 0 to 5 | BR-PEV-001 | `Core/Models/Components/EvaluationScoring.cs:13-14`; `components/sections/PerformanceSection.jsx:82`; scale cited in `references/sql/SeedPerformanceEvaluationRatingScales.sql:20` |
| Section rating = average x weight / 100; overall = sum of average x weight / 100 over unrounded averages; literal divisor 100; flat-mean fallback when no weights | BR-PEV-002 | `EvaluationScoring.cs:76-84`, `:95-97`, `:17-22`, `:92-93`; `utils/index.js:192-203`, `:279-301`; `Persistence/Helpers/PerformanceEvaluationHelper.cs:496-515` |
| Round once to 3 decimals, half away from zero; never round a section first | BR-PEV-003 | `EvaluationScoring.cs:31-32`, `:24-27`, `:100-106`; `utils/index.js:205-220` |
| Bands start at 4.90 / 4.00 / 3.00 / 2.00 / 0.00; band = highest minimum the score reaches | BR-PEV-004 | `references/sql/SeedPerformanceEvaluationRatingScales.sql:26-35`; `Persistence/Repositories/PerformanceEvaluationRepository.cs:132-145`, `:200-207` |
| Employee acknowledgement is signature-only and auto-submits | BR-PEV-005 | `pages/EmployeeAcknowledgement.jsx:95-106`; `Persistence/Applications/PerformanceEvaluationService.cs:243` |
| Strengths and Areas for Improvement required, Additional Remarks optional | BR-PEV-006 | `utils/formSchema.js:61-73` |
| After the employee signs, email to the evaluator (To) and the employee (Cc); best-effort | BR-PEV-007 | `PerformanceEvaluationHelper.cs:76-108`; `PerformanceEvaluationService.cs:284` |

New in CoreTrack:

- Weights and the rating label saved with each evaluation (BR-PEV-008). The old update path re-read
  the live weights (`PerformanceEvaluationRepository.cs:373-377`) and the label was looked up on every
  read (`:132-145`).
- Per-department templates through `pev.DepartmentTemplateMap`, default template for the rest
  (BR-PEV-009). The old code hard-codes template 1.
- The Summary Report snapshot, with the SFR3 card flags frozen (BR-PEV-010). The old portal read both
  live.
- HR view-only mode through authorised emails (BR-PEV-011), settings page in Plan 10.
- The SFR3 Aggregate card never shows on the employee acknowledgement page (BR-PEV-005; open
  question (p)).
- Record visibility by access type and the senior-staff overlay on every action (BR-ACC-001,
  BR-ACC-003, BR-ACC-005): outside the caller's scope answers 404; a refused action on a visible
  record answers 409.
- One live signature per role (BR-SIG-006). The database index on `pev.Signatures` (EvaluationId,
  Role) is part of Plan 03 (BR-SIG-006 in the register).

## Main entities

Schema `pev` (`references/database/Sql/Performance_Evaluation_Schema.sql`, DESIGN NOTES at its top;
mappings follow `references/database/Current/pev_tables.sql`, ADR 0008):

- `pev.Evaluations`: the record, with `OverallScore` (decimal(6,3)), `RatingId` and `RatingLabel`
  (frozen, BR-PEV-008), Status (Pending / Completed, stored, BR-SIG-005), `SnapshotAt`, `DepartmentId`,
  the Developmental Action Plan text and soft delete (BR-SIG-007).
- `pev.Responses`: one row per scored criterion, with `SectionId` and `SectionPercentage`, the weight
  snapshot (BR-PEV-008).
- `pev.Signatures`: one row per role (supervisor, employee), BR-SIG-006.
- `pev.Templates`, `pev.Sections`, `pev.Criteria`: the evaluation form definition. A template used by
  an evaluation is not edited in place: copy it and deactivate the old one (schema section 2).
- `pev.RatingScales`: the bands, 3 decimals, optional `TemplateId` (BR-PEV-004).
- `pev.DepartmentTemplateMap`: department to template (BR-PEV-009).
- `pev.AttendanceRecords`, `pev.ScoreRecords`: the Summary Report snapshot, sharing `scr.ScoreSources`
  and `scr.DepartmentScoreSourceMap` with the Scorecard (BR-PEV-010).
- `app.HrAccessEmails` (Scope SFR3_PEV): the authorised HR emails (BR-PEV-011). Created by `Manual/app_align_3_HrAccessEmails.sql` (design in `Sql/App_Schema.sql` section 7); in `Current/` once Ralph refreshes it: see Preconditions.

The Summary Report builder is shared with the Scorecard (`docs/modules/scorecard.md`).

## Business rules

IDs are in `docs/BUSINESS-RULES.md`. BR-PEV-001 to BR-PEV-010 are `Proposed`; BR-PEV-011 is
`Open — decisions #2, #5, #6`.

- BR-PEV-001: template weights and scale.
- BR-PEV-002: section rating and overall.
- BR-PEV-003: 3-decimal rounding, once.
- BR-PEV-004: rating bands.
- BR-PEV-005: signature-only acknowledgement.
- BR-PEV-006: required text fields.
- BR-PEV-007: signed PDF emailed.
- BR-PEV-008: weights and label frozen per evaluation.
- BR-PEV-009: template per department.
- BR-PEV-010: Summary Report and SFR3 card flags frozen.
- BR-PEV-011: HR view-only.
- Related: BR-ACC-001 to BR-ACC-005, BR-ACC-007, BR-SIG-001 to BR-SIG-009, BR-SCR-002 and
  BR-SCR-003 (attendance and SFR3 cards), BR-NTF-001 (HR email on completion, Plan 11),
  BR-SYS-002 (HR Access settings, Plan 10).
- Open questions: (d) HR My Records, (p) SFR3 cards on the acknowledgement page, (v) scoring details
  and band labels, (w) the default template, (x) HR scope reading and decisions #2, #5, #6.

### Acceptance criteria

Test names use the rule ID, e.g. `BR_PEV_003_OverallOnBoundary_GetsHigherBand`.

- BR-PEV-001: Given the default template, then it has Skills and Knowledge 30%, Quantity and Quality
  of Work 35% and Approach to Work 35%, and a criterion score above 5 or below 0 is refused.
- BR-PEV-002: Given sections with criterion scores 3, 3, 3 (3 criteria, 30%), 4, 4, 4, 4, 4 (5
  criteria, 35%) and 5, 5, 5, 5 (4 criteria, 35%), when the evaluation is scored, then the section
  ratings are 0.900, 1.400 and 1.750 and the overall is 4.050.
- BR-PEV-002: Given 3 / 5 / 4 criteria whose scores sum to 8 / 15 / 12 at 30% / 35% / 35%, when it is
  scored, then the overall is 2.900 (not 2.901 and not 35/12 = 2.917).
- BR-PEV-002: Given a section with no scored criterion, when the evaluation is scored, then that
  section adds 0 and the other weights are not re-scaled.
- BR-PEV-003: Given an overall of exactly 4.000, then the band is Exceeds.
- BR-PEV-003: Given an overall of 4.8995 before rounding, when it is rounded, then it is 4.900 and the
  band is Outstanding.
- BR-PEV-003: Given an overall of 3.0004 before rounding, then it is 3.000 and the band is Meets.
- BR-PEV-004: Given overalls 4.900, 4.899, 4.000, 3.999, 3.000, 2.993, 2.000, 1.999, then the bands
  are Outstanding, Exceeds, Exceeds, Meets, Meets, Needs Improvement/Marginal, Needs
  Improvement/Marginal, Unsatisfactory.
- BR-PEV-005: Given a Pending evaluation, when the employee draws a signature on the acknowledgement
  page, then it submits without any other field and the status is Completed.
- BR-PEV-005: Given a department 19 evaluation, when the acknowledgement page loads, then no SFR3
  Aggregate card is shown; on data entry and the detail page it is shown.
- BR-PEV-006: Given a submit with Strengths empty or only spaces, then it is refused with "Strengths
  are required."; likewise "Areas for improvement are required." for the second field; Additional
  Remarks empty is accepted.
- BR-PEV-007: Given the employee signs, then one email goes to the evaluator with the employee on Cc;
  and when the build or send fails, then the evaluation is still Completed and the failure is logged.
- BR-PEV-008: Given a scored evaluation, when its template section weights and a band label are
  edited afterwards, then the evaluation's stored section weights, overall and label are unchanged
  when it is opened, downloaded or edited without touching the scores.
- BR-PEV-009: Given department 7 is mapped to template B, then a department 7 evaluation uses template
  B; given department 12 has no mapping, then it uses the default template.
- BR-PEV-010: Given the employee signed with 2 ABSENT rows and a department-19 evaluation, when the
  SFR3 file is re-uploaded and department 19 is removed from the SFR3-metrics setting, then the same
  2 ABSENT rows, the same scores and the same SFR3 cards are shown on the detail page and the PDF.
- BR-PEV-011: Given the email HR1@onecoredevit.com is in an active `app.HrAccessEmails` row, when it
  signs in, then it holds HR_PERSONNEL; given the row is inactive, then it does not.
- BR-PEV-011: Given an HR caller and an evaluation of a department 19 employee (Pending), when the
  detail is opened, then it opens read-only.
- BR-PEV-011: Given an HR caller and an evaluation whose stored department is not SFR3-mapped, when
  its id is opened, then the API answers 404 and the client shows "Not available".
- BR-PEV-011: Given an HR-only caller (only `performanceevaluation.view`) on a visible evaluation, when
  create, edit, delete, sign or email is attempted, then each answers 403 (missing permission).
- BR-PEV-011: Given a caller who holds the write permission through another access type (e.g. Team
  Lead) but reaches the evaluation only through HR reach, when a write is attempted, then it answers
  409 "Your access is view-only." (BR-ACC-001: each access type judged on its own).
- BR-PEV-011: Given an HR caller, then no other module and no Administration page is reachable
  (beyond their own My Records, open question (d)).
- BR-PEV-011: Given two HR emails in active rows, then both callers hold HR_PERSONNEL.

## Roles and permissions

Grants are in `references/database/Sql/App_Menus_And_Grants.sql`. Reach per access type is
BR-ACC-001; the table shows the action permissions only.

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin, OM, BPM, DL, STL, TL | `performanceevaluation.view` | List and open evaluations in their scope, download the PDF |
| Admin, OM, BPM, DL, STL, TL | `performanceevaluation.create` | Submit an evaluation for someone else (BR-ACC-004) |
| Admin, OM, BPM, DL, STL, TL | `performanceevaluation.edit` | Edit until the employee signs (Admin/OM/BPM any, DL/STL/TL their own, BR-SIG-002) |
| Admin, OM, BPM, DL, STL, TL | `performanceevaluation.delete` | Delete (Admin/OM/BPM any, even signed; DL/STL/TL their own, unsigned only, BR-SIG-002) |
| Admin, OM, BPM, DL, STL, TL | `performanceevaluation.email` | Send the evaluation to the employee to sign; re-send the signed copy (open question (e)) |
| Every access type except HR Personnel | `performanceevaluation.acknowledge` | Open and sign evaluations about themselves (BR-ACC-002) |
| Agent | `performanceevaluation.view` | Own evaluations only |
| HR Personnel | `performanceevaluation.view` | SFR3 evaluations only, read-only (BR-PEV-011) |

HR Personnel holds `performanceevaluation.view` and nothing else for this module (decision #2), so
every write is refused: 403 for an HR-only caller (missing permission, design §3.5), 409 "Your access is view-only." for a caller who holds the write permission through another access type but reaches the record only through HR reach; an HR user
cannot sign an evaluation about themselves unless they also hold another access type. The My Records
row is granted to all 8 access types including HR (BR-ACC-002); that deviates from the prototype's HR
sidebar (open question (d)).

## Endpoints

`api/performance-evaluations`, `PerformanceEvaluationsController` (one-line actions; scope is applied
in the services, ADR 0006). Outside the caller's scope answers 404, a refused action on a visible
record 409, a missing permission 403. Record, list and PDF responses are `[NoStore]`.

| Method | Route | Permission | Notes |
|--------|-------|------------|-------|
| POST | `/table` | `.view` | DataTable body plus `departmentId?` (the employee's CURRENT HRIS department) and `businessUnitId?` (the employee's CURRENT active roster team, BR-ACC-010). `[ReadDuringPreview]` |
| GET | `/dashboard-summary` | `.view` | `{ records, completed, pending, sfr3Employees }` over the rows the table lists |
| GET | `/mine` | `.view` | Evaluations about the caller, every status, newest first |
| GET | `/{id}` | `.view` | `EvaluationDetailDto`, including `version` (BR-SIG-001) |
| GET | `/template?employeeId=&departmentId=` | `.view` (+ `.create` with `employeeId`) | The form a create scores against (BR-PEV-009). With `employeeId` it is the employee's placement department's template, needs `.create` (403 otherwise) and the create scope; `departmentId` alone (or neither) gives that department's or the default template |
| GET | `/summary-report` | `.create` | Live Summary Report for the entry form; nothing is saved |
| POST | `/` | `.create` | Submit; Pending. Request limit 16 MB (rich action-plan fields carry screenshots; IIS `maxAllowedContentLength` must stay above it) |
| PUT | `/{id}` | `.edit` | Edit and re-score from the SAVED weights; 409 once the employee has signed. Same size limit |
| DELETE | `/{id}` | `.delete` | Soft delete (BR-SIG-002) |
| POST | `/{id}/acknowledge` | `.acknowledge` | `{ signature, version }`; Completed; then best-effort completed handlers and the signed email |
| GET | `/{id}/pdf` | `.view` | Attachment "{Last} {First} - Performance Evaluation.pdf", `nosniff`; HR may download an evaluation it can see |
| POST | `/{id}/email` | `.email` | Pending: to-sign email to the employee, Cc the sender. Signed: re-sends the signed email |
| GET | `/dropdowns/departments`, `/dropdowns/business-units?departmentId=`, `/dropdowns/employees?departmentId=&businessUnitId=` | `.view` | Roster pickers (BR-ACC-010). Departments and business units are scoped under the Performance Evaluation policy, so HR's department filter lists only the roster-team departments that are SFR3-mapped; employees under `EmployeeRecord` (no HR reach, never includes the caller) and need `businessUnitId` (`[BindRequired]`, 400 without it). Business Unit is required on the entry form ("Business Unit is required.") |

An employee with no active roster row gets 409 "This employee is not on the Team Roster. Add them to a team before creating a record about them." from `POST /`, `GET /template?employeeId=` and `GET /summary-report` (BR-ACC-010). The Business Unit on the detail and PDF is the subject's current roster team.

(`.view` etc. abbreviate `performanceevaluation.view` etc.)

Emails (BR-PEV-007): the signed email goes To the evaluator, Cc the employee, PDF attached, subject
"Performance Evaluation Acknowledgement | {employee name}"; the to-sign email goes To the employee, Cc
the requesting user, with the same subject. The old portal's "Scorecard Acknowledgement" wording was a
copy-paste and is not carried over. The HR copy is BR-NTF-001 (Plan 11): `IEvaluationCompletedHandler`
is the hook, and none is registered yet.

### Deviations from the Scorecard and from the old portal

- `POST /{id}/email` checks the caller as the supervisor signer (`EnsureCanSignAsync` with
  `SignerRole.Supervisor`); Scorecard checks view. So a caller whose only reach is HR gets 409
  view-only (BR-PEV-011), and the evaluation's own subject gets 409 even if they hold `.email` through
  another type. Status does not matter: a Completed evaluation can be re-sent.
- The PDF omits the SFR3 section when the evaluation has no frozen SFR3 card flag (as the Scorecard
  does); the old Word template printed "Not applicable". Section ratings print to 3 decimals.
- The template follows the employee's placement department, not the department the form sends: the
  client calls `GET /template?employeeId=` after picking the employee and scores that template; the
  request's `departmentId` is display only.
- On edit the saved rating label is kept while the overall is unchanged; when the overall changes the
  band is re-picked from the template's CURRENT bands, the only band table there is.

## Dependencies on other modules

- Scorecard (Plan 02): the shared Summary Report builder and SFR3 card rule (BR-SCR-002,
  BR-SCR-003, BR-SCR-005); `scr.ScoreSources` and `scr.DepartmentScoreSourceMap`.
- SFR3 Analytics (Plan 08): the SFR3 rows the cards read, `WHERE IsCurrent = 1` (BR-SFR3-005).
- Attendance: `app.StaffingLogsView` (entity `VwStaffing`, ADR 0008).
- Access (Plan 01): `IRecordScope` and the signature lifecycle (BR-ACC-001 to BR-ACC-005,
  BR-SIG-001 to BR-SIG-009).
- System Settings (Plan 10): the HR Access page that maintains `app.HrAccessEmails`
  (BR-SYS-002). Until then the table is seeded with HR1@onecoredevit.com.
- Notifications (Plan 11): the HR email on completion (BR-NTF-001) and the reminders
  (BR-NTF-003 to BR-NTF-005). BR-PEV-007 is only the evaluator and employee copy.
- Portal Home: the awaiting count and recent activity (BR-ACC-007, BR-ACC-008) and the My Records
  page `/performance-evaluations/my-records` (`docs/modules/dashboard.md`).

## Preconditions before merge or deploy

All are Ralph's steps (the SQL under `references/database/` is his, ADR 0008 section 5; agents write
the scripts and do not run them). The code maps objects that are not deployed yet, so **run these
before the API is used and before testing**, in this order:

1. `Manual/app_align_3_HrAccessEmails.sql` **first** (after `app_align_2_EmployeeSystemName.sql`).
   It creates `app.HrAccessEmails`; until it has run, **every authenticated request answers 500**,
   because the access lookup reads that table. It fails closed (nobody is granted HR), but the whole
   API is down, so this is a deploy precondition. Step 0 of the script sets `@SeedDevHrEmail`: `1`
   seeds HR1@onecoredevit.com (dev, 172.16.254.4); on production (172.16.254.3) set `0` unless Ralph
   confirms who owns that mailbox, because a listed email can view every SFR3 evaluation.
2. `Manual/pev_align_1_Sfr3CardFlags.sql`: adds `pev.Evaluations.HasSfr3MetricsCard` and
   `HasSfr3AggregateCard` (BR-PEV-010).
3. `Manual/pev_align_2_SignatureRoleUnique.sql`: the live-only unique index on `pev.Signatures`
   (EvaluationId, Role), BR-SIG-006.
4. `Sql/App_Menus_And_Grants.sql`, run twice on the same database; the second run must report 0
   changed. It carries the Performance Evaluation group (Data Entry, Dashboard, My Records).
5. Refresh `references/database/Current/` so it matches what is deployed (ADR 0008).
6. Migration `07_PerformanceEvaluation_Migration.sql`: its INSERT into `pev.Evaluations` must name both
   flag columns once step 2 has run. As read in the working copy the column list names neither, so
   migrated rows would carry NULL flags. Check this before running it.

Not a script: confirm in the super application that `login_credentials.user_email` is unique and
cannot be edited by the user, because the HR list trusts it (`docs/SECURITY-NOTES.md`, M1). The rule
for "the default template" is open question (w); as built it is TemplateId 1.

## Known gotchas

- The rounding order matters: average per section, weight, sum, round once to 3 decimals, then pick the
  band from the rounded value (BR-PEV-003). Rounding a section to 2 decimals first gives 2.901 instead
  of 2.900. Band edges: an overall of exactly 4.000 is Exceeds; 4.899 is Exceeds; 4.8995 rounds to
  4.900 and is Outstanding.
- Section ratings print to 3 decimals on the PDF, each rounded on its own, so the printed ratings can
  miss the printed overall by one rounding step; the overall is never recomputed from them.
- The client preview rounds with exact fractions, the server with C# `decimal`; at a .xxx5 midpoint of
  a repeating average they can differ in the last digit (BR-PEV-003). The server value is the saved one.
- The old bands have gaps (4.89 to 4.90); never compare with BETWEEN. Use "highest minimum reached"
  (BR-PEV-004).
- A band or template edit never reaches a saved evaluation: read the stored weights and label, not the
  live template (BR-PEV-008). The one exception is an edit that changes the overall, which re-picks the
  band from the current bands.
- The SFR3 card flags are frozen on the evaluation at create and on each edit before signing; the PDF
  and the detail follow the flags, not the current setting (BR-PEV-010).
- HR mode is judged differently from the cards: HR reach uses the evaluation's stored `DepartmentId`
  against the CURRENT SFR3-metrics setting (open question (x)). Removing a department from the setting
  hides its evaluations from HR even though their frozen cards still print.
- HR sees a non-SFR3 evaluation as a missing one: 404, not 403 or 409 (BR-ACC-005, BR-PEV-011). An
  HR-only caller gets 403 on writes (no permission); a caller whose only reach is HR gets 409 "Your
  access is view-only.". HR reaches no Scorecard, Coaching, PIP or OVR record (ADR 0006 amendment).
- An email on the HR list makes the caller hold HR_PERSONNEL for the request, beside any real access
  type.
- "Signed" means the EMPLOYEE signed (glossary); a supervisor-signed evaluation is Pending and still
  editable.
- The employee signs the version they read: `acknowledge` needs the `version` from the detail and
  answers 409 if the evaluation was edited since. The client closes the signature dialog on that 409
  and reloads, so the employee reviews and signs again.
- A migrated evaluation with no `pev.Responses` rows can never be edited (the posted scores must match
  the saved criteria exactly, so an empty set is refused). Not checked against the migration output.
- The old portal recomputed the Summary Report on every open and PDF; any test comparing a signed PDF
  before and after an SFR3 re-upload must expect no difference (BR-PEV-010).
- Template weights are not forced to add up to 100 (open question (y)).
- The three rich-text fields (Strengths, Areas for Improvement, Additional Remarks) share the open
  Scorecard PDF size-bound issue R21 (`docs/SECURITY-NOTES.md`).
