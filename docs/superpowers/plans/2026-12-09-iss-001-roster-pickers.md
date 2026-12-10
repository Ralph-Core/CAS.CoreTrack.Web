# ISS-001: Team and Employee Pickers from the Team Roster — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The Department, Business Unit and Employee Name pickers, the dashboard Business Unit filter and the "Business Unit" shown on records come from the Team Roster (`app.RosterTeams`, `app.EmployeeRosters`) in every record module, within the caller's existing RBAC reach.

**Architecture:** One shared Application service, `IRosterPickerService`, builds the three lists from roster rows joined to HRIS. It filters them through the existing `IRecordScope.ApplyAsync`, so a picker can never offer someone a create would refuse. The record-module controllers switch to it. A new `ScopePolicy.RequiresRosteredSubject` flag makes `RecordScope.EnsureCanCreateAboutAsync` refuse an unrostered subject. Reach itself does not change: Team Lead and Senior Team Lead reach was already the roster's (`EmployeeDirectory.LoadTeamAsync`).

**Tech Stack:** .NET 9, EF Core 9 (SQL Server; SQLite in tests), xUnit + NSubstitute; React 19 + TypeScript, react-hook-form + yup, TanStack Query.

**Spec:** `docs/adr/0011-team-and-employee-pickers-come-from-the-team-roster.md` (decisions by Ralph, 2026-12-09); issue `docs/ISSUES.md` ISS-001.

## Global Constraints

- Roster for everyone: Admin, OM, BPM, Department Lead, Senior Team Lead and Team Lead all pick teams from `app.RosterTeams` and employees from `app.EmployeeRosters`.
- "The teams a Team Lead handles" = teams with at least one active roster row whose effective lead (`EmployeeRosters.TeamLeadId ?? RosterTeams.DefaultTeamLeadId`) is the caller.
- Business Unit is required on data entry (Scorecard, Performance Evaluation, Coaching, PIP, OVR); dashboard filters stay optional.
- When a Department or Business Unit list holds exactly one option, the entry form selects it.
- Never offer the caller as a subject (BR-ACC-004). Never offer anyone outside the caller's reach (ADR 0006).
- Records keep storing the subject's HRIS department (BR-PEV-011). Department Lead reach stays HRIS-department based.
- Policies (`pol.DocumentPermissions.TeamId`) stays on HRIS teams until Phase 5.
- Application never references EF Core (`docs/CONVENTIONS.md`); queries go through `IUnitOfWork.Repository<T>().Query()` and `IQueryExecutor`.
- No `try`/`catch` in controllers; refusals are `ConflictException` (409) / `NotFoundException` (404).
- Tests use roster team ids that DIFFER from HRIS team ids (roster 500/600, HRIS 100/200), so a test cannot pass by reading the wrong source.
- Ralph runs every script on .4 and .3 himself (2026-12-09). Neither the controller nor any implementer runs SQL against a server; a "run" step means handing Ralph the script path and command, then waiting for his output.

## Review Focus

1. **A fixture where the roster team id equals the HRIS team id** hides a wrong source. Expected: every new test seeds roster teams 500/600 against HRIS teams 100/200. Pinned in Task 2.
2. **The caller's own roster row**, e.g. a Team Lead rostered on their Senior Team Lead's team. Expected: it adds neither their own team nor their department to their lists. Pinned in Task 3.
3. **Test fakes of `IEmployeeDirectory`** default `IsRosteredAsync` to `false`. Expected: harnesses answer `true` for every seeded person, so existing create tests keep passing, and one test proves the 409. Pinned in Task 4.
4. **An employee with two active roster rows** (Phase 0 count C5). Expected: they appear once per team in the pickers, and the displayed Business Unit is the most recently updated row. Pinned in Tasks 3 and 7.
5. **A Department Lead whose reached members sit on a roster team filed under another department** (count C4). Expected: departments are the roster teams' departments, so that department is offered. Pinned in Task 3, so the behaviour is deliberate.

---

## Phase 0 — Data readiness (gate; no code)

### Task 1: Roster coverage check script

**Files:**
- Create: `references/database/Manual/iss001_check_01_RosterCoverage.sql`

