# CoreTrack Plan 03: Performance Evaluation (+ HR view-only)

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Mon Dec 7 – Thu Dec 10, 2026 (timeline 2.5.3). ▲ This plan absorbs feature 1,
HR view-only (design §5). **Depends on:** Plans 00 and 02 (`SummaryReportBuilder`, SFR3 cards,
PDF).

**Goal:** Build the Performance Evaluation module:

- the template-driven, weighted score with 3-decimal rounding and bands;
- department templates;
- a snapshot of the weights and the rating label;
- the employee's signature-only acknowledgement;
- the PDF and the email to the evaluator and the employee;
- the HR view-only mode (server rules and client shell).

**Architecture:**

- The `pev` entities (`Templates`, `Sections`, `Criteria`, `RatingScales`,
  `DepartmentTemplateMap`, `Evaluations`, `Signatures`, `Responses`, `AttendanceRecords`,
  `ScoreRecords`).
- `EvaluationScoring` is a pure static class: section rating, overall score, band.
- `EvaluationService` uses `IRecordScope` with `ScopePolicies.EmployeeRecord`.
- HR view-only is a scope policy flag. `ScopePolicies.PerformanceEvaluationHr` applies when
  the caller's email is in the HR Access list (Plan 10 builds the settings page; this plan
  reads a table seeded with `HR1@onecoredevit.com`). The policy gives `Reach = All`, filtered to
  SFR3-mapped departments, read-only.

**Spec:**
- `business-rules-reference.md` §2 (BR-PEV-001…011);
- `prototype-reference.md` §2 Performance Evaluation;
- `references/database/Sql/Performance_Evaluation_Schema.sql`, `Migration/07_PerformanceEvaluation_Migration.sql`;
- old portal `src/features/performance_evaluation` (read only).

## Global constraints

Design §3. Branch `ct/03-performance-evaluation`. Permissions:
`performanceevaluation.view/create/edit/delete/acknowledge/email`.

## Decisions

| # | Default if unanswered |
| --- | --- |
| 2 (HR scope) | D2: SFR3 PEV only, via the authorized-email list |
| 5 (HR sees Pending) | Yes |
| 6 (several HR emails) | Yes |

Each one is a data or policy flag, so a later answer needs no code change.

## Review focus

1. An overall of exactly 4.000 gets Exceeds, and 4.899 gets Exceeds. Rounding happens once,
   to 3 decimals, before the band is picked (BR-PEV-003).
2. A template edit after scoring leaves the stored weights and label untouched (BR-PEV-008).
3. An HR user opening a non-SFR3 evaluation id gets 404, and the client shows "Not available".
   Every write as HR is refused. HR sees no other module and no Administration.
4. The employee acknowledgement page shows no SFR3 Aggregate and submits on signature alone.
5. A department with no template map uses the default template (BR-PEV-009).

## Tasks

### Task 1: Rules (business-analyst)

- [ ] Register BR-PEV-001…011 (BR-PEV-011 is `Open — decisions #2, #5, #6`, with the defaults
  above). Cite the old portal's scoring code for 001–004.
- [ ] Create `docs/modules/performance-evaluation.md`. Add a glossary entry for rating band.
- [ ] Commit `docs: performance evaluation rules`.

### Task 2: Schema mapping and the HR access table (database-engineer)

- [ ] Map every `pev` table (ADR 0003). The `Evaluations.Status` CHECK becomes
  `RecordStatus`.
- [ ] Add `app.HrAccessEmails` to `App_Schema.sql`, as a new section with a DESIGN NOTES
  entry:
  - columns: `HrAccessEmailId`, `Email` (unique while `IsDeleted = 0`), `Scope`
    (`N'SFR3_PEV'`, CHECK), `IsDeleted` and audit columns;
  - seed: `HR1@onecoredevit.com`.
  Ralph applies the section twice.
- [ ] Confirm that `07_PerformanceEvaluation_Migration.sql` has run on the dev copy.
- [ ] **My records menu row:** add a `My Records` row for `/performance-evaluations/my-records`
  to `references/database/Sql/App_Menus_And_Grants.sql` (the fresh-build `#Menus` table and the
  align script), granted to all 8 access types, including HR (BR-ACC-002; HR-only edge: open question (d)).
  See `docs/ADDING-A-MODULE.md`, "My records page".
- [ ] Commit `feat(pev): map the evaluation schema and HR access table`.

### Task 3: Scoring rules (backend-engineer)

**Files:** `Application/Features/PerformanceEvaluations/EvaluationScoring.cs`,
`tests/.../PerformanceEvaluation/EvaluationScoringTests.cs`

- [ ] `SectionRating(scores, weight)` = average × weight (BR-PEV-002).
- [ ] `Overall(sections)` = the sum, rounded to 3 decimals (away from zero, to match the server
  rule in the old portal; check it and cite).
