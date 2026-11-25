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
- `app.HrAccessEmails` (Scope SFR3_PEV): the authorised HR emails (BR-PEV-011). Not yet in
  `references/database/Sql/` or `Current/`: see Preconditions.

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
  409 "View-only access" (BR-ACC-001: each access type judged on its own).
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
| Admin, OM, BPM, DL, STL, TL | `performanceevaluation.email` | Send the evaluation to the employee to sign (open question (e)) |
| Every access type except HR Personnel | `performanceevaluation.acknowledge` | Open and sign evaluations about themselves (BR-ACC-002) |
| Agent | `performanceevaluation.view` | Own evaluations only |
| HR Personnel | `performanceevaluation.view` | SFR3 evaluations only, read-only (BR-PEV-011) |

HR Personnel holds `performanceevaluation.view` and nothing else for this module (decision #2), so
every write is refused: 403 for an HR-only caller (missing permission, design §3.5), 409 "View-only access" for a caller who holds the write permission through another access type but reaches the record only through HR reach; an HR user
cannot sign an evaluation about themselves unless they also hold another access type. The My Records
row is granted to all 8 access types including HR (BR-ACC-002); that deviates from the prototype's HR
sidebar (open question (d)).

## Endpoints

Not built yet. The controller and route list are added with Plan 03's API task. The same status
rules as the Scorecard apply: outside the caller's scope answers 404, a refused action on a visible
record 409, a missing permission 403; record and PDF responses are no-store.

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

All are Ralph's steps (the SQL under `references/database/` is his, ADR 0008 section 5); the
business analyst only lists them. Raised for **database-engineer**:

1. `pev.Evaluations` has no `HasSfr3MetricsCard` / `HasSfr3AggregateCard` columns in
   `Current/pev_tables.sql`; BR-PEV-010 needs them (as `Manual/scr_align_1_Sfr3CardFlags.sql` did for
   Scorecard).
2. `app.HrAccessEmails` is in neither `Sql/` nor `Current/`. BR-PEV-011 needs it (Scope SFR3_PEV, an
   active flag, seed HR1@onecoredevit.com).
3. A live-only unique index on `pev.Signatures` (EvaluationId, Role), as in BR-SIG-006.
4. A rule for "the default template" (open question (w)).
5. Re-run `Sql/App_Menus_And_Grants.sql` for the Performance sidebar pattern used by Scorecard
   (Dashboard and My Records pages).

## Known gotchas

- The rounding order matters: average per section, weight, sum, round once to 3 decimals, then pick the
  band from the rounded value (BR-PEV-003). Rounding a section to 2 decimals first, or comparing the
  band to an unrounded value, gives 2.901 instead of 2.900 or puts 4.8995 in Exceeds.
- The old bands have gaps (4.89 to 4.90); never compare with BETWEEN. Use "highest minimum reached"
  (BR-PEV-004).
- A band or template edit never reaches a saved evaluation: read the stored weights and label, not the
  live template (BR-PEV-008).
- "Signed" means the EMPLOYEE signed (glossary); a supervisor-signed evaluation is Pending and still
  editable.
- HR sees a non-SFR3 evaluation as a missing one: 404, not 403 or 409 (BR-ACC-005, BR-PEV-011).
- The old PDF and the old email said "Scorecard Acknowledgement" for evaluations
  (`PerformanceEvaluationHelper.cs:48`, `:101`); CoreTrack wording is to be set in the email task.
- The old portal recomputed the Summary Report on every open and PDF; any test comparing a signed PDF
  before and after an SFR3 re-upload must expect no difference (BR-PEV-010).
