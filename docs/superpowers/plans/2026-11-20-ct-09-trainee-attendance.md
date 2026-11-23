# CoreTrack Plan 09: Trainee Attendance (EVR)

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Wed Dec 23, Mon Dec 28, Tue Dec 29, 2026 (timeline 2.5.9; Dec 24–25 are
holidays). This is the largest module: 7 pages, so the tasks are cut to ship pages in order.
**Depends on:** Plan 00 (rosters in `app`).

**Goal:**

- **Tracking:** enrolment; detection runs against rule sets (global, or per campaign via
  `evr.DepartmentRuleSetMap`); the Attendance Tracker; trainee detail.
- **EVR lifecycle:** Draft → Ready → Approved → Issued → Signed; cancel at any step; Approved or
  Issued back to Draft; approval with a signature assigns the EVR number.
- **People:** Level 4 HR alert; Roster and Team Roster on `app.*`; Team Violation Reports;
  My EVRs; the EVR sign page; Certification Summary; Rule Settings.

**Architecture:**

- Map the 15 `evr` tables (`RuleSets`, `RuleLevels`, `DepartmentRuleSetMap`, `DetectionRuns`,
  `Enrolments`, `TraineeStatuses`, `TraineeRemarks`, `Occurrences`, `LevelEvents`, `Reports`,
  `SigningRequests`, `ReportSignatures`, `ReportNotes`, `CertificationSummaries`, `Histories`).
- `EvrStateMachine` is pure: allowed transitions per state, using the CHECK constants.
- `EvrDetection`:
  - reads `app.ShiftAttendanceLogsView` and `app.TraineeEmployeeView` (entities
    `VwEvrShiftAttendanceLog`, `VwEvrTraineeEmployee`; Plan 00 Task 3, renamed per ADR 0008).
    Discuss the `TraineeEmployeeView` LEFT JOIN with Ralph here if
    `Manual/app_views_align_1_TraineeEmployeeView.sql` has not been applied yet;
  - drafts a new EVR only when the level rises (BR-EVR-003);
  - logs same-level occurrences.
- `ScopePolicies.Evr` follows the module's own table (BR-EVR-001).
- The Level 4 alert uses `IEmailSender` (Plan 02).

**Spec:**
- `business-rules-reference.md` §8;
- `prototype-reference.md` §2 Trainee Attendance;
- `EVR_Attendance_Schema.sql` (the CHECK constants come from EvrConstants and related
  classes);
- old portal `src/features/evr_attendance` and `database/evr_attendance/001-016`.

## Global constraints

Design §3. Branch `ct/09-trainee-attendance`. Permissions:
`evr.view/enrol/detect/approve/edit/note/roster/team/settings/acknowledge`.

## Review focus

1. Every transition outside the state machine gets 409. Cancel works from any state. Approved
   and Issued can revert to Draft; nothing else can (BR-EVR-002).
2. A second occurrence at the same level creates no new EVR (BR-EVR-003).
3. The EVR number is assigned once, at approval, and never reused (BR-EVR-004).
4. A campaign with a mapped rule set uses it; others use the global set (BR-EVR-006).
5. Nothing deletes an EVR (BR-EVR-008).

## Tasks

### Task 1: Rules and migration (business-analyst, database-engineer — Dec 23)

- [ ] Register BR-EVR-001…008. Create `docs/modules/trainee-attendance.md`.
- [ ] Map the 15 tables.
- [ ] Write `references/database/Migration/10_EVR_Migration.sql` (pattern as before; the EVR
  DDL history 001–016 is folded in). Ralph runs it.
- [ ] Commit `feat(evr): rules, mapping and migration script`.

### Task 2: State machine, detection and services (backend-engineer — Dec 23)

- [ ] `EvrStateMachine`, `EvrDetection` and the services, for:
  - enrol / remove / extend training;
  - run detection;
  - raise an EVR;
  - approve (with signature) and issue;
  - send / resend / void a signing request;
  - mark reviewed;
  - revert;
  - cancel (with reason);
  - notes;
  - certification summary (recompute);
  - rule sets (a new version per change).
- [ ] Rosters live on `app.RosterTeams` / `app.EmployeeRosters`: assign, edit, remove, team
  CRUD (BR-EVR-007).
- [ ] Add the Home awaiting-signature and recent-activity sources (EVR; key `evr`). See `docs/ADDING-A-MODULE.md`, "Home (Portal dashboard) sources".
- [ ] Tests:
  - `BR_EVR_002_transitions` (a theory over every state × action);
  - `BR_EVR_003_same_level_no_new_evr`;
  - `BR_EVR_004_number_assigned_once`;
  - `BR_EVR_005_level4_alert_sent`;
  - `BR_EVR_006_campaign_rule_set`;
  - `BR_EVR_008_no_delete`.
- [ ] Commit `feat(evr): lifecycle, detection and rosters`.

### Task 3: Client, part 1 (frontend-engineer — Dec 28)

- [ ] **Attendance Tracker:** filters, level tiles, columns; row menu View Trainee Detail |
  Remove from Tracker.
- [ ] **Trainee detail:** progress and counters; tabs Day by day, Level events, Violation
  reports, Remarks, Certification.
- [ ] **Violation Reports:**
  - the "Select" pill toggle becomes "× Done";
  - a floating bulk bar with Approve & issue (n), Send for signing (n), Clear and ×;
  - row menu: View EVR Detail, Approve & Issue, Open / Regenerate Memo, Issue EVR, Revert to
    Draft, Send / Resend / Void Signing Request, Mark Reviewed | Cancel EVR, status-aware.
- [ ] **Dialogs:** Add trainee, Remove, Extend training, Raise EVR, Run detection, approve with
  signature, reason dialogs, Send for signing.
- [ ] Commit `feat(evr-client): tracker, trainee detail, violation reports`.

### Task 4: Client, part 2 (frontend-engineer — Dec 29)

- [ ] **Certification Summary:** View Trainee Detail, Recompute Summary.
- [ ] **Roster.**
- [ ] **Team Roster:** Employees — Edit Assignment | Remove from Team, or Assign to Team;
  Teams — Edit Team | Delete Team.
- [ ] **Team Violation Reports:** View EVR Detail, Sign as Immediate Head, Open Memo | Cancel
  EVR.
- [ ] **My EVRs** and the EVR sign page.
- [ ] **Rule Settings** (Admin): the New rule set version dialog.
- [ ] Commit `feat(evr-client): certification, rosters, team views, my EVRs, rule settings`.

### Task 5: Verify and hand off (Dec 29, end of day)

- [ ] Run build, test and lint. Walk through a trainee from enrolment to a signed EVR, plus a
  cancel and a revert.
- [ ] Add gotchas to `docs/modules/trainee-attendance.md`. Any page that isn't finished goes on
  Plan 11's fix list, named exactly.
