# CoreTrack Plan 00: Foundation

> **For agentic workers:** Execute task by task with the agents named in each task (see
> `docs/AGENT-WORKFLOW.md`). Steps use checkbox (`- [ ]`) syntax for tracking. End every task
> with the hand-off block from `docs/AGENT-WORKFLOW.md` §3.

**Window:** Fri Nov 20 – Tue Dec 1, 2026 (timeline 2.1.2, 2.2, 2.3, 2.4; Nov 30 is a holiday).
Every module plan depends on this one.

**Goal:** Point the app at `[cas.coretrack]`; move access control to the `app` tables
(ADR 0005); build the record scope (ADR 0006), the signature lifecycle, the employee
directory, the file/PDF/email abstractions, the CoreTrack layout and branding, the role
previews, and the shared page parts every module reuses.

**Architecture:** Design §6.1–6.9. All shared server code lives in
`src/CAS.CoreTrack.Application/Common/{Access,Records,Files,Documents}` (interfaces and
policies) and `src/CAS.CoreTrack.Infrastructure/{Identity,Records,Files,Documents}`
(implementations). Shared client code lives in `src/cas.coretrack.web.client/src/shared/coretrack/`.

**Tech stack:** .NET 9, EF Core 9, FluentValidation, Mapster, xUnit + NSubstitute; React 19,
TypeScript strict, Tailwind 4 + shadcn, TanStack Query/Table, react-hook-form + yup.

**Spec:** `docs/superpowers/specs/2026-11-20-coretrack-build-design.md` §3, §5, §6, §8, §11;
`2026-11-20-coretrack/business-rules-reference.md` §0; `prototype-reference.md` §1; ADRs
0001–0006.

## Global constraints

Design §3 applies verbatim. In addition:

- Branch `ct/00-foundation`.
- The template's System Configuration slice is the only existing feature. It must keep
  working, now against `app.*`, at the end of every task.
- `npm run verify:templates` passes at the end of Tasks 4, 12 and 13 (it needs a clean tree,
  so run it before staging, from a scratch copy if needed).

## Decisions this plan depends on

| # | Needed by | Default if unanswered |
| --- | --- | --- |
| 1 | Task 6 | The matrix of Oct 14 as in `business-rules-reference.md` §0 |
| 3 | Task 6 | Admin may create records about anyone |
| Senior TL reach | Task 6 | The deck has two readings: slide 3 says "Own team and sub-team", the module slides say "Own department". Ask Ralph in Task 1; until answered, use **team and sub-team**, the narrower reading. |
| D3–D5 | Tasks 8, 11 | As written in design §11 |

## Review focus

1. A grant revoked in `app.UserAccessTypePermissions` takes effect on the caller's next
   request (pinned by Task 4 tests).
2. A TL requesting another team's record id gets exactly the 404 text a missing id gets
   (pinned by Task 6 `ScopePolicyTests`).
3. A preview header sent by a non-Admin is ignored. A preview can only narrow, never widen
   (Task 9).
4. A second signature by the same role on one record is refused (409) by the service and by
   the unique index (Task 7).
5. A file download checks the parent record's scope before reading the disk (Task 8).

## File structure (new unless marked)

```
src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Tables/App/
  UserAccess.cs  UserAccessType.cs  Permission.cs  UserAccessTypePermission.cs
  SystemMenu.cs  UserAccessTypeMenu.cs  EmployeeSavedSignature.cs  RosterTeam.cs  EmployeeRoster.cs
src/CAS.CoreTrack.Domain/Entities/CurrentApplication/Views/Hris/   (Task 3)
src/CAS.CoreTrack.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/App/*Configuration.cs
src/CAS.CoreTrack.Application/Common/Access/
  AccessTypeCodes.cs  ScopePolicy.cs  ScopePolicies.cs  IRecordScope.cs  IEmployeeDirectory.cs
src/CAS.CoreTrack.Application/Common/Records/
  IScopedRecord.cs  ISignature.cs  RecordStatus.cs  RecordLifecycle.cs
src/CAS.CoreTrack.Application/Common/Files/IFileStore.cs
src/CAS.CoreTrack.Application/Common/Documents/{IPdfRenderer,IEmailSender}.cs
src/CAS.CoreTrack.Application/Features/SavedSignatures/*
src/CAS.CoreTrack.Infrastructure/Records/RecordScope.cs
src/CAS.CoreTrack.Infrastructure/Identity/{CurrentUser,EmployeeDirectory,PreviewContext}.cs   (modify / new)
src/CAS.CoreTrack.Infrastructure/Files/LocalFileStore.cs
src/CAS.CoreTrack.Web.Server/Controllers/SavedSignaturesController.cs
references/database/Sql/App_Views.sql            (Task 3)
references/database/Sql/App_Menus_And_Grants.sql  (Task 5)
src/cas.coretrack.web.client/src/shared/coretrack/{components,lib,hooks}/...
tests/CAS.CoreTrack.Application.Tests/{Access,Records}/...
docs/modules/access.md
```

