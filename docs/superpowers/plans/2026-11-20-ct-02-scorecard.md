# CoreTrack Plan 02: Scorecard

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Thu Dec 3 – Fri Dec 4, 2026 (timeline 2.5.2). **Depends on:** Plans 00 and 01.

**Goal:** Build the Scorecard module with field parity with the live portal and the prototype
layout. It includes the frozen Summary Report snapshot, the SFR3 cards for SFR3-metric
departments, the signature lifecycle, the PDF, and the signed-PDF email.

**Architecture:**

- `scr` schema entities, mapped per ADR 0003.
- `ScorecardService` uses `IRecordScope` with `ScopePolicies.EmployeeRecord`, and
  `RecordLifecycle` (completion = employee signed).
- `SummaryReportBuilder` (Application, pure + `IQueryExecutor`) is **shared with PEV**. It
  builds attendance from `app.StaffingLogsView` (entity `VwStaffing`; ADR 0008) and the SFR3 metrics and aggregates
  `WHERE IsCurrent = 1`. The output is written to `scr.AttendanceRecords` /
  `scr.ScoreRecords` at submit, and refreshed on edit until signed.
- This plan also implements `IPdfRenderer` (D3) and a direct SMTP `IEmailSender`, the first
  ones the project needs.

**Spec:**
- `business-rules-reference.md` §0 and §1 (BR-SCR-001…006);
- `prototype-reference.md` §2 Scorecard;
- `references/database/Sql/Scorecard_Schema.sql` (DESIGN NOTES), `Migration/06_Scorecard_Migration.sql`;
- old portal `core-ops-portal/cas.opsportal.web.client/src/features/scorecard` and its server
  controller and email template (read only).

## Global constraints

Design §3. Branch `ct/02-scorecard`. Permissions: `scorecard.view/create/edit/delete/acknowledge/email`.

## Decisions

D3 (PDF library; confirm on day 1). D9 (sender address): until it is answered, the sender is
configuration `Email:From`, left empty in committed settings, and sending is skipped with a
logged warning when it is empty.

## Review focus

1. A scorecard signed by the employee shows the same Summary Report after a re-upload of its
   SFR3 file (BR-SIG-008, BR-SCR-005).
2. A TL cannot open, edit, delete or download another team's scorecard: each answers 404.
3. Edits after the employee signs are refused (409). Admin may still delete a signed record;
   a TL may not (BR-SIG-002).
4. The SFR3 cards appear only for departments in the SFR3-metrics setting (default 19), on
   data entry and detail, never on the employee acknowledgement page.
5. A LATE under 1 minute is dropped; the period is inclusive at both ends (BR-SCR-002).

## Tasks

### Task 1: Rules (business-analyst)

- [ ] Register BR-SCR-001…006 in `docs/BUSINESS-RULES.md`, status `Proposed`.
- [ ] Verify each carried-over rule against the old portal and cite `file:line` in the
  rationale.
- [ ] Create `docs/modules/scorecard.md` from the template: purpose, entities, rule IDs, roles,
  dependencies on SFR3 and Attendance.
- [ ] Add a glossary entry for Summary Report.
- [ ] Commit `docs: scorecard rules`.

### Task 2: Schema mapping and seeds (database-engineer)

**Files:** `Domain/.../Tables/Scr/{ScoreSource,DepartmentScoreSourceMap,Scorecard,ScorecardSignature,ScorecardAttendanceRecord,ScorecardScoreRecord}.cs`
+ configurations. Class names stay unique across schemas; use `--table-name/--key` if you
generate skeletons.

- [ ] Map every `scr` table exactly: CHECK values become string constants, and filtered
  indexes become `HasFilter`.
- [ ] Add a settings source for the SFR3-metrics departments: `scr.DepartmentScoreSourceMap`
  (seeded with dept 19).
- [ ] Confirm with Ralph that `06_Scorecard_Migration.sql` has run on the dev copy. If not,
  note it in the hand-off; Plan 11 checks it.
- [ ] **My records menu row:** add a `My Records` row for `/scorecards/my-records` to
  `references/database/Sql/App_Menus_And_Grants.sql` (the fresh-build `#Menus` table and the
  align script), granted to all 8 access types, including HR (BR-ACC-002; HR-only edge: open question (d)). See
  `docs/ADDING-A-MODULE.md`, "My records page".
- [ ] Commit `feat(scr): map the scorecard schema`.

### Task 3: Summary Report builder (backend-engineer)

**Files:** `Application/Features/Shared/SummaryReport/{SummaryReportBuilder,SummaryReportDto,AttendanceRules,Sfr3Rules}.cs`,
`tests/.../Scorecard/SummaryReportBuilderTests.cs`

- [ ] `AttendanceRules.Count(staffings, periodStart, periodEnd)`:
  - Tag ABSENT/LATE/UNDERTIME;
  - `ShiftDate` between the period ends inclusive;
  - a LATE under 1 minute is dropped.
- [ ] SFR3:
  - metrics: `start_of_period >= start AND < end` (end excluded, old rule);
  - aggregates: month within the period, both ends;
  - `IsCurrent = 1`;
  - only when the department is mapped (BR-SCR-003).
