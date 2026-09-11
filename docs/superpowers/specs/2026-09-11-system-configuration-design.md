# System Configuration module — design

Date: 2026-09-11
Status: approved for planning

## Purpose

Add a **System Configuration** page giving CRUD over the three tables that govern
navigation and system access: `system_menus`, `user_access`, and `user_access_types`.

Today these tables are populated only by `db/seed/001_template_tables.sql` and edited by
hand in SQL. This module makes them administrable from the application.

`Categories` and `Items` are **kept unchanged**. They remain the generator's reference
implementation, cited throughout `docs/CONVENTIONS.md`, `docs/ADDING-A-MODULE.md` and
`tools/templates/`. This module is additive.

## What already exists

No schema work, no migration, no DDL. All three tables, their entities, and their EF
configurations exist and are mapped:

| Table | Entity | Configuration |
|---|---|---|
| `user_access_types` | `Domain/Entities/CurrentApplication/Tables/UserAccessType.cs` | `UserAccessTypeConfiguration.cs` |
| `user_access` | `.../UserAccess.cs` | `UserAccessConfiguration.cs` |
| `system_menus` | `.../SystemMenu.cs` | `SystemMenuConfiguration.cs` |

All three are registered as `DbSet`s on `CurrentApplicationDbContext`, discovered by the
assembly scan in `OnModelCreating`. The view `vw_combined_user_informations` is mapped as
`VwCombinedUserInformation` and is already joined against `user_access` in
`UserAccessRepository.GetLoggedUserAsync`.

This work is service, controller, and UI code over schema that is already in place.

## Three schema constraints that shape the design

These were found by reading the DDL and EF configs. Each one changes what the code must do,
so each is stated here rather than discovered during implementation.

### 1. `user_access.id` is not an identity column

`db/seed/001_template_tables.sql` declares `id INT NOT NULL` — no `IDENTITY(1,1)` — and
`UserAccessConfiguration` marks it `ValueGeneratedNever()`. Every other table in this
template uses an identity column.

**Consequence:** `UserAccessService.CreateAsync` must assign the id itself, as
`MAX(id) + 1` computed inside the same transaction as the insert.

**Known limitation:** two concurrent creates can race on `MAX(id) + 1` and one will fail on
the primary key. This is an administrative screen used by few users, so the design accepts
the race rather than introducing a sequence table or changing the column to an identity —
either would be a schema change to a table shared with other CAS systems. The failure is a
clean primary-key violation, not silent corruption.

### 2. `user_access` and `system_menus` are not auditable

Neither entity implements `IAuditableEntity`, so `AuditableEntityInterceptor` does not stamp
them. This is deliberate and is not changed here.

- `user_access` has its own `created_by` (INT) and `created_date` (DATETIME) columns. The
  service sets them explicitly from `ICurrentUser.UserId` and `IDateTimeProvider.Now`, per
  the timestamp rule in `docs/CONVENTIONS.md`. They are set on create and never modified on
  update.
- `system_menus` has no audit columns at all. None are added.

### 3. `system_menus` has no `is_active` column

Unlike `categories`, a menu cannot be soft-deleted. `DeleteAsync` performs a hard `DELETE`,
which makes the orphan guard in the next section load-bearing rather than cosmetic.

`user_access` and `user_access_types` both have `is_active` and are soft-deleted, matching
`CategoryService.DeleteAsync`.

## Guard rails

These three tables decide who can reach the system and what they see. An unguarded UI lets an
administrator remove their own access or orphan every child menu with one click. Every guard
below throws `ConflictException` — mapped to HTTP 409 by `ExceptionHandlingMiddleware` — with
a message naming the specific reason.

"Your own account" means `ICurrentUser.UserId`.

### UserAccessTypes

1. Cannot deactivate or delete the access type held by your own active `user_access` grant.
2. Cannot delete a type that still has active `user_access` grants. The FK would reject it
   anyway; the guard replaces an opaque SQL error with a message naming the count.
3. Cannot delete a type that still has `system_menus` rows, for the same reason.
4. `access_type` is unique among active rows. A deactivated name may be reused, matching the
   filtered-unique-index behaviour of `categories`.
5. Delete is soft: `is_active = 0`.

### UserAccess

1. Cannot delete or deactivate your own grant.
2. Cannot grant a user an access type whose `is_active` is false.
3. One active grant per `user_id`. A second active grant is rejected — `GetLoggedUserAsync`
   calls `FirstOrDefaultAsync` over active grants, so a second row would make the user's
   effective role depend on row order.
4. Delete is soft: `is_active = 0`.

### SystemMenus

1. Cannot delete a menu that is the `parent_id` of another row. `UserAccessRepository`
   deliberately re-promotes a menu whose parent is missing to top level, so deleting a parent
   would silently restructure the sidebar rather than fail.
2. A menu cannot be its own parent, and a parent chain cannot form a cycle.
3. `menu_name` and `menu_path` are `NVARCHAR(50)`; `menu_icon` is `NVARCHAR(50)` nullable.
   Validators enforce these lengths so over-long input is a 400 from the validation filter,
   not a SQL truncation error.
