# CoreTrack Plan 13: Executive view

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Wed Jan 13 – Mon Feb 15, 2027 (timeline Phase 3). Feb 4–5 (3.4.5) goes to Plan 14
unless decision 25 brings Repository/Wiki into scope. **Depends on:** Plans 00–12.
**Milestone:** Executive View ready for internal review, Feb 15.

**Goal:** Build the management overview from the stakeholder reference designs:

- Overview: greeting, pending sign-offs, KPIs, TRACK lens cards, project cards;
- Reporting & Analytics;
- Performance Management with individual scorecards;
- Policies & Sign-offs;
- links back into the Portal view.

Every figure comes from `[cas.coretrack]` through the `exe` views, and every KPI has an agreed
source and definition before it is built.

**Architecture:**

- New `references/database/Sql/Executive_Schema.sql`: schema `exe` with read-only views over
  the module schemas (`exe.vw_PendingSignOffs`, `exe.vw_KpiMonthly`, `exe.vw_ProjectSummary`,
  …), defined from the Task 1 answers.
- `ExecutiveService` reads the views through `IRecordScope` where records are listed.
- The client gets an `ExecutiveLayout`:
  - top nav on one row from 1280 px;
  - the fixed subtle background (dot grid, rings, red glow);
  - the CORETRACK lockup at 38 px.
- Records clicked here open the Portal route (BR-EXE-001).

**Spec:**
- `prototype-reference.md` §3;
- `business-rules-reference.md` §12;
- reference HTML in `Documents\Coretrack\References`: `coretrack.html`,
  `ops_portal_dashboard_redesign.html`, `sfr3_aapm_reporting_analytics.html`,
  `sfr3_aapm_performance_management.html`, `sfr3_aapm_scorecard_a_reyes.html`,
  `sfr3_aapm_policies_signoffs.html`, `sfr3_aapm_signoff_confidentiality.html`.

## Global constraints

Design §3. Branch `ct/13-executive-view`. New permission `executive.view` (added to the
catalog in `App_Schema.sql`) is granted per decision 24.

## Decisions (Task 1 settles these with stakeholders on Jan 13–14)

| # | Decision | No answer by Jan 14 |
| --- | --- | --- |
| 21 | Sources for SLA, turnaround, ticket volume and CSAT | The KPI tile shows "Source pending" — no sample numbers in production |
| 22 | Project KPI weighting | Unweighted average, labelled |
| 23 | "Pending sign-off" definition | Records about the viewer's scope with Status Pending, across the five record modules plus unsigned policy acknowledgments; written as BR-EXE-003 |
| 24 | Executive view roles | Admin, OM, BPM |
| 25 | Repository and Wiki in phase 1 | Out; their slot goes to Plan 14 |

## Tasks

### Task 1: Confirm scope (business-analyst, Jan 13–14; timeline 3.1)

- [ ] Prepare a one-page decision sheet for decisions 21–25. It is stakeholder-facing: plain
  language, no AI mention.
- [ ] Record the answers as BR-EXE-002… and as ADR 0008 (executive data sources).
- [ ] Tell Ralph about the decision 25 outcome (it moves Plan 14).

### Task 2: Executive data (database-engineer, Jan 15–18; timeline 3.2.1)

- [ ] Write `Executive_Schema.sql` with the views. Each view has a DESIGN NOTES entry naming
  the KPI and its rule ID. The script is re-runnable (`CREATE OR ALTER VIEW`); Ralph applies
  it twice.
- [ ] Commit `feat(exe): executive schema and KPI views`.

### Task 3: Data connections (backend-engineer, Jan 19; timeline 3.2.2)

- [ ] Endpoints under `api/executive`: `overview`, `reporting?period=`, `performance`,
  `performance/{employeeId}`, `policies`, `policies/{documentId}`. Each is scoped.
- [ ] Tests per KPI definition (`BR_EXE_*`).

### Task 4: Layout and navigation (frontend-engineer, Jan 20; timeline 3.3)

- [ ] `ExecutiveLayout`, nav, background, lockup. The Portal | Executive switch from Plan 00
  lands here.

### Task 5: Pages (frontend-engineer + backend-engineer, Jan 21 – Feb 8; timeline 3.4)

| Days | Page |
| --- | --- |
| Jan 21–22 | **Overview:** title band, greeting card with the signature queue, KPI cards, TRACK lens row (clickable cards), project cards with 5 module links |
| Jan 25–27 | **Reporting & Analytics:** period toggle; charts per the reference; numbers from the `exe` views |
| Jan 28 – Feb 1 | **Performance Management** and the individual scorecard page |
| Feb 2–3 | **Policies & Sign-offs** and the sign-off detail |
| Feb 4–5 | Repository and Wiki **only if** decision 25 is in scope; otherwise Plan 14 runs here |
| Feb 8 | Links from Executive records to the Portal view (BR-EXE-001) |

- [ ] Commit per page: `feat(exe-client): <page>`.

### Task 6: Test and fix (qa-engineer, Feb 9–11; timeline 3.5)

- [ ] Check every figure against direct SQL on the views and their source tables, with a
  documented query per KPI.
- [ ] Walk through at 1280, 900 and 380 px, in light and dark; fix what's found.

### Task 7: Allowance (Feb 12–15; timeline 3.6)

- [ ] This window holds the overflow from Plan 12 (reminders), from Plan 14 if displaced, and
  any defects left. Hand-off: GO/NO-GO for internal review.
