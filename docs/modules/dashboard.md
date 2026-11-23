# Dashboard (Portal Home)

## Purpose

The landing page at `/`. It greets the signed-in employee ("Hi, {first name}!") with the count of
documents waiting for their signature, shows four summary tiles (Team Lead and above and HR,
BR-ACC-009, open question (l)), one row per module with its "awaiting your signature" count linking to that module's
"My records" page, a Recent activity list, and a slot for the Announcements carousel
(filled by the Announcements plan; empty until then). It owns no data: every number comes from the
modules.

## Carried over vs new

- Carried over: none verified yet. The old Ops Portal home was not read for this task, so no
  `file:line` is cited.
- New in CoreTrack: everything below (prototype v34, section 2 "Dashboard (Home)").

## Main entities

None. Home reads other modules' records through two contracts each module registers as it is built:

- `IAwaitingSignatureSource`: the module's count for BR-ACC-007.
- `IRecentActivitySource`: the module's recent rows for BR-ACC-008, scoped through `IRecordScope`.

A module whose source is not registered yet shows "—" in its row (not 0) and the row has no link.

## Business rules

- BR-ACC-007: awaiting-signature count = records about the caller, Pending, no Employee signature; not scope-filtered (BR-ACC-002); a login with no employee id gets 0.
- BR-ACC-008: Recent activity is at most 8 items across modules, scoped per module before ordering and limiting (ADR 0006).
- BR-ACC-009: summary tiles are shown only to Team Lead and above (and HR); agent-only callers get none; every figure except "Awaiting your signature" (which follows BR-ACC-007) counts only in-scope records (ADR 0006); an unbuilt tile shows "—". See open questions (l) (HR) and (m) (Policy acknowledgement).
- Related: BR-ACC-002, BR-ACC-005, BR-SIG-001, BR-SIG-005.

Decided 2026-11-24 (Ralph; open questions (j) and (k) in `docs/BUSINESS-RULES.md`). The technical sections below that mention the earlier provisional tiles and links are superseded by Plan 01b, see the technical update.

- Tiles (keys `awaiting`, `open-pips`, `violations-30-days`, `policy-acknowledgement`):
  - Awaiting your signature: the caller's own records, Pending, unsigned (BR-ACC-007); hint "Across N modules".
  - Open PIPs: PIPs in the caller's scope not Completed; hint "{n} waiting on employee signature".
  - Violations, 30 days: OVRs in the caller's scope dated within the last 30 days; hint = business units, up to two, most frequent first, joined " · ".
  - Policy acknowledgement: provisional, open question (m); shows a percentage.
- Row links go to My records pages: Scorecard `/scorecards/my-records`, Performance Evaluation `/performance-evaluations/my-records`, Coaching `/coaching/my-records`, PIP `/pips/my-records`, Violation `/violation-reports/my-records`, Attendance EVR `/trainee-attendance/my-evrs`, Policy Documents `/policies/my-records`.
- The greeting's "documents waiting" (AwaitingTotal) is the sum over registered modules. Provisional, open question (i).
- Agent view: the caller's effective access types are only AGENT (real agents and an Admin "Preview as Agent", ADR 0007). It shows only the Announcements slot and the module rows: no tiles and no Recent activity.
- Open question (l): HR-only callers see the tiles (controller ruling).
- Route `/` is reachable by everyone (dead ends link home); the data needs `global.view`.

## Acceptance criteria

- BR-ACC-007: Given Ana has 2 Pending records about her with no Employee signature and 1 Completed, when she opens Home, then that module's row shows 2.
- BR-ACC-007: Given a Team Lead supervises an employee with 3 Pending records about that employee, when the Team Lead opens Home, then those 3 add nothing to the Team Lead's count.
- BR-ACC-007: Given a login with no HRIS employee id, when it opens Home, then every registered module shows 0 and AwaitingTotal is 0.
- Given Scorecard is registered and the other six modules are not, when Home loads, then the six show "—" with no link and AwaitingTotal equals Scorecard's count.
- BR-ACC-008: Given 12 in-scope recent items exist across modules, when Home loads, then exactly the 8 most recent are listed, newest first.
- BR-ACC-008: Given the 8 newest records overall include 3 outside the caller's scope, when Home loads, then those 3 are absent and the list is filled with the next 3 in-scope items.
- Given the caller holds only AGENT, when Home loads, then only the Announcements slot and module rows appear.
- BR-ACC-009: Given the caller holds only AGENT, when Home loads, then no tile figures are returned by the server.
- BR-ACC-009: Given a Team Lead whose scope holds 2 PIPs (1 Pending with no Employee signature, 1 Completed) and 3 more PIPs sit outside it, when Home loads, then Open PIPs shows 1 (the Completed one is excluded, the out-of-scope ones never counted) with hint "1 waiting on employee signature".
- BR-ACC-009: Given a Team Lead's scope holds OVRs dated 10, 20 and 40 days ago, when Home loads, then Violations, 30 days shows 2.
- BR-ACC-009: Given in-scope OVRs in the last 30 days are 3 for HCV, 2 for Support and 1 for Sales, when Home loads, then the hint reads "HCV · Support".
- BR-ACC-009: Given the PIP module is not built (no source registered), when a Team Lead opens Home, then the Open PIPs tile shows "—", not 0.
- BR-ACC-007: Given the caller has records awaiting their signature in 4 modules, when Home loads, then the Awaiting your signature tile hint reads "Across 4 modules".
- Given a row's My records route is not among the caller's menu paths, when Home loads, then the row shows its count without a link.

## Roles and permissions

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Every access type | `global.view` | Reads Home data (granted in `App_Menus_And_Grants.sql`) |
| TL, STL, DL, OM, BPM, Admin, and HR (open question (l)) | `global.view` | Also see the four summary tiles and Recent activity (BR-ACC-009) |
| Agent-only (real agent or Admin "Preview as Agent") | `global.view` | No tiles and no Recent activity; the server withholds them, not just the client |

## Endpoints

| Method | Route | Permission | Purpose |
|--------|-------|------------|---------|
| GET | `/api/dashboard/home` | `global.view` | Greeting, awaiting counts, tiles, module rows, Recent activity |

## Dependencies on other modules

Scorecard, Performance Evaluation, Coaching, PIP, Violation, Attendance EVR and Policy Documents
each register their two sources when built (Plans 02 to 09). Announcements fills the carousel slot.
Record scope: ADR 0006.

## Known gotchas

- A module not built yet is "—", never 0; 0 would claim nothing is waiting.
- The awaiting count is about the caller only, so it can differ from what a supervisor sees in the module's list.
- The client refetches Home every time the page mounts (`refetchOnMount: "always"`), so a count is
  fresh after signing in a module and coming back. A module's sign mutation may also invalidate
  `dashboardQueries.keys.all` so an already-mounted Home updates.
- A row links only when its module is built and its route is one of the caller's menu paths (from
  the menu tree the sidebar already loads); otherwise the count is shown without a link. HR's menus,
  for example, grant only `/performance-evaluations`.
- While no module is built (every row "—"), the greeting says no count, not "Nothing is waiting".