- [ ] Tests:
  - `BR_SCR_002_late_under_one_minute_is_dropped`;
  - `BR_SCR_002_period_is_inclusive`;
  - `BR_SCR_003_sfr3_cards_only_for_mapped_departments`;
  - `BR_SCR_003_unmapped_settings_default_to_department_19`.
- [ ] Commit `feat(scr): summary report builder`.

### Task 4: Scorecard service and endpoints (backend-engineer)

**Files:** `Application/Features/Scorecards/*`, `Web.Server/Controllers/ScorecardsController.cs`,
`tests/.../Scorecard/ScorecardServiceTests.cs`

Endpoints under `api/scorecards`:

| Endpoint | Permission | Behaviour |
| --- | --- | --- |
| `POST /table` | `.view` | Scoped; old portal filters (Search, Department, Business Unit). |
| `GET /mine` | `.view` | Records about me. |
| `GET /{id}` | `.view` | `EnsureCanViewAsync`. |
| `POST` | `.create` | Supervisor signature required. Snapshot written; Status Pending; `EnsureCanCreateAboutAsync` (no self-records). |
| `PUT /{id}` | `.edit` | Until signed. Snapshot refreshed. |
| `DELETE /{id}` | `.delete` | Delete rules; sets `IsDeleted`. |
| `POST /{id}/acknowledge` | `.acknowledge` | Subject only. Comments/commitments + signature; Status Completed; snapshot frozen. |
| `GET /{id}/pdf` | `.view` | Scoped; renders with `IPdfRenderer`. |
| `POST /{id}/email` | `.email` | Sends the signed PDF to the old portal's recipients. |
| `GET /dropdowns/...` | `.view` | Departments, business units, employees, as the old dialog loads them. |

- [ ] Validators mirror BR-SCR-001.
- [ ] `ScorecardAwaitingSource` and `ScorecardRecentSource` for Plan 01.
- [ ] Implement `IPdfRenderer` (D3, layout copied from the old template) and `SmtpEmailSender`
  (configuration `Email:*`; no credentials committed).
- [ ] Tests:
  - `BR_SIG_002_edit_after_employee_signs_is_refused`;
  - `BR_SIG_002_tl_cannot_delete_signed`;
  - `BR_SIG_002_admin_can_delete_signed`;
  - `BR_ACC_004_cannot_create_about_self`;
  - `BR_ACC_005_other_team_returns_404`;
  - `BR_SCR_005_snapshot_frozen_after_acknowledge`;
  - `BR_SIG_006_second_employee_signature_refused`.
- [ ] Commit `feat(scr): scorecard service, endpoints, PDF and email`.

### Task 5: Client (frontend-engineer)

**Files:** `src/features/scorecards/{api,queries,types,schema}.ts`;
`components/{EmployeeInformationSection,SummaryReportSection,Sfr3MetricsCard,Sfr3AggregateCard,columns}.tsx`
(the SFR3 cards go to `src/shared/coretrack/components/sfr3/` so that PEV reuses them);
`pages/{ScorecardDashboardPage,ScorecardEntryPage,ScorecardDetailPage,ScorecardAcknowledgePage,MyScorecardsPage}.tsx`

- [ ] **Dashboard:** summary tiles; New record; Export CSV; toolbar; table with
  `RowActionsMenu` (View, Download PDF, Email | Delete; status-aware).
- [ ] **Entry:** inline Employee Information. Changing the department reloads the BUs and
  employees and picks the first employee. `PeriodPicker` pills; a live Summary Report; Supervisor
  Comments; `SignHerePad`; Submit. Required messages show inline on submit.
- [ ] **Detail:** `RecordPageShell` with Employee Information, Evaluation Summary Report,
  Comments, `SignaturesPanel`, and a lock banner after acknowledgement.
- [ ] **Acknowledge:** Agent Comments/Commitments + Sign Here + Submit. No SFR3 Aggregate here.
- [ ] Show the "SFR3 department only" tag on the SFR3 cards.
- [ ] **My records page** (`MyScorecardsPage`) at `/scorecards/my-records` (route constant in
  `routes.config.tsx`; title "Scorecard Records"): only records about the signed-in employee, from
  `GET /mine`. Home's Scorecard row links here. See `docs/ADDING-A-MODULE.md`, "My records page".
- [ ] Commit `feat(scr-client): scorecard pages`.

### Task 6: Verify and hand off

- [ ] Run build, test and lint. Walk through the full lifecycle (create as TL → acknowledge as
  the agent → PDF → email to a test inbox) and the role checks (TL other team → 404 page;
  HR → read-only).
- [ ] Spot-check 5 migrated scorecards against the old portal's screens: the same attendance
  counts and SFR3 rows.
- [ ] Add gotchas to `docs/modules/scorecard.md`. Get approval from code-reviewer and
  security-auditor (the email and PDF paths).

## Produces

`SummaryReportBuilder`, the SFR3 card components, `IPdfRenderer`, and `SmtpEmailSender`, all
reused by Plans 03 and 12.