Read-only (`SELECT` only, no temp tables left behind), re-runnable, `USE [cas.coretrack]`, and one result set per count. Each set returns `Count` plus the rows (ids and names) behind it.

| # | Count | Definition |
|---|---|---|
| C1 | Unrostered operations employees | `app.OperationEmployeeView` `IsActive = 1` and (`CoreServiceId = 2` or `DepartmentId = 15`) with no active `EmployeeRosters` row on an active `RosterTeams` row |
| C2 | Rostered but inactive in HRIS | active roster row whose `EmployeeId` is not active in `app.TraineeEmployeeView` |
| C3 | Teams with no usable department | active `RosterTeams` with `DepartmentId` NULL or not in `app.DepartmentsView.id` |
| C4 | Team department ≠ member's HRIS department | active roster row where `RosterTeams.DepartmentId <> TraineeEmployeeView.department_id` |
| C5 | Employees on more than one active roster row | `GROUP BY EmployeeId HAVING COUNT(*) > 1` over active rows on active teams |
| C6 | Team Leads who lead nobody | active `TEAM_LEAD` or `SENIOR_TEAM_LEAD` grant holder (through `app.CombinedUserInformationView`, `user_type = 1`) who is the effective lead of no active roster row |
| C7 | Roster teams outside operations | active `RosterTeams` whose department has `CoreServiceId <> 2` and `id <> 15` |

- [x] **Step 1:** Write the script (41a3451, C7 fix 250e8c4).
- [x] **Step 2:** Run it on .4 (dev), where the current `cas.coretrack` lives: `sqlcmd -S 172.16.254.4 -d cas.coretrack -I -b -i references/database/Manual/iss001_check_01_RosterCoverage.sql -o <output>`. Expected: completes with no error. (Done 2026-12-09: C1 = 20, C2–C7 = 0.)
- [ ] **Step 3: Moved to go-live.** `cas.coretrack` on .3 is not in use yet (Ralph, 2026-12-09), so a .3 run now measures nothing. At go-live, after the production migration, Ralph runs the script on .3 as a deployment precondition (`docs/ISSUES.md` ISS-009).
- [x] **Step 4:** Record the counts in `docs/modules/access.md` "ISS-001 roster coverage" (counts only, no names).
- [x] **Step 5: Gate, on the .4 counts.**
  - C2, C4, C5 or C7 above 0: Ralph confirms the plan's handling (Review Focus 4 and 5; C2 and C7 rows are simply not offered) before Phase 1. **.4: all 0, so Phase 1 is clear.**
  - C1, C3 or C6 above 0: the lists go to whoever maintains the roster, and must be at 0 (or accepted by Ralph) before Phase 4 ships. **.4: C1 = 20 — accepted by Ralph on 2026-12-10 for the merge to main; they are to be rostered before go-live, and the .3 re-count at go-live (ISS-009) is the check.**
- [x] **Step 6:** Commit.

---

## Phase 1 — Backend: the shared roster pickers

Branch: `fix/iss-001-roster-pickers` from `main`.

### Task 2: Map `app.DepartmentsView`; add roster tables to the test harnesses

**Files:**
- Create: `src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Views/Hris/VwDepartment.cs`
- Create: `src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Views/Hris/VwDepartmentConfiguration.cs`
- Modify: `src/CAS.CoreTrack.Infrastructure/Persistence/DbContexts/CurrentApplicationDbContext.cs` (DbSet)
- Modify: `tests/CAS.CoreTrack.Application.Tests/Scorecard/ScorecardDb.cs`, plus every other harness that creates `app.OperationEmployeeView` (`grep -rl "CREATE TABLE app.OperationEmployeeView" tests/`)
- Modify: `docs/modules/access.md` (views table: `DepartmentsView` now mapped as `VwDepartment`)

