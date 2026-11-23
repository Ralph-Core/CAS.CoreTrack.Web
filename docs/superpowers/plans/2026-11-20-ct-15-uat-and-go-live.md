# CoreTrack Plan 15: UAT and go-live readiness

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Tue Feb 16 – Mon Mar 8, 2027 (timeline Phase 4). **Depends on:** Plans 00–14.
**Milestone:** UAT signed off, ready for go-live, Mar 8.

**Goal:** OPS and Admin users test both views in two rounds. Issues are fixed, and the system
is signed off with a written go-live checklist and rollback plan.

## Global constraints

- Design §3.
- UAT material is stakeholder-facing: plain language, no rule IDs, no AI mention.
- Agents never run scripts against the UAT or production databases; Ralph does.

## Tasks

### Task 1: UAT plan and scripts (qa-engineer + documentation-manager, Feb 16; timeline 4.1.1)

- [ ] Write per-role UAT scripts (Admin, OM, BPM, HR, Department Lead, STL, TL, Agent),
  module by module, in plain language. Each step has an expected result.
- [ ] Write a defect log template (ID, page, steps, expected, actual, severity, owner, status)
  and the round summary format.
- [ ] Prepare user-guide drafts per module for the testers (`[Screenshot: …]` placeholders).

### Task 2: UAT environment (release-manager, Feb 17; timeline 4.1.2)

- [ ] Run the pre-release checklist in `.claude/agents/release-manager.md` for the UAT
  environment:
  - `database_connections` row;
  - `Cors:AllowedOrigins`;
  - email settings pointed at a safe sink or the real HR mailbox, as Ralph decides;
  - the Serilog path.
- [ ] Script run order: schemas → align → migrations 00–01 → menus/grants (`App_Menus_And_Grants.sql`, which must run AFTER `01_App_Migration.sql`) → migrations 02–10 → executive views.
  Ralph runs them, with backups first.
- [ ] If UAT uses its own database, bring it to the same shape as the dev server first: the
  **Database parity** list in Task 6 applies to it too.
- [ ] Create a test account for each access type.

### Task 3: Round 1 (Feb 18–24; timeline 4.2)

- [ ] Give a short walkthrough for testers. Run the daily defect triage (🔴/🟠 the same day).

### Task 4: Fix round 1 (Feb 25 – Mar 1; timeline 4.3)

- [ ] Every fix goes through the normal lane: owner → code-reviewer → qa-engineer
  re-test → a gotcha in the module doc.

### Task 5: Round 2 (Mar 2–4; timeline 4.4)

- [ ] Testers retest the fixes and run a final check. Run a security-auditor pre-release pass.

### Task 6: Sign-off (Mar 5–8; timeline 4.5)

- [ ] Final fixes; a GO/NO-GO from qa-engineer (no open 🔴/🟠).
- [ ] Release notes and the first Change Log entry (documentation-manager).
- [ ] The go-live checklist and rollback plan (release-manager): previous build kept, DB backup,
  cutover order for the old portal.
- [ ] **Database parity: production `[cas.coretrack]` on 172.16.254.3 matches the dev server.**
  The code maps what is deployed on dev (`references/database/Current/`, ADR 0008), so every
  change applied to dev must also be applied to production before the build goes live. Ralph runs
  each script, with a backup first. Changes applied to dev as of 2026-11-24:
  - [ ] `Manual/sfr3_align_2_IsCurrent.sql`: `IsCurrent` on `sfr3.PerformanceMetrics` and
    `sfr3.ScorecardAggregates`; the old `UQ_…` constraints replaced by filtered `UX_…_Current_…`
    indexes. Required before migration `04_SFR3_Migration.sql`, which keeps every old upload.
  - [ ] Views: all seven in `app` (`CombinedUserInformationView`, `TraineeEmployeeView`,
    `ShiftAttendanceLogsView`, `StaffingLogsView`, `OperationEmployeeView`, `DepartmentsView`,
    `DepartmentTeamsView`), built from `Current/app_views.sql`. If the views already exist there:
    - move `OperationEmployeeView` from `dbo` to `app`;
    - run `Manual/app_views_align_1_TraineeEmployeeView.sql`, so `TraineeEmployeeView` LEFT JOINs
      Departments (otherwise employees with no department cannot sign in properly or write).
  - [ ] `Manual/app_align_2_EmployeeSystemName.sql`: one active roster row per SFR3 system name.
    Its step 1 lists duplicates; fix them in Team Roster and run it again until the index exists.
  - [ ] Migration `00_Migration_Setup.sql`: on production the old `[cas.ops_portal]` is on the same
    server, so `@Source = N'[cas.ops_portal].[dbo]'` (no linked server).
  - [ ] Use the revised migration scripts (2026-11-24): they stamp Manila time, never `GETDATE()`
    (the servers run at UTC-8, ADR 0009), and do not carry `permission_denial_logs` over.
  - [ ] Server prerequisites: SQL Server 2017 or later (`AT TIME ZONE`, `STRING_AGG`), database
    compatibility level 130 or higher (EF Core 9's `OPENJSON`), and `[cas.super_application]`,
    `[core.hris]` and `[system_hris]` on the same instance (the `app` views read them by name).
  - [ ] Check the result: script production's tables and views the same way `Current/` was scripted
    from dev, and compare (same table, column, type, nullability, default and constraint names;
    same view names and schemas). Any difference is fixed before go-live, not after.
  - [ ] Every align script applied to dev after 2026-11-24 is added to this list when it runs.
- [ ] Get the sign-off document signed by the stakeholders.
