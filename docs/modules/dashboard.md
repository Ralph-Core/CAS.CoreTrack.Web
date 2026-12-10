# Dashboard (Portal Home)

## Purpose

The landing page at `/`. It greets the signed-in employee ("Hi, {first name}!") with the count of
documents waiting for their signature, shows four summary tiles (Team Lead and above and HR,
BR-ACC-009, open question (l)), one row per module with its "awaiting your signature" count
linking to that module's "My records" page, a Recent activity list, and a slot for the
Announcements carousel (filled by the Announcements plan; empty until then). It owns no data:
every number comes from the modules.

## Carried over vs new

- Carried over: none verified yet. The old Ops Portal home was not read for this task, so no
  `file:line` is cited.
- New in CoreTrack: everything below (prototype v34, section 2 "Dashboard (Home)").

## Main entities

None. Home reads other modules' records through three contracts, all in
`Application/Features/Dashboard`, found by assembly scan (`DashboardSourceRegistration`, no DI edit):

- `IAwaitingSignatureSource`: the module's count for BR-ACC-007.
- `IRecentActivitySource`: the module's recent rows for BR-ACC-008, scoped through `IRecordScope`.
  Each `RecentActivityRow` carries `SubjectName`, `Action` (a past-tense verb the client
  lower-cases: "created", "signed", "acknowledged", "submitted") and `ActorName` (who performed
  the action, an HRIS employee name projected in SQL like `SubjectName`; null when the subject
  performed it or the actor is unknown). The client reads "{subject} {action} {module} #{id}"
  when `ActorName` is null or equals the subject, otherwise
  "{actor} {action} {module} #{id} for {subject}" (open question (n)).
- `IHomeTileSource` (`TileKey`, `GetAsync` returning `HomeTileValue(Value, Hint)`): a summary tile
  figure for BR-ACC-009, scoped through `IRecordScope`. Only three tiles have module sources.

A module whose awaiting source is not registered yet shows "—" in its row (not 0) and the row has no
link. A tile whose source is not registered is sent with a null value and shows "—", never 0 or 0%.

### Tile catalog

`DashboardTileCatalog.All` (`DashboardTiles.cs`), in screenshot order; keys are `DashboardTileKeys`.

| Key | Label | Unit | Filled by |
|-----|-------|------|-----------|
| `awaiting` | Awaiting your signature | `count` | `HomeService`, from the awaiting sources (BR-ACC-007); hint "Across N modules" (N = modules with a count above 0; no hint at 0) |
| `open-pips` | Open PIPs | `count` | an `IHomeTileSource` (Plan 05) |
| `violations-30-days` | Violations, 30 days | `count` | an `IHomeTileSource` (Plan 07) |
| `policy-acknowledgement` | Policy acknowledgement | `percent` (0 to 100) | an `IHomeTileSource` (Plan 06, provisional, open question (m)) |

`HomeService` fails fast (`InvalidOperationException`, on every load, agent callers included) on two
tile sources for one key, a key outside the catalog, and a source keyed `awaiting`.
`DashboardSourceKeyTests` checks the same in CI. A tile source must keep the contract in the
`IHomeTileSource` XML docs (scoped figures, available rows only, `IDateTimeProvider`); see
`docs/ADDING-A-MODULE.md`, "Tile sources".

### Module catalog and My records routes

`DashboardModuleCatalog.All` (`DashboardModules.cs`): `DashboardModule(Key, Title, RecordsTitle, Route)`.
`Title` is the short name used by Recent activity; `RecordsTitle` is the row heading.

| Key | Row title (`RecordsTitle`) | Route |
|-----|----------------------------|-------|
| scorecard | Scorecard Records | `/scorecards/my-records` |
| performance-evaluation | Performance Evaluation Records | `/performance-evaluations/my-records` |
| coaching | Coaching Records | `/coaching/my-records` |
| pip | PIP Records | `/pips/my-records` |
| ovr | Violation Records | `/violation-reports/my-records` |
| evr | Attendance EVR Records | `/trainee-attendance/my-evrs` |
| policy | Policy Documents | `/policies/my-records` |

The My records pages are built by the module plans (02 to 07; Trainee Attendance's page exists in
Plan 09), each with its own menu row (`docs/ADDING-A-MODULE.md`, "My records page").

## Business rules

- BR-ACC-007: awaiting-signature count = records about the caller, Pending, no Employee signature; not scope-filtered (BR-ACC-002); a login with no employee id gets 0.
- BR-ACC-008: Recent activity is at most 8 items across modules, scoped per module before ordering and limiting (ADR 0006).
- BR-ACC-009: summary tiles and Recent activity are shown only to Team Lead and above (and HR); agent-only callers get neither; every figure except "Awaiting your signature" (which follows BR-ACC-007) counts only in-scope records (ADR 0006); an unbuilt tile shows "—". See open questions (l) (HR) and (m) (Policy acknowledgement).
- Related: BR-ACC-002, BR-ACC-005, BR-SIG-001, BR-SIG-005.