**Interfaces:**
- Produces: `VwDepartment { int Id; string? Name; string? Alias; int? DepartmentStatusId; int? DepartmentGroupId; int? CoreServiceId; }`. It is keyless and mapped to `app.DepartmentsView` with columns `id, Name, alias, DepartmentStatusId, DepartmentGroupId, CoreServiceId` (`references/database/Current/app_views.sql:58-61`). Follow `VwOperationEmployeeConfiguration`.
- Produces (harness): every harness gets `app.RosterTeams`, `app.EmployeeRosters`, `app.TraineeEmployeeView` and `app.DepartmentsView`. Roster team 500 "RosterAlpha" (department 19) holds TlA's people and roster team 600 "RosterBravo" (department 7) holds TlB's. TlA is the `TeamLeadId` of the 500 rows, and HRIS teams stay 100/200. Add helpers `Roster(int employeeId, int teamId, int? teamLeadId, bool active = true)` and `RosterTeam(int teamId, string name, int? departmentId, int? defaultLeadId = null, bool active = true)`.

- [ ] **Step 1: Failing test** in `tests/CAS.CoreTrack.Application.Tests/Persistence/` following the existing mapping tests: `DepartmentsView_maps_id_and_name`. Insert `(19, 'Sfr3Dept', ...)` and assert `db.VwDepartments.Single().Name == "Sfr3Dept"` and `.Id == 19`.
- [ ] **Step 2:** `dotnet test tests/CAS.CoreTrack.Application.Tests --filter "FullyQualifiedName~DepartmentsView"`. Expected: FAIL (no `VwDepartments`).
- [ ] **Step 3:** Add the entity, configuration, DbSet and harness tables and seeds.
- [ ] **Step 4:** Run the whole suite: `dotnet test tests/CAS.CoreTrack.Application.Tests`. Expected: all pass. The harness change adds tables only.
- [ ] **Step 5:** Commit: `feat(iss-001): map app.DepartmentsView; roster tables in test harnesses`.

### Task 3: `IRosterPickerService`

**Files:**
- Create: `src/CAS.CoreTrack.Application/Features/Shared/Roster/IRosterPickerService.cs`
- Create: `src/CAS.CoreTrack.Application/Features/Shared/Roster/RosterPickerService.cs`
- Modify: the Application DI registration (where `IScorecardDropdownService` is registered)
- Test: `tests/CAS.CoreTrack.Application.Tests/Access/RosterPickerServiceTests.cs` (on `ScorecardDb`)

**Interfaces:**
- Consumes: `VwDepartment` (Task 2), `IRecordScope.ApplyAsync` (both overloads), `IEmployeeDirectory.CurrentEmployeeIdAsync`.
- Produces:
  ```csharp
  public interface IRosterPickerService
  {
      Task<ApiResponse<List<DropDownDto>>> GetDepartmentsAsync(ScopePolicy policy, CancellationToken ct = default);
      Task<ApiResponse<List<DropDownDto>>> GetBusinessUnitsAsync(ScopePolicy policy, int departmentId, CancellationToken ct = default);
      Task<ApiResponse<List<DropDownDto>>> GetEmployeesAsync(ScopePolicy policy, int departmentId, int businessUnitId, CancellationToken ct = default);
  }
  ```

**Rules (the decisions the implementer cannot make alone):**
- **Base rows.** Active `EmployeeRosters` join active `RosterTeams` join `VwEvrTraineeEmployee` (`IsActive`), projected with a member-init (so `ApplyAsync` can filter it) into an internal `RosterPickerRow { int EmployeeId; string EmployeeName; int TeamId; string TeamName; int? TeamDepartmentId; int? EmployeeDepartmentId; }`.
- **Scope.** `scope.ApplyAsync(rows, policy, r => r.EmployeeId, r => r.EmployeeDepartmentId)`. The department overload works for every policy and is required for `ScopePolicies.PerformanceEvaluation`.
- **Never the caller.** Remove rows where `EmployeeId == me` before deriving any list (Review Focus 2).
- **Departments.** The distinct non-null `TeamDepartmentId` values, named from `VwDepartment.Name`, falling back to `"Department {id}"` when the view has no row.
- **Business units.** The distinct `TeamId` / `TeamName` where `TeamDepartmentId == departmentId`.
- **Employees.** `EmployeeId` / `EmployeeName` where `TeamId == businessUnitId && TeamDepartmentId == departmentId`, distinct by `EmployeeId`.
- **Sorting.** Every list is sorted by name (`StringComparer.OrdinalIgnoreCase`), then by id, the same as `ScorecardDropdownService.Sorted`.