- [ ] `Band(overall, scales)` = the highest band whose minimum the overall reaches.
- [ ] Tests:
  - `BR_PEV_002_section_rating_is_average_times_weight`;
  - `BR_PEV_003_boundary_400_is_exceeds`;
  - `BR_PEV_003_boundary_490_is_outstanding`;
  - `BR_PEV_004_each_band` (theory: 1.999, 2.0, 2.999, 3.0, 3.999, 4.0, 4.899, 4.9, 5.0);
  - `BR_PEV_001_weights_sum_to_100`.
- [ ] Commit `feat(pev): scoring rules`.

### Task 4: Service and endpoints (backend-engineer)

**Files:** `Application/Features/PerformanceEvaluations/*`,
`Web.Server/Controllers/PerformanceEvaluationsController.cs`, tests.

The endpoints mirror Scorecard (Plan 02 Task 4), plus:

| Endpoint | Behaviour |
| --- | --- |
| `GET /template?departmentId=` | The department's template, or the default (BR-PEV-009). |
| `POST` / `PUT` | Store `Responses` with the template's `SectionId` and percentage, the overall score, `RatingId` and `RatingLabel` (BR-PEV-008). Strengths and Areas are required (BR-PEV-006). The Summary Report snapshot comes from Plan 02's builder. |
| `POST /{id}/acknowledge` | Signature only → Completed (BR-PEV-005). Snapshot frozen (BR-PEV-010). PDF emailed to the evaluator and the employee (BR-PEV-007). |

- [ ] HR view-only:
  - `ICurrentUser.Email` in `app.HrAccessEmails` → the HR policy; (as built: the match is on the directory's canonical email for the login, not the token claim, which is always null)
  - lists show SFR3-mapped departments only;
  - every write throws 409 "View-only access" (BR-PEV-011);
  - a downloadable record is available via `GET /{id}/pdf`.
- [ ] Add the awaiting-signature and recent-activity sources.
- [ ] Tests:
  - `BR_PEV_008_template_change_does_not_alter_saved_result`;
  - `BR_PEV_009_unmapped_department_uses_default_template`;
  - `BR_PEV_011_hr_sees_only_sfr3`;
  - `BR_PEV_011_hr_non_sfr3_is_404`;
  - `BR_PEV_011_hr_write_refused`;
  - the BR-SIG and BR-ACC set as in Plan 02.
- [ ] Commit `feat(pev): evaluation service, endpoints and HR view-only rules`.

### Task 5: Client (frontend-engineer)

**Files:** `src/features/performanceEvaluations/...`;
`src/shared/coretrack/components/{RatingScaleCard,HrModeShell}.tsx`;
`src/shared/coretrack/lib/scoring.ts` (a mirror of the scoring rules for the live preview; the
server is the authority).

- [ ] **Entry:**
  - inline Employee Information (reused from Plan 02);
  - Summary Report section;
  - Performance Assessment section: `RatingScaleCard` with the live band; three section tables
    (Criteria | Score | Note / Remarks); the overall score;
  - Developmental Action Plan;
  - Evaluation Summary;
  - Submit.
- [ ] **Detail:** editable until acknowledged, with an "Update Scorecard" bar when changed; the
  SFR3 Aggregate sits after the Summary Report.
- [ ] **Acknowledge:** signature only, auto-submits; no Aggregate.
- [ ] **HR mode** (when `verify_token` reports HR access, or in the HR preview):
  - the blue `HrViewOnlyBar`;
  - the sidebar shows only Performance Evaluation → Dashboard;
  - the row menu has View Evaluation Detail and Download Evaluation Record only;
  - other routes redirect to that dashboard;
  - a 404 shows "Not available".
- [ ] **My records page** at `/performance-evaluations/my-records` (route constant in
  `routes.config.tsx`; title "Performance Evaluation Records"): only records about the signed-in
  employee, from `GET /mine`. Home's row links here. See `docs/ADDING-A-MODULE.md`, "My records
  page".
- [ ] Commit `feat(pev-client): evaluation pages and HR view-only mode`.

### Task 6: Verify and hand off

- [ ] Run build, test and lint. Walk through the lifecycle for TL → agent → PDF/email. Check
  the boundaries in the UI (4.000).
- [ ] As HR, through both the preview and a real HR test account: only SFR3 records, a
  non-SFR3 id shows "Not available", no writes.
- [ ] Spot-check 5 migrated evaluations against the old portal (overall, label, Summary
  Report).
- [ ] Add gotchas (rounding, template snapshot) to `docs/modules/performance-evaluation.md`.
  Get code-reviewer and security-auditor approval (HR mode).

## Produces

`EvaluationScoring`, `app.HrAccessEmails` with its policy, `HrModeShell`, and the
evaluation-completed event that Plan 12 hooks: an `IEvaluationCompletedHandler` called inside
acknowledge.