---

### Task 0: Baseline (Nov 20, morning)

- [ ] Create branch `ct/00-foundation`.
- [ ] Run `dotnet build CAS.CoreTrack.Web.sln` and `dotnet test`. Then, in the client,
  `npm ci`, `npm run build` and `npm run lint`. Record the counts (expected: 0 warnings, 15
  tests, and the one known lint error at `src/shared/hooks/use-mobile.ts`).
- [ ] Confirm with Ralph that the super-application row `database_connections.connection_name =
  'CoreTrack'` decrypts to `[cas.coretrack]` on 172.16.254.4. For local work, use the
  Development override `ConnectionStrings:CoreTrack` in `appsettings.Development.json`, which
  is never committed.

### Task 1: Cross-cutting rules and glossary (business-analyst, Nov 20)

**Files:** `docs/BUSINESS-RULES.md`, `docs/GLOSSARY.md`, `docs/modules/access.md` (from `_TEMPLATE.md`)

- [ ] Copy BR-ACC-001…006 and BR-SIG-001…009 from `business-rules-reference.md` §0 into the
  register, status `Proposed` (BR-ACC-006 is `Open — decision #3`).
- [ ] Ask Ralph which Senior Team Lead reach applies (team + sub-team, or department). Record
  the answer as BR-ACC-001's wording.
- [ ] Glossary entries: access type, scope, senior staff, own record, Pending, Completed,
  signed / locked, available (ADR 0002), snapshot, saved signature, Team Roster, direct report.
- [ ] Fill `docs/modules/access.md`: purpose, entities (`app.*`), rules (IDs only), permissions,
  dependencies. Gotchas start empty.
- [ ] Commit `docs: register cross-cutting rules (BR-ACC, BR-SIG)`.

### Task 2: Map the `app` schema (database-engineer → backend-engineer, Nov 20 – Nov 23)

**Files:** the `Domain/.../Tables/App/*.cs` and `Configurations/.../App/*Configuration.cs`
files above; modify `CurrentApplicationDbContext.cs`.

- [ ] For each table in `references/database/Sql/App_Schema.sql`:
  - `UserAccessTypes`, `Permissions`, `UserAccessTypePermissions`, `UserAccess`,
    `SystemMenus`, `UserAccessTypeMenus`, `EmployeeSavedSignatures`, `RosterTeams`,
    `EmployeeRosters`.
  - Write the entity: properties named after the columns, implementing `IAuditableRecord` where
    the table has audit columns.
  - Write its configuration: `ToTable("<Table>", "app")`, every column via `HasColumnName`, the
    keys, FKs and filtered unique indexes exactly as in the SQL (ADR 0003).
- [ ] **Watch:** `RosterTeams.CreatedBy` and `EmployeeRosters.CreatedBy` are `INT NOT NULL`. A
  save with no signed-in user must fail with a clear `ConflictException`, never a SQL error.
  Assert this in `AuditStampTests`.
- [ ] Add `DbSet`s. Remove the template's `dbo` access mappings (`UserAccess`,
  `UserAccessType`, `Permission`, `UserAccessTypePermission`, `SystemMenu` under `Tables/`)
  once Task 4 has moved their consumers. Keep both sets only within this task, under different
  class names, if you need to compile in between.