4. Delete is hard (see constraint 3 above).

## Backend structure

Three feature folders under `src/CAS.SystemTemplate.Application/Features/`, each following the
shape of `Features/Categories/` exactly: services return `ApiResponse`/`ApiResponse<T>` built
with `ApiResponses.Ok(...)`, controllers contain no `try`/`catch`, entities are reached through
`unitOfWork.Repository<T>()` with no per-entity repository class, and any `IQueryable` is
materialised through `IQueryExecutor`.

```
Features/UserAccessTypes/   IUserAccessTypeService, UserAccessTypeService,
                            UserAccessTypeDtos, UserAccessTypeValidators
Features/UserAccesses/      IUserAccessService, UserAccessService,
                            UserAccessDtos, UserAccessValidators
Features/SystemMenus/       ISystemMenuService, SystemMenuService,
                            SystemMenuDtos, SystemMenuValidators
```

Each service exposes the `ICategoryService` surface: `GetAllAsync`, `GetByIdAsync`,
`GetDropDownAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`.

**No service exposes `GetTableAsync`.** An earlier draft of this spec gave `UserAccessService`
and `SystemMenuService` the server-side `DataTableRequest` surface that `ItemService` uses.
That is dropped: all three of these tables are administrative and small — a system has a
handful of access types, one menu row per entry per access type, and one grant per user — and
the page renders them with client-side filtering, exactly as `CategoriesPage` does. Adding
server-side paging would mean `DataTableOptions` constants, Dynamic LINQ column whitelists, and
a paging UI for lists that fit on one screen.

If a deployment's `user_access` grows past what one request should return, `GetTableAsync`
follows `ItemService` verbatim and is a contained addition to that one service — the guard
rails and DTOs do not change.

### Controllers

Three controllers extending `ApiControllerBase`, one route each:

| Route | Permissions |
|---|---|
| `api/user-access-types` | `useraccesstype.view\|create\|edit\|delete` |
| `api/user-access` | `useraccess.view\|create\|edit\|delete` |
| `api/system-menus` | `systemmenu.view\|create\|edit\|delete` |

Permission strings follow the `<module>.<action>` convention. As
`docs/CONVENTIONS.md` and the README state, these are issued by the identity server in the
token's `permissions` claim — they are not stored in this database and there is nothing to
seed. Until the identity server issues them, these endpoints return 403 regardless of what
`user_access` contains.

One additional read endpoint supports the user picker:

`GET api/user-access/available-users` — returns `DropDownDto` rows from
`vw_combined_user_informations`, labelled `"FirstName LastName (UserEmail)"`, excluding users
who already hold an active grant. Guarded by `useraccess.view`.

### Showing user names

`user_access` stores a bare `user_id` with no name. The User Access list joins
`vw_combined_user_informations` to display first name, last name, and email, reusing the join
already written in `UserAccessRepository.GetLoggedUserAsync`.

This couples the module to that view's shape. The coupling is accepted because the view is
already a hard dependency of authentication — if it changes, login breaks before this page does.

## Client structure

One route, `/system-configuration`, registered in `routes.config.tsx` and `router.tsx`. It
appears in the sidebar via a `system_menus` row, not a code change — see "The sidebar is data,
not code" below. One page with three tabs — Menus, User Access, Access Types — each tab a
`DataTable` plus a form dialog, following `features/categories/` file-for-file:

```
features/system-configuration/
  api.ts, queries.ts, schema.ts, types.ts
  pages/SystemConfigurationPage.tsx
  components/SystemMenuFormDialog.tsx, SystemMenuColumns.tsx
  components/UserAccessFormDialog.tsx, UserAccessColumns.tsx
  components/UserAccessTypeFormDialog.tsx, UserAccessTypeColumns.tsx
```

The active tab is held in the URL (`?tab=menus`) so a reload or a shared link returns to the
same tab.

Form specifics:

- **User Access** — user chosen from a searchable picker backed by `available-users`; access
  type from the `user-access-types` dropdown. `user_id` is never free-typed.
- **System Menus** — parent chosen from a dropdown of existing menus, excluding the row being
  edited (client-side mirror of the self-parent guard). `menu_icon` is a free-text Tabler icon
  name, matching what the sidebar renders today.
- **Access Types** — name and active flag.

409 responses surface as the message text in a toast. The server remains the authority on every
guard; client-side mirroring exists to make the common mistake unreachable, not to replace the
check.

## The sidebar is data, not code

`Sidebar.tsx` renders from `useMenus()` (`app/providers/MenuProvider`), which is fed by
`GET /api/user/menus` → `UserAccessRepository.GetUserMenusAsync`, a join of `user_access` and
`system_menus`. The sidebar is a projection of the two tables this module edits.

Two consequences:

1. **Reaching the page requires a `system_menus` row**, not a code change. No edit to
   `Sidebar.tsx` adds the entry. `db/seed/` gains one row per access type pointing at
   `/system-configuration`, and an administrator can otherwise navigate directly by URL.