Decided 2026-11-24 (Ralph; open questions (j) and (k) in `docs/BUSINESS-RULES.md`).

- Tiles (keys `awaiting`, `open-pips`, `violations-30-days`, `policy-acknowledgement`):
  - Awaiting your signature: the caller's own records, Pending, unsigned (BR-ACC-007); hint "Across N modules".
  - Open PIPs: PIPs in the caller's scope not Completed; hint "{n} waiting on employee signature".
  - Violations, 30 days: OVRs in the caller's scope created (`CreatedAt`) from Manila midnight 30 days ago; hint = the subjects' current roster team names (business units, BR-ACC-010), up to two, most frequent first, joined " · ".
  - Policy acknowledgement: provisional, open question (m); shows a percentage.
- Row links go to My records pages: Scorecard `/scorecards/my-records`, Performance Evaluation `/performance-evaluations/my-records`, Coaching `/coaching/my-records`, PIP `/pips/my-records`, Violation `/violation-reports/my-records`, Attendance EVR `/trainee-attendance/my-evrs`, Policy Documents `/policies/my-records`.
- The greeting's "documents waiting" (AwaitingTotal) is the sum over registered modules. Provisional, open question (i).
- Agent view: the caller's effective access types are only AGENT (real agents and an Admin "Preview as Agent", ADR 0007). It shows only the Announcements slot and the module rows: no tiles and no Recent activity.
- Open question (l): HR-only callers see the tiles (controller ruling).
- Open question (n): Recent activity names the actor when someone other than the subject acted,
  "Maria Santos created Performance Evaluation #21 for Dana Lim" (controller ruling 2026-11-24,
  wording to confirm).
- Route `/` is reachable by everyone (dead ends link home); the data needs `global.view`.

## Acceptance criteria

- BR-ACC-007: Given Ana has 2 Pending records about her with no Employee signature and 1 Completed, when she opens Home, then that module's row shows 2.
- BR-ACC-007: Given a Team Lead supervises an employee with 3 Pending records about that employee, when the Team Lead opens Home, then those 3 add nothing to the Team Lead's count.
- BR-ACC-007: Given a login with no HRIS employee id, when it opens Home, then every registered module shows 0 and AwaitingTotal is 0.
- Given Scorecard is registered and the other six modules are not, when Home loads, then the six show "—" with no link and AwaitingTotal equals Scorecard's count.
- BR-ACC-008: Given 12 in-scope recent items exist across modules, when Home loads, then exactly the 8 most recent are listed, newest first.
- BR-ACC-008: Given the 8 newest records overall include 3 outside the caller's scope, when Home loads, then those 3 are absent and the list is filled with the next 3 in-scope items.
- Given the caller holds only AGENT, when Home loads, then only the Announcements slot and module rows appear.
- BR-ACC-009: Given the caller holds only AGENT, when Home loads, then no tile figures and no Recent activity are returned by the server.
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
each register their awaiting and recent sources and build a My records page when built (Plans 02 to
09). PIP (Plan 05), Policies (Plan 06) and OVR (Plan 07) also register one tile source each.
Announcements fills the carousel slot.
Record scope: ADR 0006.

## Known gotchas

- A module not built yet is "—", never 0; 0 would claim nothing is waiting.
- The awaiting count is about the caller only, so it can differ from what a supervisor sees in the module's list.
- The client refetches Home every time the page mounts (`refetchOnMount: "always"`), so a count is
  fresh after signing in a module and coming back. A module's sign mutation may also invalidate
  `dashboardQueries.keys.all` so an already-mounted Home updates.
- A row links only when its module is built and its route is one of the caller's menu paths (from
  the menu tree the sidebar already loads); otherwise the count is shown without a link. Each
  module plan seeds its My records menu row for all 8 access types (HR included); until it does,
  the row shows its count without a link.
- While no module is built (every row "—"), the greeting says no count, not "Nothing is waiting".
- BR-ACC-009's audience is an allow-list (`HomeService.SeesTeamFiguresAsync`): a caller gets tiles
  and Recent activity only if an effective access-type code from
  `ICurrentUser.GetAccessTypeCodesAsync` is TEAM_LEAD, SENIOR_TEAM_LEAD, DEPARTMENT_LEAD,
  OPERATIONS_MANAGER, BUSINESS_PROCESS_MANAGER, ADMIN or HR_PERSONNEL. Everyone else (AGENT only,
  no code, unknown codes; an Admin "Preview as Agent", because the effective codes reflect the
  preview) gets `Tiles = []` and `Recent = []`, and the tile and recent sources are never called;
  module rows, counts and `AwaitingTotal` are still computed. A caller who holds AGENT plus an
  allowed code gets both. This changed Plan 01 behaviour: Recent activity used to be computed for
  every caller.
- A `percent` tile value outside 0 to 100 is clamped by `HomeService`, never thrown.
- Tile sources are called one at a time because they share the request's DbContext.
- `awaiting` is computed by `HomeService`; a tile source claiming that key fails fast rather than
  being silently ignored.
- The "Awaiting your signature" tile hint counts modules with at least one waiting document, not
  registered modules.