- [ ] Run `dotnet ef dbcontext info --context CurrentApplicationDbContext` with
  `CAS_DESIGN_TIME_CONNECTION` pointing at a scratch copy of cas.coretrack. Expect no errors.
- [ ] Commit `feat(app): map the app schema access, menu, signature and roster tables`.

### Task 3: Employee directory and HRIS views (database-engineer → backend-engineer, Nov 23)

**Files:** `references/database/Sql/App_Views.sql`, `Domain/.../Views/Hris/*.cs`,
`Application/Common/Access/IEmployeeDirectory.cs`, `Infrastructure/Identity/EmployeeDirectory.cs`

- [ ] Ralph runs `sp_helptext` on the old views in `[cas.ops_portal]` and pastes the output
  into the task: `vw_operation_employees`, `vw_staffings`, `vw_evr_trainee_employees`,
  `vw_evr_shift_attendance_logs`, and the HRIS user view behind the template's
  `vw_combined_user_informations`.
- [ ] Write `App_Views.sql`, which recreates them as `app.vw_*` over the same HRIS sources
  (`CREATE OR ALTER VIEW`, re-runnable). The columns must keep the EF property names that the
  migration scripts assume (`EmployeeId, ShiftDate, ShiftStart, ShiftEnd, ClockIn, ClockOut,
  Tag, Late, Undertime, DepartmentId`). Ralph applies it twice to a scratch database.
- [ ] Map the views read-only (`ToView("vw_…", "app")`, `HasNoKey` or a key where unique).
- [ ] Implement `IEmployeeDirectory`:
  - `GetAsync(employeeId)` → name, position, department id/name, business unit, access type
    codes;
  - `CurrentEmployeeIdAsync()`;
  - `TeamMemberIdsAsync(leadEmployeeId, includeSubTeams)` from `app.EmployeeRosters` (active)
    and `RosterTeams.DefaultTeamLeadId`;
  - `DepartmentEmployeeIdsAsync(departmentId)`;
  - `IsSeniorStaffAsync(employeeId)` (access type in OM / BPM / STL).
  Results are cached per request.
- [ ] Tests: `EmployeeDirectoryTests`, with a fake query executor and two teams under one lead.
- [ ] Commit `feat(app): employee directory over the HRIS views and Team Roster`.

### Task 4: Access control on the `app` tables (backend-engineer, Nov 23 – Nov 24) — ADR 0005

**Files:** modify `Infrastructure/Identity/CurrentUser.cs`, `Persistence/Repositories/UserAccessRepository.cs`,
`Application/Features/{SystemMenus,UserAccesses,UserAccessTypes}/*`,
`Domain/Common/IAuditableEntity.cs` (delete), `AuditableEntityInterceptor.cs`, the client
`features/system-configuration/*`, and the existing tests.

- [ ] `CurrentUser.GetPermissionsAsync`: join `app.UserAccess` (active) →
  `UserAccessTypePermissions` (active) → `Permissions` (active), once per request.
- [ ] Add `GetAccessTypeCodesAsync()` (returns `AccessTypeCode`, never display names; D1).
- [ ] `UserAccessRepository`: the menu tree comes from `SystemMenus` joined through
  `UserAccessTypeMenus` for the caller's active types. Return `DISTINCT` rows, ordered by
  `DisplayOrder` (the query in `App_Schema.sql` DESIGN NOTES item 2).
- [ ] System Configuration slice:
  - re-point services, DTOs and validators to the new entities;
  - menus are one row per menu, with access types granted through a multi-select;
  - access types gain `AccessTypeCode` (read-only after create).
  Keep every existing guard (self-lockout, orphan, cycle) and its tests, updated to the new
  shapes.
- [ ] Merge `IAuditableEntity` into `IAuditableRecord` (INT ids). Remove the string branch from
  the interceptor. `Categories`/`Items` move with Task 12, or temporarily implement
  `IAuditableRecord` if Task 12 is cut.
- [ ] `verify_token` and the menu payload include `accessTypes: string[]`.
- [ ] Tests: the permission join honours `IsActive` on all three tables; a revoked grant drops
  on the next request; the menu tree is de-duplicated across two access types.