2. **The module can hide itself.** Deleting the System Configuration menu row, or moving it
   under an access type the current user does not hold, removes the only navigational route
   back to the page. The guards above prevent lockout from *access*; they do not prevent a
   user from deleting the menu row that shows this page.

This is accepted rather than guarded: special-casing one `menu_path` would be a rule that
silently breaks the moment `init-project.mjs` rewrites the base path. The route remains
reachable by URL, so the recovery is navigation, not SQL. The UI states this next to the
delete action on the Menus tab.

## Testing

`docs/CONVENTIONS.md` describes no test project, and the solution currently contains four
projects with none for tests. The guard rails are exactly the logic where a regression is most
expensive — a broken guard locks an administrator out of the system — so this module adds:

`tests/CAS.SystemTemplate.Application.Tests/` (xUnit), added to the solution, covering every
guard listed above: each one asserted to throw `ConflictException` when violated and to permit
the operation otherwise, with `ICurrentUser` and `IUnitOfWork` faked. `Application` has no EF
reference, so these tests need no database — which is precisely the property the
`IQueryExecutor` convention exists to preserve.

Not covered by automated tests: the client UI and the controllers, which are verified manually
against the running app.

## Out of scope

- Any change to `Categories` or `Items`, or to the generator templates that reference them.
- Any schema change or migration. `db/seed/001_template_tables.sql` already creates all three
  tables; note it must be run against `core.agile.system.template`, where `audit_logs` and
  `system_settings` are currently absent. The one seed addition in scope is the
  `system_menus` row that puts this page in the sidebar — rows, not DDL.
- Issuing or managing permission strings, which belong to the identity server.
- `system_settings` and `audit_logs` CRUD. They are unrelated to navigation and access, and
  folding them in would make this a four-table module with no shared behaviour.

## Files

**Backend — 15 new, 0 edited.** 12 across the three feature folders (4 each: interface,
service, DTOs, validators), plus 3 controllers. No existing backend file changes:
`Application/DependencyInjection.cs` registers every `I*Service` in `Features/` by assembly
scan, and `CurrentApplicationDbContext` discovers configurations the same way, so neither
needs an edit.

**Client — 11 new, 2 edited.** The `features/system-configuration/` tree listed above, plus
edits to `router.tsx` and `routes.config.tsx`. `Sidebar.tsx` is **not** edited — see
"The sidebar is data, not code" below.

**Tests — 1 new project**, `tests/CAS.SystemTemplate.Application.Tests/`, with one test class
per service, added to `CAS.SystemTemplate.Web.sln`.

---

## Known, deliberately deferred (post-implementation)

Recorded during implementation review and triaged at the final whole-branch review. None
block use of the module; each says why it was left alone.

- **`user_access_types.access_type` has no unique index.** The uniqueness guard in
  `UserAccessTypeService` is application-level only, so two concurrent creates could both
  insert the same active name. Deferred because adding the index is a schema change, which
  this spec puts out of scope — the same reasoning that accepts the `MAX(id) + 1` race.
- **`UserAccessTypeService.GetAllAsync`/`GetByIdAsync` duplicate their projection.** The
  sibling `UserAccessService` and `SystemMenuService` both extracted a private
  `ProjectedQuery()`; this one did not. Worth unifying if a third call site appears.
- **`UserAccessService.CreateAsync` returns no success message**, delegating to
  `GetByIdAsync`, unlike the other two services which pass `"X created."`. Invisible to
  users — the client toasts its own text.
- **`CreatedBy = currentUser.UserId ?? 0`** attributes a grant to user 0 when there is no
  authenticated user. `UserAccess.CreatedBy` is a non-nullable `int`, so the audit
  interceptor's `"system"` string sentinel has no equivalent here; the endpoint requires
  `useraccess.create`, so an anonymous caller cannot reach it.
- **`UserAccessService.CreateAsync` builds its entity outside `ExecuteInTransactionAsync`.**
  That helper wraps the delegate in an EF execution strategy, which re-invokes it on a
  transient failure — a retry would call `AddAsync` twice on an already-tracked instance.
  Unreachable today because retries are not enabled on this context, but one configuration
  flag away from being real. Move the initializer inside the delegate when touching it.
- **`UserAccessService.UpdateAsync` can reactivate a grant without re-checking the
  one-active-grant rule** that `CreateAsync` enforces. Unreachable from this UI — no dialog
  exposes an `isActive` control, so `UpdateAsync` only ever echoes back the value it loaded.
  If a reactivation control is ever added, `UpdateAsync` must gain that check.
- **Parent-existence is checked in two forms** — `EnsureParentExistsAsync` on the create
  path, a dictionary lookup inside `EnsureNoCycleAsync` on the update path. Inherent to
  folding the two checks together; both throw the identical message.
- **An invalid `?tab=` value falls back silently.** A URL naming an unknown tab resolves to
  the first visible one rather than erroring.
- **`db/seed/003_system_configuration_menu.sql` targets `access_type = 'Administrator'`.**
  A database whose access type is named differently gets zero rows **and no error** — the
  filter is a `WHERE`, not a constraint. Check the rowcount rather than the exit code.