- [ ] **Step 1: Failing tests** (constants from `ScorecardDb`; `Pickers(int caller, params string[] codes)` resolves the service in a `Request`):
  ```csharp
  [Fact] Team_lead_gets_their_roster_team_not_the_HRIS_team()
  // TlA, EmployeeRecord: departments == [(19, "Sfr3Dept")]; units(19) == [(500, "RosterAlpha")]; units(19) has no 100
  [Fact] Team_lead_employees_are_their_roster_members_never_themselves()
  // employees(19, 500) ids == [Agent10, Agent11]
  [Fact] Team_lead_rostered_on_another_team_does_not_see_that_team()
  // Roster(TlA, 600, TlB): TlA's units(7) is empty and departments has no 7   (Review Focus 2)
  [Fact] Admin_sees_every_roster_team_in_the_department()
  // Admin: units(19) == [500]; units(7) == [600]
  [Fact] Department_lead_departments_come_from_the_roster_team()
  // DL in HRIS dept 19 whose reached Agent10 is on a roster team filed under department 7 → departments contains 7   (Review Focus 5)
  [Fact] Inactive_roster_rows_teams_and_HRIS_employees_are_not_offered()
  // Roster(Agent11, 500, TlA, active: false) → employees(19,500) == [Agent10]; inactive team 500 → units(19) empty
  [Fact] Employee_on_two_teams_is_offered_under_each()
  // Roster(Agent10, 600, TlB): Admin employees(7, 600) contains Agent10 and employees(19, 500) contains Agent10
  [Fact] Team_with_no_department_is_offered_under_none()
  // RosterTeam(700, "NoDept", null) with a member → no department list and no units list contains 700
  [Fact] Hr_gets_nothing_under_EmployeeRecord()
  // Hr: departments empty
  ```
- [ ] **Step 2:** `dotnet test tests/CAS.CoreTrack.Application.Tests --filter "FullyQualifiedName~RosterPickerService"`. Expected: FAIL (type missing).
- [ ] **Step 3:** Implement `RosterPickerService` (primary-constructor injection of `IUnitOfWork`, `IQueryExecutor`, `IRecordScope`, `IEmployeeDirectory`) and register it as scoped.
- [ ] **Step 4:** Run the same filter. Expected: PASS. Then run the full suite. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(iss-001): roster-based department, business unit and employee pickers`.

### Task 4: Refuse creating a record about an unrostered employee

**Files:**
- Modify: `src/CAS.CoreTrack.Application/Common/Access/ScopePolicy.cs` (new init property)
- Modify: `src/CAS.CoreTrack.Application/Common/Access/ScopePolicies.cs` (`EmployeeRecord`: `RequiresRosteredSubject = true`; `PerformanceEvaluation` inherits it through `with`; `Policy` leaves it false)
- Modify: `src/CAS.CoreTrack.Application/Common/Access/IEmployeeDirectory.cs`, `src/CAS.CoreTrack.Infrastructure/Identity/EmployeeDirectory.cs`
- Modify: `src/CAS.CoreTrack.Infrastructure/Records/RecordScope.cs` (`EnsureCanCreateAboutAsync`)
- Modify: every test harness that substitutes `IEmployeeDirectory` (`grep -rl "Substitute.For<IEmployeeDirectory>" tests/`)
- Test: `tests/CAS.CoreTrack.Application.Tests/Access/RecordScopeRelationalTests.cs`, `EmployeeDirectoryTests.cs`

**Interfaces:**
- Produces: `ScopePolicy.RequiresRosteredSubject { get; init; }` (bool); `IEmployeeDirectory.IsRosteredAsync(int employeeId, CancellationToken ct = default) : Task<bool>`. It is answered from the memoised `ActiveRosterAsync` rows (any active row on an active team), so it adds no new source query.
- Order in `EnsureCanCreateAboutAsync`: self-check (409), then visibility (404), then the create-type check (409), and **then** the roster check. A Team Lead is still told 404 for someone outside their reach, and the roster check never reveals who exists.
- Message (exact copy): `"This employee is not on the Team Roster. Add them to a team before creating a record about them."`

- [ ] **Step 1: Failing tests.**
  - `EmployeeDirectoryTests.IsRostered_is_true_only_for_an_active_row_on_an_active_team`: active row → true; row inactive → false; team inactive → false; no row → false.
  - `RecordScopeRelationalTests.Create_about_an_unrostered_employee_is_409_for_admin` (the message above).
  - `RecordScopeRelationalTests.Create_about_an_unrostered_out_of_reach_employee_is_404_for_team_lead`.
  - `RecordScopeRelationalTests.Policy_scope_does_not_require_a_roster_row`.
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~IsRostered|FullyQualifiedName~unrostered|FullyQualifiedName~Policy_scope_does_not"`. Expected: FAIL.
- [ ] **Step 3:** Implement. In each `IEmployeeDirectory` fake, make `IsRostered` return `true` for every seeded person (Review Focus 3).
- [ ] **Step 4:** Run the full suite. Expected: PASS, including every existing create test.
- [ ] **Step 5:** Commit: `feat(iss-001): refuse records about employees not on the Team Roster (BR-ACC-010)`.