- [ ] `npm run verify:templates`. Commit `feat(app): resolve access and menus from the app schema (ADR 0005)`.

### Task 5: CoreTrack menus and grants (database-engineer, Nov 24)

**Files:** `references/database/Sql/App_Menus_And_Grants.sql` (new, re-runnable)

- [ ] Menu rows, following the prototype's sidebar (`prototype-reference.md` §1):
  - Overview: Dashboard.
  - Performance: Scorecard, Performance Evaluation, Coaching, PIP.
  - Compliance: Violation Reports, Policies (+ File Manager).
  - Analytics & training: SFR3 Analytic Dashboard, Trainee Attendance (its 7 pages as
    children).
  - Administration: Announcements, System Settings.
  Each row carries the route the module plan will use, and is granted to access types per the
  matrix.
- [ ] Permission grants for the existing 61 codes, per `business-rules-reference.md` §0, §6,
  §8, §9. Write them as one `VALUES` table of (AccessTypeCode, PermissionCode) joined by
  **code**, never by id, so a re-run cannot widen a grant.
- [ ] Ralph applies the script twice to a scratch copy. The second run must change 0 rows.
- [ ] Commit `feat(db): CoreTrack menus and RBAC grants`.

### Task 6: Record scope (backend-engineer, Nov 24 – Nov 25) — ADR 0006

**Files:** `Application/Common/Access/{AccessTypeCodes,ScopePolicy,ScopePolicies,IRecordScope}.cs`,
`Application/Common/Records/IScopedRecord.cs`, `Infrastructure/Records/RecordScope.cs`,
`tests/.../Access/ScopePolicyTests.cs`

- [ ] `IScopedRecord`: `SubjectEmployeeId` (who the record is about), `CreatedBy`,
  `DepartmentId?`, `IsSignedByEmployee`.
- [ ] `ScopePolicy`:
  - `Reach` per access type (`All`, `Department`, `TeamAndSubTeam`, `Team`, `Own`, `None`);
  - `ReadOnlyTypes`;
  - `SeniorStaffOverlay`;
  - `NoSelfRecords`;
  - `EditUntilSignedTypes`;
  - `DeleteSignedTypes`;
  - `DeleteOwnUnsignedTypes`;
  - `ExtraEditors` (a delegate, e.g. the PIP creator).
  Add `ScopePolicies.EmployeeRecord` (the five-module matrix); later plans add policies for
  Policies, SFR3 and EVR.
- [ ] `IRecordScope` methods, with the exceptions they throw:

  | Method | Throws |
  | --- | --- |
  | `IQueryable<T> Apply<T>(IQueryable<T>, ScopePolicy)` | — (expression-translatable filter over subject ids) |
  | `EnsureCanViewAsync` | `NotFoundException` |
  | `EnsureCanCreateAboutAsync(employeeId)` | `ConflictException` (self-record); `NotFoundException` (out of scope) |
  | `EnsureCanEditAsync` | `ConflictException` (signed); `NotFoundException` (out of scope) |
  | `EnsureCanDeleteAsync` | `ConflictException` (signed and not a delete-signed type) |
  | `EnsureCanSignAsync(record, role)` | `NotFoundException` (out of scope) |

- [ ] Admin, OM and BPM bypass the department and team filter, but not the senior-staff
  overlay for OM/BPM peers (BR-ACC-003: higher ranks only).
- [ ] The caller always reaches records about themselves (BR-ACC-002).
- [ ] `ScopePolicyTests` theory: 8 access types × subject {self, own team, sub-team, own
  department, other department, OM, BPM, STL} × action {view, create, edit unsigned, edit
  signed, delete unsigned, delete signed}. Expectations come from the matrix and are named
  `BR_ACC_001_…` / `BR_ACC_003_…` / `BR_ACC_004_…` / `BR_SIG_002_…`.
- [ ] Commit `feat(access): record scope with the RBAC matrix policy (ADR 0006)`.

### Task 7: Signature lifecycle and saved signatures (backend-engineer, Nov 25 – Nov 26)

