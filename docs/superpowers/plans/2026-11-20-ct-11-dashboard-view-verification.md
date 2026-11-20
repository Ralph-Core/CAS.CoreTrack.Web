# CoreTrack Plan 11: Dashboard View verification

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Tue Jan 5 – Fri Jan 8, 2027 (timeline 2.6.1 and 2.6.2).
**Depends on:** Plans 00–10.
**Leads to:** the milestone "Dashboard View ready for internal review", Jan 12 (after Plan 12).

**Goal:** Prove, module by module, three things against the migrated data:

1. CoreTrack shows what the old portal shows.
2. Every rule in the register has a passing test.
3. Every role sees exactly what the matrix says.

Then do a full walkthrough on desktop, mobile and dark mode, and fix what's found.

## Global constraints

- Design §3. Branch `ct/11-verification`. Fixes go to the owning module's files, with
  `fix(<module>): ...` commits.
- This plan writes queries; it never changes shared data.

## Tasks

### Task 1: Migration status (database-engineer, Jan 5 morning)

- [ ] Get Ralph's confirmation of which migration scripts have run on the dev copy: 00–07,
  08 Policy, 09 File Manager and 10 EVR.
- [ ] Collect each script's report (old vs new counts, warnings, skipped rows) into
  `docs/generated/migration-report-2027-01-05.md`. It is generated from the script output,
  never edited by hand.

### Task 2: Data parity per module (qa-engineer + database-engineer, Jan 5–6)

For each module (Scorecard, PEV, Coaching, PIP, OVR, Policies, File Manager, SFR3, EVR):

- [ ] Run the count queries (old vs new) for headers, children and signatures.
- [ ] Spot-check 10 records end to end: the same values on the old portal screen and the
  CoreTrack screen, including the Summary Report numbers and SFR3 copies.
- [ ] Log each mismatch as a defect with a severity (🔴 data wrong, 🟠 missing, 🟡 cosmetic),
  routed to the owner.

### Task 3: Rule coverage (qa-engineer, Jan 6)

- [ ] For each `Confirmed` / `Proposed` rule in `docs/BUSINESS-RULES.md`, list its tests
  (`dotnet test --list-tests | Select-String BR_`).
- [ ] Report the coverage as: rules / with a test / without. Rules without a test go to the
  owner today.

### Task 4: Role matrix run (qa-engineer + security-auditor, Jan 7)

- [ ] Use test accounts for all 8 access types (Ralph sets up the grants on dev).
- [ ] For each record module, try view, create, edit, sign, delete and download on own, team,
  other-team, other-department and senior-staff records, and on a self-record.
- [ ] Expected results come from `business-rules-reference.md` §0. Out of scope must show the
  not-found page.
- [ ] Run a security-auditor pass over all controllers (`[HasPermission]` on every action;
  scope on every id route).

### Task 5: Walkthrough and fixes (all, Jan 7–8)

- [ ] Walk through every page at 1280, 900 and 380 px, in light and dark, against the
  prototype patterns.
- [ ] Fix all 🔴 and 🟠 defects. 🟡 defects go to the Plan 15 UAT backlog unless they take
  under 15 minutes.
- [ ] Hand-off: a GO/NO-GO for internal review on Jan 12, with open defects listed.
