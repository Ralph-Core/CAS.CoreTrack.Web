# CoreTrack Plan 08: SFR3 Analytics

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Mon Dec 21 – Tue Dec 22, 2026 (timeline 2.5.8). **Depends on:** Plans 00 and 02
(SFR3 reads in `SummaryReportBuilder`).

**Goal:**

- **Imports:** Performance Metrics and Scorecard Aggregate files are imported with `IsCurrent`
  versioning. Each file is logged as an import batch with its failed rows; names are matched to
  `app.EmployeeRosters.EmployeeSystemName`; unmatched rows can be linked to an employee later.
- **Analytic Dashboard:** tabs Overview, Teams, Employees, Trends, Deep Dives, Guide |
  Performance Metrics, Scorecard Aggregate; the reporting period filter (Month / Quarter /
  Year); health bands; the at-risk watchlist.

**Architecture:**

- Map the `sfr3` tables (`ImportBatches`, `PerformanceMetrics`, `ScorecardAggregates`).
- `Sfr3Importer`: parse → validate → match → in **one transaction**, set `IsCurrent = 0` on the
  matching current rows and insert the new rows.
- Writes need `QUOTED_IDENTIFIER` / `ANSI_NULLS ON` (filtered indexes). EF's SqlClient session
  defaults satisfy this; a test asserts it.
- `Sfr3Analytics` is pure: health band, at-risk, period aggregation.
- Keeping the uploaded file is deferred (`Manual/Deferred/sfr3_align_3_FileStorage.sql`).
  Run it only if Ralph decides to.

**Spec:**
- `business-rules-reference.md` §7;
- `prototype-reference.md` §2 SFR3;
- `SFR3_Schema.sql`, `Manual/sfr3_align_2_IsCurrent.sql`, `Migration/04_SFR3_Migration.sql`;
- old portal `src/features/sfr3` (the upload dialogs, columns and dashboard calculations).

## Global constraints

Design §3. Branch `ct/08-sfr3`. Permissions: `sfr3.view`, `sfr3.create` (import).
`ScopePolicies.Sfr3`: Admin, OM and BPM only (BR-SFR3-001).

## Review focus

1. Re-uploading the same file leaves exactly one current row per person + period + cadence,
   and the older copy is kept with `IsCurrent = 0` (BR-SFR3-005).
2. A failing row is listed in the batch's errors and never silently skipped (BR-SFR3-006).
3. Health bands: 80 → Green, 79.99 → Yellow, 60 → Yellow, 59.99 → Red, null → Grey
   (BR-SFR3-002).
4. At-risk: Red now, OR 2 consecutive Red periods, OR a drop of 10 or more points against the
   previous period (BR-SFR3-003).
5. A Team Lead calling any SFR3 endpoint gets 403. Their SFR3 numbers reach them only inside
   scorecards and evaluations.

## Tasks

### Task 1: Rules (business-analyst)

- [ ] Register BR-SFR3-001…007. Cite the old dashboard's band and watchlist code.
- [ ] Create `docs/modules/sfr3-analytics.md`.
- [ ] Commit `docs: sfr3 rules`.

### Task 2: Mapping (database-engineer)

- [ ] Map the three tables and the filtered unique indexes (`.HasFilter("[IsCurrent] = 1")`).
- [ ] Confirm `sfr3_align_2_IsCurrent.sql` and `04_SFR3_Migration.sql` have run.
- [ ] Commit `feat(sfr3): map the SFR3 schema`.

### Task 3: Importer (backend-engineer)

**Files:** `Application/Features/Sfr3/{Sfr3Importer,Sfr3FileParser,ImportBatchDto}.cs`,
`Infrastructure/...` (if the parser needs a package, use the one the old portal uses; ask
before adding a new one), tests.

- [ ] `POST /api/sfr3/imports/{metrics|aggregates}` (multipart) returns the batch with its
  counts and row errors. `GET /api/sfr3/imports` lists batches; `GET /{id}` shows one.
- [ ] Unmatched rows: `GET /api/sfr3/unmatched`; `POST /api/sfr3/unmatched/{id}/link` sets
  `EmployeeId` (BR-SFR3-004).
- [ ] Tests:
  - `BR_SFR3_005_reupload_flips_current_in_one_transaction`;
  - `BR_SFR3_006_bad_rows_listed`;
  - `BR_SFR3_004_unmatched_kept_with_null_employee`;
  - `BR_SFR3_007_no_edit_or_delete_endpoints` (a reflection test over the controller's routes).
- [ ] Commit `feat(sfr3): versioned import with batches`.

### Task 4: Analytics (backend-engineer)

- [ ] `GET /api/sfr3/dashboard?grain=&period=` returns overview, teams, employees, trends and
  deep dives as separate DTO sections, with a partial-period note (for example "1 of 3
  months").
- [ ] `Sfr3Analytics` unit tests: `BR_SFR3_002_bands` (a theory over the boundaries) and
  `BR_SFR3_003_watchlist` (three triggers).
- [ ] Commit `feat(sfr3): analytic dashboard read model`.

### Task 5: Client (frontend-engineer)

- [ ] Dashboard tabs as in the prototype. The reporting period controls are short and side by
  side, right-aligned, with the partial note underneath (left-aligned on phones).
- [ ] The Performance Metrics and Scorecard Aggregate tabs have the old toolbars, columns and
  upload dialogs, plus an import result dialog listing the failed rows and an unmatched-names
  panel.
- [ ] Commit `feat(sfr3-client): analytic dashboard and imports`.

### Task 6: Verify and hand off

- [ ] Run build, test and lint. Upload a sample file twice and confirm one current row each.
- [ ] Compare one month's dashboard figures with the old portal, which shows **all** copies.
  Document every expected difference in gotchas.
- [ ] Get code-reviewer approval.