**Files:** `Application/Common/Records/{ISignature,RecordStatus,RecordLifecycle}.cs`,
`Application/Features/SavedSignatures/*`, `Web.Server/Controllers/SavedSignaturesController.cs`,
`tests/.../Records/RecordLifecycleTests.cs`, `SavedSignatureServiceTests.cs`

- [ ] `RecordStatus` holds the string constants `Pending` and `Completed`, matching the CHECK
  constraints.
- [ ] `RecordLifecycle.AddSignature(record, role, employeeId, image)` refuses a second
  signature by the same role (409, BR-SIG-006).
- [ ] `RecordLifecycle.Complete(record, rule)` sets the status in the same unit of work as the
  signature (BR-SIG-005); signing times come from `IDateTimeProvider`.
- [ ] Saved signatures over `app.EmployeeSavedSignatures`: list mine, create (refused at 3
  active, BR-SIG-003), delete (sets `IsDeleted`). Permissions `savedsignature.view/create/delete`.
- [ ] Tests named `BR_SIG_003_…`, `BR_SIG_005_…`, `BR_SIG_006_…`.
- [ ] Commit `feat(records): signature lifecycle and saved signatures`.

### Task 8: Files, PDF and email abstractions (backend-engineer, Nov 26)

**Files:** `Application/Common/Files/IFileStore.cs`,
`Application/Common/Documents/{IPdfRenderer,IEmailSender}.cs`,
`Infrastructure/Files/LocalFileStore.cs`, `appsettings.json` (keys only, empty values)

- [ ] `IFileStore`:
  - `SaveAsync(stream, purpose, originalName)` → `StoredFile(StoredFileName GUID, Size, Hash,
    ContentType)`;
  - `OpenReadAsync(storedFileName, purpose)`;
  - `PurgeAsync`.
  - Purposes carry their own allow-list and size limit: `CoachingAttachment` (pdf),
    `PolicyDocument` (docx/doc), `FileManager` (from `fmg.AllowedFileTypes`), `Sfr3Import`
    (xlsx/csv), `AnnouncementAsset`.
  - The root comes from configuration `Files:Root`, outside the web root.
  - Path traversal is impossible: only GUID names touch the disk.
- [ ] Define `IPdfRenderer` and `IEmailSender` as interfaces only.
- [ ] Note D3 for Plan 02: check which library the old portal uses for its PDFs, and its licence.
- [ ] Tests: refuse an extension outside the allow-list; refuse an oversized file; a stored
  name never contains the original name.
- [ ] Commit `feat(files): file store and document abstractions`.

### Task 9: Layout, branding and role previews (frontend-engineer + backend-engineer, Nov 24 – Nov 26)

**Files:**
- `src/app/layouts/{Sidebar,Header,UserMenu}.tsx` (modify)
- `src/shared/components/common/CoreMark.tsx` (modify)
- `src/shared/coretrack/components/{CoreTrackLockup,PreviewBar,HrViewOnlyBar}.tsx`
- `src/shared/coretrack/lib/preview.ts`
- `Infrastructure/Identity/PreviewContext.cs`

- [ ] Lockup per `prototype-reference.md` §1 (Playfair Display 600, CORE in brand red, TRACK
  in the text colour, small-caps subtitle; 34 px in the sidebar). Add Playfair through the
  existing `@fontsource-variable/playfair-display`. Change the "CORE AGILE SYSTEM" literals
  only where the prototype shows CoreTrack.
- [ ] The sidebar renders the five sections from the menu API, with the pill selection style.
  Administration shows only when the menu API returns it.
- [ ] Profile menu:
  - the Portal | Executive switch (the Executive route is a placeholder until Plan 13);
  - "Preview as Agent (employee)" and "Preview as HR (view-only)", for Admin only;
  - the header shows the current role.
- [ ] Preview semantics (security-auditor reviews this):
  - The client sends `X-CoreTrack-Preview: AGENT|HR_PERSONNEL`.
  - `PreviewContext` honours it **only** when the caller holds `ADMIN`.
  - It replaces the caller's effective access types for scope **and** permissions. It can
    narrow, never add.
  - Writes are refused (409 "Preview is read-only").