---

## Phase 2 — Backend: switch the record modules

### Task 5: Scorecard, Coaching, PIP and Performance Evaluation pickers

**Files:**
- Modify: `src/CAS.CoreTrack.Web.Server/Controllers/ScorecardsController.cs:96-110`, `CoachingController.cs:136-150`, `PipsController.cs:144-158`, `PerformanceEvaluationsController.cs:113-127`
- Delete: `src/CAS.CoreTrack.Application/Features/PerformanceEvaluations/EvaluationDropdownService.cs` (and its registration)
- Keep: `IScorecardDropdownService` (Policies still uses it until Phase 5)
- Test: the dropdown tests in `Scorecard/ScorecardServiceTests.cs` (~line 1045), `PerformanceEvaluation/EvaluationServiceTests.cs` (~line 980), and the controller-wiring comments in `Coaching/CoachingServiceTests.cs:965` and `Pips/PipServiceTests.cs:584`

**Interfaces:**
- Consumes: `IRosterPickerService` (Task 3).
- Routes unchanged: `GET dropdowns/departments`, `GET dropdowns/business-units?departmentId=`, `GET dropdowns/employees?departmentId=&businessUnitId=`. **`businessUnitId` becomes a required `int`** on the employees route (missing → 400 from model binding).
- Policies passed: Scorecard → `ScorecardReader.Policy`; Coaching and PIP → their reader's `Policy`; Performance Evaluation → `ScopePolicies.PerformanceEvaluation` for departments and business units (HR's SFR3 filters, as before) and `ScopePolicies.EmployeeRecord` for employees (HR never offered a subject, as before).

- [ ] **Step 1: Update the existing dropdown tests to the roster ids.** For example, the Scorecard test now asserts `units == [new DropDownDto(500, "RosterAlpha")]` and `employees(19, 500)` ids `== [Agent10, Agent11]`. Add `Hr_filters_offer_the_sfr3_roster_departments` for Performance Evaluation: HR's departments contain 19, and employees for HR are empty.
- [ ] **Step 2:** Run those test classes. Expected: FAIL (still on HRIS).
- [ ] **Step 3:** Switch the four controllers and delete `EvaluationDropdownService`.
- [ ] **Step 4:** `dotnet build` (0 warnings as errors) and the full test suite. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(iss-001): record-module pickers read the Team Roster`.

### Task 6: OVR picker (amends BR-OVR-002)

**Files:**
- Modify: `src/CAS.CoreTrack.Web.Server/Controllers/ViolationReportsController.cs:126-143`
- Modify: `src/CAS.CoreTrack.Application/Features/Ovr/OvrService.cs:130-146`, `IOvrService.cs` (remove `GetEmployeesAsync`; the controller calls `IRosterPickerService`)
- Test: `tests/CAS.CoreTrack.Application.Tests/Ovr/OvrServiceTests.cs:190-197`

**Interfaces:**
- OVR employees route becomes `GET dropdowns/employees?departmentId=&businessUnitId=`, both required `int`, with policy `OvrReader.Policy` (the policy `OvrService` uses today).
- `GetTeamLeadsAsync` is unchanged: team leads are not record subjects (BR-OVR-002).

- [ ] **Step 1:** Rewrite the OVR picker test. TlA: `employees(19, 500) == [Agent10, Agent11]`; Admin: `employees(7, 600)` contains Agent20 and never Admin. Delete the department-optional assertions.
- [ ] **Step 2:** Run it. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Full suite. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(iss-001): OVR employee picker reads the Team Roster (BR-OVR-002 amended)`.

