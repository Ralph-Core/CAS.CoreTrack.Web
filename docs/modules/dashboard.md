# Dashboard (Portal Home)

## Purpose

The landing page at `/`. It greets the signed-in employee ("Hi, {first name}!") with the count of
documents waiting for their signature, shows summary tiles, one row per module with its
"awaiting your signature" count, a Recent activity list, and a slot for the Announcements carousel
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
- Related: BR-ACC-002, BR-ACC-005, BR-SIG-001, BR-SIG-005.

Controller decisions (provisional ones await Ralph; see open questions (i), (j), (k) in `docs/BUSINESS-RULES.md`):

- The greeting's "documents waiting" (AwaitingTotal) is the sum over registered modules. Provisional.
- Summary tiles: "Awaiting your signature", "Modules with items waiting", "Recent updates"; "—" when no module is registered. Provisional, the prototype gives no list.
- Row links (provisional): Scorecard `/scorecards`, Performance Evaluation `/performance-evaluations`, Coaching `/coaching`, PIP `/pips`, Violation `/violation-reports`, Attendance EVR `/trainee-attendance/my-evrs`, Policy Documents `/policies`.
- Agent view: the caller's effective access types are only AGENT (real agents and an Admin "Preview as Agent", ADR 0007). It shows only the Announcements slot and the module rows.
- Route `/` is reachable by everyone (dead ends link home); the data needs `global.view`.

## Acceptance criteria

- BR-ACC-007: Given Ana has 2 Pending records about her with no Employee signature and 1 Completed, when she opens Home, then that module's row shows 2.
- BR-ACC-007: Given a Team Lead supervises an employee with 3 Pending records about that employee, when the Team Lead opens Home, then those 3 add nothing to the Team Lead's count.
- BR-ACC-007: Given a login with no HRIS employee id, when it opens Home, then every registered module shows 0 and AwaitingTotal is 0.
- Given Scorecard is registered and the other six modules are not, when Home loads, then the six show "—" with no link and AwaitingTotal equals Scorecard's count.
- BR-ACC-008: Given 12 in-scope recent items exist across modules, when Home loads, then exactly the 8 most recent are listed, newest first.
- BR-ACC-008: Given the 8 newest records overall include 3 outside the caller's scope, when Home loads, then those 3 are absent and the list is filled with the next 3 in-scope items.
- Given the caller holds only AGENT, when Home loads, then only the Announcements slot and module rows appear.

## Roles and permissions

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Every access type | `global.view` | Reads Home data (granted in `App_Menus_And_Grants.sql`) |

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
