# CoreTrack Plan 01b: Home prototype parity (tiles, My records, layout) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. Close each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Goal:** Bring the Portal Home built in Plan 01 in line with the stakeholder prototype screenshot, and record Ralph's answers to open questions (j) and (k).

**Architecture:** Summary tiles become a fixed catalog of four keyed tiles. "Awaiting your signature" is computed by `HomeService`; the other three are filled by module-registered `IHomeTileSource` classes (Plans 05, 06, 07), found by DI exactly like the existing sources, and show "—" until registered. Tiles and Recent activity are computed only for callers who are not agent-only. Module rows link to new per-module "My records" pages (`/<module>/my-records`), which the module plans build. The client restyles Home to the screenshot.

**Tech Stack:** .NET 9 clean architecture (Application / Web.Server, xUnit), React 19 + TypeScript strict, shadcn/Radix + Tailwind v4, TanStack Query, `@tabler/icons-react`.

**Spec:** `docs/superpowers/specs/2026-11-20-coretrack/prototype-home.png` (prototype Home screenshot, supplied by Ralph 2026-11-24) + Ralph's answers below + design `docs/superpowers/specs/2026-11-20-coretrack-build-design.md` §3. Builds on Plan 01 (`docs/superpowers/plans/2026-11-20-ct-01-dashboard.md`, merged at fb8329c).

**Ralph's answers (2026-11-24, binding):**
- (j) Tiles = the screenshot's four: **Awaiting your signature** (5, "Across 4 modules"), **Open PIPs** (2, "1 waiting on employee signature"), **Violations, 30 days** (2, "HCV · Support" = business units), **Policy acknowledgement** (85%, "105 of 124 signatures" — "adjust this card accordingly; it is a prototype").
- Open PIPs = PIPs the caller can see that are not Completed; the sub-line counts those still waiting on the employee's signature.
- Tiles are for **Team Lead and above**; agents see no tiles.
- (k) Option 3: **separate "My records" pages** per module, URL `/<module base>/my-records`; Trainee Attendance keeps `/trainee-attendance/my-evrs`. "Let's do this for now."

**Rulings during execution (2026-11-24, controller; the task text below is left as written):**
- BR-ACC-009's scope clause excludes the Awaiting tile, which follows BR-ACC-007 (the caller's own records, not scope-filtered).
- The My Records menu row is granted to all 8 access types, HR included (BR-ACC-002; HR-only edge: open question (d)).
- Recent activity names the actor when someone other than the subject acted: `ActorName` on the row and DTO, "{actor} {action} {module} #{id} for {subject}" (open question (n)).

## Global Constraints

- Design §3 holds verbatim (no try/catch in controllers; services return `ApiResponse`; no EF Core in Application; no direct clock — `IDateTimeProvider`; permission strings identical server/client; every record service goes through `IRecordScope`; rule IDs cited at enforcement points and in test names; client TypeScript strict, no `enum`, pages ≤ 100 lines, logic in pure `.ts`; `dotnet build CAS.CoreTrack.Web.sln` 0 warnings; `dotnet test`, `npm run build`, `npm run lint` clean; layouts at 1280 / 900 / 380 px light and dark; stakeholder text never mentions AI).
- Branch `ct/01b-home-parity`. Stage only the listed paths; never `git add -A`, never `git stash`. Ralph's uncommitted files (`references/database/**`, client `src/shared/hooks/use-mobile.ts`) are never touched or staged. **This plan writes no SQL** (`App_Menus_And_Grants.sql` has Ralph's uncommitted edit; each module plan adds its own My records menu row).
- Endpoint and permission unchanged: `GET /api/dashboard/home`, `global.view`.
- Tile keys (exact): `awaiting`, `open-pips`, `violations-30-days`, `policy-acknowledgement`. Labels (exact): `Awaiting your signature`, `Open PIPs`, `Violations, 30 days`, `Policy acknowledgement`. Units: `count`, `count`, `count`, `percent`.
- My records routes (exact): scorecard `/scorecards/my-records`, performance-evaluation `/performance-evaluations/my-records`, coaching `/coaching/my-records`, pip `/pips/my-records`, ovr `/violation-reports/my-records`, evr `/trainee-attendance/my-evrs`, policy `/policies/my-records`.
- Row titles (exact, provisional — only "Scorecard Records" is visible in the screenshot): `Scorecard Records`, `Performance Evaluation Records`, `Coaching Records`, `PIP Records`, `Violation Records`, `Attendance EVR Records`, `Policy Documents`.
- Copy (exact): Modules card title `Modules`, subtitle `Your records in each module. Counts are documents waiting for your signature.`; row sentence `You have {n} document awaiting your signature.` / `You have {n} documents awaiting your signature.` (n ≥ 1), `Nothing awaiting your signature.` (0), `Not available yet.` (null); greeting sub-line `You have {n} documents waiting for your signature.` with the count bold (`1 document`; 0 → `You have no documents waiting for your signature.`; every module null → `Documents waiting for your signature will show here.`).

