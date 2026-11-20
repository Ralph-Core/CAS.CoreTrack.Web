# CoreTrack Plan 01: Dashboard (Home)

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Wed Dec 2, 2026 (timeline 2.5.1). **Depends on:** Plan 00.

**Goal:** Build the Portal Home from the prototype:

- the greeting and the count of documents waiting;
- summary tiles;
- the 7 module rows, each with an "awaiting your signature" count linking to that module's
  "my records" dashboard;
- Recent activity;
- a slot for the Announcements carousel, which Plan 14 fills.

The agent preview shows only the module rows and the announcement.

**Architecture:**

- One read endpoint, `GET /api/dashboard/home`. `HomeService` asks each module's
  `IAwaitingSignatureSource` for counts.
- Modules register their source as they are built. Before a module exists, its row shows "—".
- Recent activity reads the latest records the caller can see, through `IRecordScope.Apply`
  (8 most recent across modules), from each module's `IRecentActivitySource`.

**Spec:** `prototype-reference.md` §2 Dashboard; design §6.3, §6.9.

## Global constraints

Design §3. Branch `ct/01-dashboard`. Permission `global.view` (exists in the catalog).

## Review focus

1. The counts include only records about the caller that await the caller's signature
   (`SubjectEmployeeId = me AND Status = Pending AND no Employee signature`).
2. Recent activity never lists a record outside the caller's scope (`IRecordScope.Apply`).
3. A module whose source is not registered yet shows "—", not 0.

## Tasks

### Task 1: Rules and module doc (business-analyst)

- [ ] Register in `docs/BUSINESS-RULES.md`:
  - BR-ACC-007: the Home "awaiting your signature" count = records about me, Pending, without
    my Employee signature.
  - BR-ACC-008: Recent activity respects scope.
- [ ] Create `docs/modules/dashboard.md`. Commit `docs: dashboard rules`.

### Task 2: Server (backend-engineer)

**Files:**
- `Application/Features/Dashboard/{IAwaitingSignatureSource,IRecentActivitySource,HomeDtos,IHomeService,HomeService}.cs`
- `Web.Server/Controllers/DashboardController.cs`
- `tests/.../Dashboard/HomeServiceTests.cs`

- [ ] `HomeDto`:
  - `FirstName`, `AwaitingTotal`;
  - `Tiles[]` (label, value);
  - `Modules[]` (`Key`, `Title`, `AwaitingCount?`, `Route`) in prototype order: Scorecard,
    Performance Evaluation, Coaching, PIP, Violation, Attendance EVR, Policy Documents;
  - `Recent[]` (module, record id, subject name, action, at).
- [ ] Sources are discovered by DI, so each module plan adds one class and no edit here.
- [ ] Tests:
  - `BR_ACC_007_counts_only_my_pending_unsigned_records`;
  - `BR_ACC_008_recent_activity_is_scoped`;
  - `unregistered_module_reports_null_count`.
- [ ] Commit `feat(dashboard): home read model`.

### Task 3: Client (frontend-engineer)

**Files:** `src/features/dashboard/{api.ts,queries.ts,types.ts,pages/HomePage.tsx,components/{ModuleRows,RecentActivity,AnnouncementSlot}.tsx}`;
route `/` in `routes.config.tsx` and `router.tsx`.

- [ ] Build `HomePage`: "Hi, {firstName}! 👋", the waiting count, `SummaryTiles`,
  `ModuleRows` (each row links to the module's my-records route), `RecentActivity`, and an
  empty `AnnouncementSlot` (Plan 14).
- [ ] In Agent preview, show only `AnnouncementSlot` and `ModuleRows`.
- [ ] Commit `feat(dashboard): home page`.

### Task 4: Verify and hand off

- [ ] Run build, test and lint. Walk through as Admin, then in the Agent and HR previews, at
  1280 / 900 / 380 px in light and dark.
- [ ] Get code-reviewer approval.

## Produces

`IAwaitingSignatureSource` and `IRecentActivitySource`, which Plans 02–09 implement, and the
`AnnouncementSlot`, which Plan 14 fills.