- [ ] Commit `feat(shell): CoreTrack layout, branding and role previews`.

### Task 10: Login, guards and what each type sees (frontend-engineer, Nov 25 – Nov 26)

- [ ] `AuthProvider` keeps the template flow. Store `accessTypes` from `verify_token`.
- [ ] `PermissionGuard` is unchanged. Add `AccessTypeGuard` for pages that are type-based
  rather than permission-based (Administration, HR mode).
- [ ] An out-of-scope or missing record route renders the template's NotFound page; it never
  shows "forbidden".
- [ ] Commit `feat(shell): access-type guard and not-found handling`.

### Task 11: Common page parts (frontend-engineer, Nov 27 + Dec 1)

**Files:** `src/shared/coretrack/components/`:

- `RowActionsMenu.tsx` (+ `lib/rowActions.ts`: status-aware filtering; destructive last)
- `FormSection.tsx`
- `RecordPageShell.tsx` (avatar header, facts strip, content slot, `SignaturesPanel` with
  status timeline, lock banner)
- `SignatureDialog.tsx` (Draw / Saved, max 3) and `SignHerePad.tsx` (dashed pad, canvas →
  data URL, D5)
- `CheckTileGroup.tsx`
- `FileDropzone.tsx` (accept list from the purpose)
- `RichTextField.tsx` (D4; sanitised on the server)
- `PeriodPicker.tsx` (+ `lib/period.ts`: This month / Last month / Last 3 months, Manila dates)
- `SummaryTiles.tsx`
- `StatusBadge.tsx`
- `ExportCsvButton.tsx` (+ `lib/csv.ts`)

- [ ] Each component uses template tokens only and passes `npm run lint` with no new
  dependencies, except for D4's editor, which needs Ralph's approval of the package.
- [ ] Add a dev-only `/dev/components` page (route behind `import.meta.env.DEV`) that shows
  every part in its states, for the walk-through at 1280 / 900 / 380 px, light and dark.
- [ ] Commit `feat(ui): CoreTrack common page parts`.

### Task 12: Remove the template samples (backend-engineer + frontend-engineer, Dec 1) — cut first if late

- [ ] Remove `Categories` and `Items` (backend, client, menus, mocks, tests) with
  `node tools/remove-module.mjs` for each, then delete by hand what the script reserves.
- [ ] Re-point `docs/CONVENTIONS.md` / `ADDING-A-MODULE.md` citations to the System
  Configuration slice (D7).
- [ ] Update `verify-templates.mjs` if it names them; run `npm run verify:templates`.
- [ ] Commit `refactor: remove the template sample modules (D7)`.

### Task 13: Verification and hand-off (all, Dec 1)

- [ ] `dotnet build` (0 warnings), `dotnet test`, client `npm run build` and `npm run lint`.
- [ ] Browser walk-through against the real API:
  - log in as Admin;
  - check that the sidebar matches the prototype;
  - preview as Agent and as HR;
  - check that System Configuration still works on `app.*`.
- [ ] security-auditor pass on Tasks 4, 6, 8 and 9. code-reviewer approves.
- [ ] `docs/modules/access.md` gotchas; add ADR 0007 "Admin role previews narrow scope and are
  read-only" (documentation-manager).

## Produces for Plans 01–15

- The `app` entities, `IEmployeeDirectory`, `IRecordScope` + `ScopePolicies.EmployeeRecord`,
  `RecordLifecycle`, saved signatures, `IFileStore`, and the `IPdfRenderer` / `IEmailSender`
  interfaces.
- The menu rows and grants for every module.
- The shared client parts listed in Task 11; `PreviewContext`; `AccessTypeGuard`.

## Spec coverage

Design §6.1 (Task 4), §6.2 (Task 3), §6.3 (Task 6), §6.4 (Task 7), §6.6–6.7 (Task 8), §6.9
(Tasks 9–11), §8 (Task 5), §11 D1 (Task 4), D3–D5 (Tasks 8, 11), D7 (Task 12). Rules BR-ACC-*
and BR-SIG-*.