## Review Focus

1. An agent-only caller (real agent or Admin "Preview as Agent") must get no tile figures and no Recent activity from the server — not merely hidden in the client (team-level counts are not theirs to see).
2. A tile whose source is not registered shows "—", never 0 or 0%.
3. A Manila-time `At` in the past must read "10 min ago"-style relative time on a viewer whose browser clock is in any timezone; a future or unparseable value must not render "in -3 min" or "NaN".
4. A row whose My records page is not in the caller's menus stays unlinked (Plan 01 A4) — now against the `/my-records` routes.
5. At 380 px the four tiles and the two-column Modules / Recent area must not overflow horizontally.

---

### Task 1: Rules (business-analyst)

**Files:**
- Modify: `docs/BUSINESS-RULES.md`, `docs/GLOSSARY.md`, `docs/modules/dashboard.md` (purpose / rules / roles sections only)

- [ ] **Step 1:** In `docs/BUSINESS-RULES.md`: register **BR-ACC-009** — "Home summary tiles are shown only to callers holding Team Lead or a higher access type (and HR); agent-only callers get none. Every tile figure counts only records in the caller's record scope (ADR 0006); a tile whose module is not built shows '—'." Status/columns as BR-ACC-007/008; source "Ralph, 2026-11-24; prototype Home screenshot". Mark open questions (j) and (k) **Decided 2026-11-24** with the answers above (tile list and definitions; option 3 and the route pattern). Add open question (l): "HR-only callers see the tiles (controller ruling, as HR is an all-records view-only role) — confirm." Add open question (m): "Policy acknowledgement tile definition (provisional): signatures given ÷ signatures required over active policies that require acknowledgement and the employees in the caller's scope; Plan 06 confirms who must acknowledge."
- [ ] **Step 2:** `docs/GLOSSARY.md`: add "My records page" (a module page listing only records about the signed-in employee, `/<module>/my-records`) and "Summary tile"; update "Portal Home" for tiles/My records.
- [ ] **Step 3:** `docs/modules/dashboard.md`: update purpose/rules/roles and acceptance criteria for BR-ACC-009 and the four tiles (Given/When/Then: agent gets no tiles; TL sees team-scoped figures; unbuilt tile shows "—").
- [ ] **Step 4:** Commit `docs: home tiles and my records decisions`.

### Task 2: Server (backend-engineer)

**Files:**
- Modify: `src/CAS.CoreTrack.Application/Features/Dashboard/DashboardModules.cs`, `HomeDtos.cs`, `HomeService.cs`, `DashboardSourceRegistration.cs`
- Create: `src/CAS.CoreTrack.Application/Features/Dashboard/DashboardTiles.cs`, `IHomeTileSource.cs`
- Test: `tests/CAS.CoreTrack.Application.Tests/Dashboard/HomeServiceTests.cs`, `DashboardSourceKeyTests.cs`

**Interfaces:**
- Produces (exact):
  - `DashboardModule(string Key, string Title, string RecordsTitle, string Route)`; catalog Routes and RecordsTitles per Global Constraints.
  - `DashboardTileKeys` constants (`Awaiting`, `OpenPips`, `Violations30Days`, `PolicyAcknowledgement`) with the exact key strings; `DashboardTile(string Key, string Label, string Unit)`; `DashboardTileCatalog.All` in screenshot order.
  - `public interface IHomeTileSource { string TileKey { get; } Task<HomeTileValue> GetAsync(CancellationToken ct = default); }` and `public sealed record HomeTileValue(int Value, string? Hint);` — XML docs state the contract: figures MUST come from queries passed through `IRecordScope.ApplyAsync` (BR-ACC-009), available rows only (ADR 0002), dates via `IDateTimeProvider`; `percent` tiles return 0–100.
  - DTO changes: `HomeTileDto { string Key; string Label; int? Value; string Unit; string? Hint }`; `HomeModuleDto` gains `string RecordsTitle`.
  - `AddDashboardSources` also registers `IHomeTileSource` implementations; `HomeService` fails fast on a duplicate or uncatalogued tile key, as for modules.