---

## Phase 3 — Backend: dashboard filters and the Business Unit shown on records

### Task 7: Roster team as the Business Unit filter and display

**Files:**
- Create: `src/CAS.CoreTrack.Application/Features/Shared/Roster/RosterTeams.cs`
- Modify (filter): `DashboardRowsAsync` in `Scorecards/ScorecardService.cs:88-100`, `PerformanceEvaluations/PerformanceEvaluationService.cs`, `Coaching/CoachingService.cs`, `Pips/PipService.cs`, `Ovr/OvrService.cs`
- Modify (display): `Scorecards/ScorecardReader.cs:141-170`, `Coaching/CoachingReader.cs:203`, `Pips/PipReader.cs:221`, `PerformanceEvaluations/EvaluationReader.cs`, `Ovr/OvrHomeSources.cs:75-101` (`grep -n "TeamName" src/CAS.CoreTrack.Application/Features/{Scorecards,Coaching,Pips,PerformanceEvaluations,Ovr}` is the complete list; Policies is excluded)
- Test: each module's service tests

**Interfaces:**
- Produces:
  ```csharp
  internal static class RosterTeams
  {
      /// Current active roster team name per employee; with several active rows, the one with the latest UpdatedAt ?? CreatedAt, then highest EmployeeRosterId.
      public static Task<Dictionary<int, string>> CurrentTeamNamesAsync(IUnitOfWork uow, IQueryExecutor executor, IReadOnlyCollection<int> employeeIds, CancellationToken ct);
  }
  ```
- Filter predicate (all five services, replacing the HRIS `e.TeamId == team` clause): the subject has an active `EmployeeRoster` row with `TeamId == team` on an active team. The **department** filter stays the subject's current HRIS department.

- [ ] **Step 1: Failing tests.** One per module, named `<Module>_dashboard_business_unit_filter_uses_the_roster_team`: filtering by 500 returns Agent10's record and filtering by 100 returns nothing. Plus `Scorecard_detail_business_unit_is_the_roster_team_name` (`"RosterAlpha"`) and `Business_unit_is_the_latest_active_roster_row` (Review Focus 4).
- [ ] **Step 2:** Run them. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Full suite. Expected: PASS.
- [ ] **Step 5:** Commit: `feat(iss-001): dashboard business unit filter and record display use the roster team`.

---

## Phase 4 — Client: cascade on the data-entry pages

### Task 8: Required Business Unit and single-option defaults

**Files:**
- Create: `src/cas.coretrack.web.client/src/shared/coretrack/hooks/useSingleOptionDefault.ts`
- Modify (schemas: Business Unit required): `features/{scorecards,performanceEvaluations,coaching,pips,violationReports}/schema.ts`
- Modify (forms): `features/scorecards/hooks/useScorecardEntryForm.ts`, `features/performanceEvaluations/hooks/useEvaluationEntryForm.ts`, `features/coaching/hooks/useCoachingEntryForm.ts`, and the PIP and OVR entry-form hooks
- Modify (queries and API): each module's `queries.ts` and `api.ts` employees call. OVR gains `businessUnitId` and a `useViolationReportBusinessUnits` query, and its entry page gains the Business Unit select.
- Modify: `src/cas.coretrack.web.client/src/mocks/*.ts` so the mocks return roster-shaped lists

