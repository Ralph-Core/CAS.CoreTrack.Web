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
- [ ] Get the sign-off document signed by the stakeholders.