- [ ] **Step 1: Write failing tests** in `HomeServiceTests.cs`:
  - `BR_ACC_009_agent_only_caller_gets_no_tiles_and_no_recent` — caller codes `["AGENT"]`, one fake tile source and one fake recent source registered → `Tiles` empty, `Recent` empty, and neither source was called (count calls on the fakes); `Modules` still has 7 rows.
  - `BR_ACC_009_team_lead_gets_four_tiles_in_catalog_order` — codes `["TEAM_LEAD"]`, fake `open-pips` source returning `(2, "1 waiting on employee signature")` → keys `[awaiting, open-pips, violations-30-days, policy-acknowledgement]`; open-pips Value 2, Hint as given, Unit `count`; violations and policy Value null, Hint null; policy Unit `percent`.
  - `awaiting_tile_hint_counts_modules_with_items` — two fake awaiting sources (3 and 2) → awaiting tile Value 5, Hint `Across 2 modules`; one source with 1 → `Across 1 module`; all sources 0 → Value 0, Hint null; no awaiting source → Value null, Hint null.
  - `module_rows_link_to_my_records_pages` — Routes and RecordsTitles equal the Global Constraints lists, in order.
  - In `DashboardSourceKeyTests.cs`: extend the key check to `IHomeTileSource.TileKey` (unique, in `DashboardTileCatalog`), with the same self-check style.
- [ ] **Step 2:** Run `dotnet test --filter "FullyQualifiedName~Dashboard"` — expected: the new tests FAIL (compile errors first; show one real assertion failure).
- [ ] **Step 3:** Implement. Agent-only = every effective code (`ICurrentUser.GetAccessTypeCodesAsync`) is `AGENT` (use the `AccessTypeCodes` constant); cite `// BR-ACC-009` at that branch. Tile sources run sequentially (shared DbContext). Remove the old `ModulesWaitingTile` / `RecentTile` constants.
- [ ] **Step 4:** Run `dotnet build CAS.CoreTrack.Web.sln` (0 warnings) and full `dotnet test` — all pass.
- [ ] **Step 5:** Commit `feat(dashboard): keyed home tiles and my records routes`.

### Task 3: Client (frontend-engineer)

**Files:**
- Modify: `src/cas.coretrack.web.client/src/features/dashboard/{types.ts,lib/homeView.ts,pages/HomePage.tsx,components/ModuleRows.tsx,components/RecentActivity.tsx}`, `src/cas.coretrack.web.client/src/shared/coretrack/components/SummaryTiles.tsx` (additive `tone` prop), `src/cas.coretrack.web.client/src/mocks/fixtures.ts`
- Create: `src/cas.coretrack.web.client/src/features/dashboard/components/{HomeHero.tsx,HomeTiles.tsx}`, `src/cas.coretrack.web.client/src/features/dashboard/lib/relativeTime.ts`

**Interfaces:**
- Consumes: Task 2's DTO (camelCase): `HomeTileDto { key; label; value: number | null; unit: "count" | "percent"; hint: string | null }`, `HomeModuleDto.recordsTitle`.
- Produces: pure functions `tileTone(tile: HomeTileDto): "default" | "warning" | "success" | "danger"`, `tileValueLabel(tile): string`, `rowSentence(count: number | null): string`, `awaitingHeadline(total, modules): { lead: string; bold: string | null; tail: string }` (or equivalent shape that lets the count render bold), `activitySentence(item: RecentActivityDto): string`, `relativeTime(at: string, now: Date): string`.

- [ ] **Step 1: Pure logic** (`homeView.ts`, `relativeTime.ts`), values exact:
  - `tileValueLabel`: null → `—`; percent → `85%`; count → `2`.
  - `tileTone` (provisional, Ralph may restyle): `open-pips` with value > 0 → `warning`; `policy-acknowledgement` ≥ 80 → `success`, 50–79 → `warning`, < 50 → `danger`; null value or any other tile → `default`.
  - `rowSentence` and the greeting copy exactly as in Global Constraints.
  - `activitySentence`: `${subjectName} ${action.toLowerCase()} ${moduleTitle} #${recordId}` → `Carlo Mendoza acknowledged Coaching #39`.
  - `relativeTime(at, now)`: `at` without an offset is Manila (+08:00) wall-clock; < 1 min → `just now`; < 60 min → `{n} min ago`; < 24 h → `{n} hr ago`; < 7 days → `{n} days ago` (`1 day ago`); otherwise `formatDateTime(at)` from `shared/coretrack/lib/recordView.ts`; a future `at` → `just now`; unparseable → the raw string.