**Interfaces:**
- Produces: `useSingleOptionDefault(options: DropDownDto[] | undefined, current: number | null | undefined, select: (id: number) => void): void`. When `options` has exactly one item and `current` is not that item's id, it calls `select(options[0].id)`. Otherwise it does nothing.
- Schema: `businessUnitId` keeps type `number | null`, and a `.test` rejects `null` or `≤ 0` with the module's message `businessUnitRequired` = `"Business Unit is required."`.
- Employees query `enabled` only when both `departmentId > 0` and `businessUnitId > 0`. The Employee select is disabled until then.
- Department default: `useSingleOptionDefault(departments.data, departmentId, changeDepartment)`. Business Unit default: `useSingleOptionDefault(businessUnits.data, businessUnitId, changeBusinessUnit)`. The existing "pick the first employee" effect stays.
- OVR: remove "picking the employee fills the department when none is chosen"; Department is now chosen first (BR-OVR-002 amended).
- Dashboard filter components (`*Filters.tsx`) are unchanged apart from the data they receive; Business Unit stays optional there.

- [ ] **Step 1:** Implement the hook, the schemas and the five forms. The client has no test runner, so verification is build, lint and the live check below.
- [ ] **Step 2:** `cd src/cas.coretrack.web.client && npm run build`. Expected: exit 0.
- [ ] **Step 3:** `npm run lint`. Expected: exit 0 (`--max-warnings 0`).
- [ ] **Step 4: Live check on dev** (API with `dotnet run --project src/CAS.CoreTrack.Web.Server --launch-profile https`, plus `npm run dev`; switch roles as ISS-003 describes). On Scorecard Data Entry:
  - A Team Lead with one roster team sees Department and Business Unit already selected, and Employee lists that team's roster members only.
  - A Department Lead sees their department selected.
  - Admin must choose a Business Unit before Employee enables.
  - Submitting with no Business Unit shows "Business Unit is required."

  Repeat the Team Lead case on Performance Evaluation, Coaching, PIP and OVR. Record the results in `docs/RUNTIME-ACCEPTANCE.md`.
- [ ] **Step 5:** Commit: `feat(iss-001): entry forms cascade Department → Business Unit → Employee from the roster`.

---

## Phase 5 — Policies (separate; outline only)

`pol.DocumentPermissions.TeamId` holds HRIS team ids, migrated rows included. An HRIS team does not map one-to-one to a roster team, so this phase starts with a decision, not code. Do not start it until Phases 1–4 are merged and the Phase 0 counts are known.

- [ ] **Step 1:** Write a read-only count of the stored team-level targets per document (`ScopeLevel = 'TEAM'`). Ralph runs it on .4, and on .3 once `cas.coretrack` is live there.
- [ ] **Step 2:** Ralph decides how each existing HRIS-team target converts. Options: to the roster teams whose members share the HRIS team; to employee-level targets frozen at conversion time; or to a department-level target.
- [ ] **Step 3:** Write a detailed plan for: a conversion script (re-runnable, with a dry-run count); `PoliciesController` dropdowns switched to `IRosterPickerService` with `ScopePolicies.Policy`; and `PolicyService.cs:432-453` and `PolicyReader.cs:64-71, 205-231` joining roster teams. Then delete `IScorecardDropdownService`.

---

## Phase 6 — Documentation and close-out

### Task 9: Docs

**Files:**
- `docs/BUSINESS-RULES.md`: add BR-ACC-010 (ADR 0011 decisions 1–6), amend BR-OVR-002 (Business Unit required, department no longer filled from the employee).
- `docs/modules/access.md`: replace the HRIS Business Unit wording; add a Known gotcha ("roster team ids and HRIS team ids are different numbers; never join them").
- `docs/modules/{scorecard,performance-evaluation,coaching,pip,ovr}.md`: update the pickers and filters sections.
- `docs/adr/0011-…md` and `docs/adr/README.md`: status Accepted.
- `docs/ISSUES.md`: move ISS-001 to Closed with the merge commit.

- [ ] **Step 1:** Make the edits.
- [ ] **Step 2:** Final verification: `dotnet build`, `dotnet test`, and `npm run build && npm run lint` in the client. Expected: all exit 0. Paste the real output into the PR description.
- [ ] **Step 3:** Commit: `docs(iss-001): BR-ACC-010, module docs, close ISS-001`.