- [ ] **Step 2: Components**, matching `prototype-home.png`:
  - `HomeHero`: light red-tinted card; optional mascot image on the left rendered only if `src/features/dashboard/assets/home-mascot.png` is imported by a later change (leave a typed `mascotSrc?: string` prop, unused today — Ralph supplies the artwork); `Hi, {firstName}! 👋` heading (template heading style), sub-line with the bold count.
  - `HomeTiles`: four tiles via `SummaryTiles` — uppercase tracked label, value, hint underneath, icon top-right: awaiting `IconSignature`, open-pips `IconChartArrowsVertical` (or closest), violations `IconAlertOctagon`, policy `IconScale`; value colour from `tone` (add an additive `tone` prop to `SummaryTile`; keep `accent` working). Red stays ≤ ~10% of the page.
  - `ModuleRows`: card titled `Modules` with the subtitle; each row: red-tinted icon square (per-module tabler icon), `recordsTitle`, `rowSentence` (red when count ≥ 1, muted otherwise), chevron only when linked (keep Plan 01's `rowLink` menu gating).
  - `RecentActivity`: card titled `Recent activity`; row = small red-tinted icon, `activitySentence`, `relativeTime` on the right inside `<time dateTime={at} title={formatDateTime(at)}>`; empty state kept.
  - `HomePage` (≤ 100 lines): hero → AnnouncementSlot → tiles (not agent view) → `lg` two-column grid: Modules (3/5) | Recent activity (2/5); agent view: hero → AnnouncementSlot → Modules full width. Below `lg` everything stacks.
- [ ] **Step 3:** `mocks/fixtures.ts` `mockHome`: four tiles exactly like the screenshot (awaiting 5 "Across 4 modules"; open-pips 2 "1 waiting on employee signature"; violations-30-days 2 "HCV · Support"; policy-acknowledgement 85 "105 of 124 signatures", unit percent); modules with `recordsTitle` and the `/my-records` routes (scorecard 1, performance-evaluation 2, coaching 1, pip 1, others null); recent items with fixed Manila times (static data cannot be "10 min ago"; the client has no test runner, so `relativeTime` is checked by review and by a dev-console call with a fixed `now`); at least one action `acknowledged` on Coaching #39 for Carlo Mendoza.
- [ ] **Step 4:** `npm run build` and `npm run lint` — clean.
- [ ] **Step 5:** Commit `feat(dashboard): home matches the prototype`.

### Task 4: Module plans and module checklist (documentation-manager)

**Files:**
- Modify: `docs/ADDING-A-MODULE.md`, `docs/modules/dashboard.md` (technical sections), `docs/superpowers/plans/2026-11-20-ct-0{2,3,4,5,6,7}-*.md`

- [ ] **Step 1:** `ADDING-A-MODULE.md` Home section: add (a) the **My records page** — route `/<module base>/my-records` (constant in `routes.config.tsx`), lists only records about the signed-in employee (scope + `SubjectEmployeeId = me`), a `My Records` menu row in `App_Menus_And_Grants.sql` (fresh-build + align script, granted to every access type that can be a subject), the module's existing Home row already points there; (b) **tile sources** — `IHomeTileSource`, `DashboardTileKeys`, scope rule BR-ACC-009, tests `BR_ACC_009_…`.
- [ ] **Step 2:** Plans 02 (Scorecard), 03 (PEV), 04 (Coaching), 05 (PIP), 06 (Policies — Policy Documents only), 07 (OVR): add a checkbox for the My records page + menu row, in the plan's client and permission-seed tasks, pointing to ADDING-A-MODULE. Plan 05: add the `open-pips` tile source (definition per Ralph's answer). Plan 06: add the `policy-acknowledgement` tile source (definition = open question (m)). Plan 07: add the `violations-30-days` tile source — OVRs in scope dated within the last 30 days (Manila, `IDateTimeProvider`); hint = the business units of those OVRs, most frequent first, up to two, joined by ` · ` (e.g. `HCV · Support`); no hint when 0. Plan 09 unchanged (My EVRs exists).
- [ ] **Step 3:** `docs/modules/dashboard.md` technical sections: tile catalog, `IHomeTileSource`, agent-only suppression, My records routes; remove the superseded provisional tile/route text.
- [ ] **Step 4:** Commit `docs: my records pages and tile sources in the module plans`.

### Task 5: Verify and hand off

- [ ] Run `dotnet build CAS.CoreTrack.Web.sln`, `dotnet test`, `npm run build`, `npm run lint` — all clean.
- [ ] Browser walk-through with MSW mocks (`VITE_ENABLE_MOCKS=true`): Admin at 1280 light, 900 dark, 380 dark (no horizontal scroll); Agent preview (hero + announcements slot + modules only); HR preview. Compare against `prototype-home.png`.
- [ ] Whole-branch code-reviewer approval.
