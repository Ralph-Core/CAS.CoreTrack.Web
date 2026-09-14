# Conventions

These are the rules this template's code follows, taken from the `Categories` and
`Items` reference modules in `src/CAS.SystemTemplate.Application/Features/`. A later
plan's code generator is written against this document — the rules stated here become
the rules every generated module follows. Each rule is stated with the reason it
exists, because a rule without its reason is the first thing the next developer
discards when it becomes inconvenient.

## Controllers contain no `try`/`catch`

`ExceptionHandlingMiddleware` (`src/CAS.SystemTemplate.Web.Server/Middleware/ExceptionHandlingMiddleware.cs`)
is the single place an exception is turned into an HTTP status and an `ApiResponse`
envelope. If a controller caught its own exceptions it would either duplicate that
mapping or produce a response shaped differently from every other endpoint. Throw
`NotFoundException`, `ValidationException`, `ForbiddenException`, or `ConflictException`
from `Application` and let the middleware do the rest; anything else falls through to
the generic 500 branch, which logs the full exception (with stack trace) and returns
only a trace-id reference to the caller — never the exception's own message.

## Services return `ApiResponse` / `ApiResponse<T>`; controllers never build envelopes

Every method on `ICategoryService` / `IItemService` returns `ApiResponse` or
`ApiResponse<T>` (see `Common/Models/ApiResponse.cs`), built with `ApiResponses.Ok(...)`.
Controller actions just `return Ok(await service.XAsync(...))`. If controllers built
their own envelopes, two endpoints could disagree on the shape of "success", and the
client's shared response-unwrapping code would need per-endpoint special cases.

## `Application` never references Entity Framework; materialise via `IQueryExecutor`

`Application` has a project reference to `Domain` only — no EF Core package reference.
Services build `IQueryable<T>` against `IGenericRepository<T>.Query()` and pass it to
`IQueryExecutor.ToListAsync` / `CountAsync` / `FirstOrDefaultAsync`
(`Common/Interfaces/IQueryExecutor.cs`) to run it. This is what keeps `Application`
swappable in principle and, more immediately, what keeps a later "Application" test
project free of a database dependency: the interface can be faked without EF ever
being referenced from that layer.

## Timestamps come from `IDateTimeProvider`; audit fields are stamped by the interceptor

`IDateTimeProvider.Now` (`Common/Interfaces/IDateTimeProvider.cs`) returns Asia/Manila
wall-clock time — every timestamp a user reads must come from here, never from
`DateTime.Now` or `DateTime.UtcNow` called directly, so all of them agree on the same
clock and the same timezone. `CreatedAt`/`CreatedBy`/`UpdatedAt`/`UpdatedBy` are never
assigned by a service — `AuditableEntityInterceptor`
(`src/CAS.SystemTemplate.Infrastructure/Persistence/Interceptors/AuditableEntityInterceptor.cs`)
stamps every tracked `IAuditableEntity` in `SavingChanges`/`SavingChangesAsync`. Look at
`CategoryService.CreateAsync`: it never sets `CreatedAt`, yet the row it returns has one.
If a service stamped these fields itself, an update path that forgets to touch
`UpdatedAt` would silently keep a stale value — the interceptor makes that omission
impossible because it runs on every save, not on every code path a developer remembered
to write.

## A new entity gets no repository class — use `unitOfWork.Repository<T>()`

`IUnitOfWork.Repository<T>()` (`Common/Interfaces/IUnitOfWork.cs`) returns a generic
`IGenericRepository<T>` backed by `GenericRepository<T>`
(`src/CAS.SystemTemplate.Infrastructure/Persistence/Repositories/GenericRepository.cs`),
with `GetByIdAsync`, `GetAllAsync`, `FindAsync`, `ExistsAsync`, `Query()`, `AddAsync`,
`Update`, `Remove`. Both `CategoryService` and `ItemService` use only this surface for
`Category` and `Item` — neither has a dedicated repository class. Writing a new
`IFooRepository`/`FooRepository` pair for every entity is exactly the kind of
boilerplate a template exists to eliminate, and it multiplies the number of places a
future bug can hide. Add a typed repository — the way `IUserAccessRepository` /
`UserAccessRepository` exists for the menu-tree and permission queries a generic
`IQueryable<T>` cannot express in one round trip — only when the generic surface
genuinely cannot express the query, and say why in a comment at the point you add it.

## `IUnitOfWork` is not `IAsyncDisposable`

`IUnitOfWork` (`Common/Interfaces/IUnitOfWork.cs`) has no `Dispose`/`DisposeAsync`
member, and `UnitOfWork`
(`src/CAS.SystemTemplate.Infrastructure/Persistence/UnitOfWork/UnitOfWork.cs`) does not
implement one either. The scoped `CurrentApplicationDbContext` it wraps is owned by the
DI container, registered with `AddDbContext` in
`src/CAS.SystemTemplate.Infrastructure/DependencyInjection.cs`, and the container
disposes it at the end of the request scope. If `UnitOfWork` also disposed the context
it was constructor-injected with, a second consumer resolved in the same scope — or the
container's own end-of-scope disposal — would dispose it a second time. Do not add
`IDisposable`/`IAsyncDisposable` to `IUnitOfWork`; let the container own that lifetime
exclusively.

## DataTable sortable and searchable column names live in the service's `DataTableOptions`, never in the request

`DataTableRequest` (`Common/Models/DataTable.cs`) is client-supplied and every value on
it is untrusted; `DataTableOptions.SortableColumns`/`SearchableColumns` is server-owned
and defined once per service — see `ItemService.TableOptions`
(`Features/Items/ItemService.cs`). `QueryableExtensions.ApplySort`/`ApplySearch`
(`Common/Extensions/QueryableExtensions.cs`) build `System.Linq.Dynamic.Core`
expressions from these column names. If a column name reached Dynamic LINQ straight
from the request body, a client could supply an arbitrary expression
(`"Name.Substring(0,1) + \"x\""`, or worse) instead of a column — `ApplySort` guards
against this by falling back to `DefaultSortColumn` whenever the requested
`SortColumn` is not in the server's own `SortableColumns` list, so an unrecognised or
malicious value is silently ignored rather than evaluated. Note which string it then
passes on: `ApplySort` hands Dynamic LINQ the *matched entry from `SortableColumns`*,
not the request's own text, so even a value that matches case-insensitively contributes
no client-authored bytes to the parsed expression.

## `DataTableOptions.SearchableColumns` may name string columns only

`ApplySearch` (`Common/Extensions/QueryableExtensions.cs`) emits
`{col} != null and {col}.Contains(@0)` for each searchable column, deliberately without
a `.ToString()` call, because EF Core can throw at query-translation time — not at
compile time — when a conversion call is added ahead of `.Contains` on a non-string
member. `SortableColumns` has no such restriction, because `OrderBy` translates
non-string members without trouble; only `SearchableColumns` is limited to string
columns. Putting a numeric or enum column (a price, a status) in `SearchableColumns`
compiles cleanly and then fails the first time a caller actually searches — always
verify a searchable column's CLR type is `string` before adding it.

## Permissions are `<module>.<action>`; the same string appears in two places

`[HasPermission("category.view")]` on the controller action
(`src/CAS.SystemTemplate.Web.Server/Authorization/HasPermissionAttribute.cs`,
used in `Controllers/CategoriesController.cs` and `Controllers/ItemsController.cs`) and
the client's `<Can permission="category.view">` gate use the exact same string — those
two, and nowhere else. `HasPermission` throws `ForbiddenException` when
`ICurrentUser.HasPermission` returns false, which the exception middleware turns into
403. If the two spellings drifted — say `category.view` on the server and
`categories.view` on the client — the UI element would render (the client's own copy of
the permission list would say it can) but every call it makes would 403, which is a much
harder bug to notice than an element that simply does not render.

Permissions live in **this** application's database (the `System_Template` connection),
not in the token. Two tables hold them: `permissions` lists every string this
application recognises, and `user_access_type_permissions` grants a permission to a role
(`user_access_types`). A user inherits grants through the `user_access` row that already
assigns their role, so `user_access` now decides both the sidebar **and** API
authorization.

`src/CAS.SystemTemplate.Infrastructure/Identity/CurrentUser.cs` resolves that join once
per request and caches it for the scope. The token is still required — it proves *who*
the caller is via `user_id` — but it no longer says what they may do. The practical
benefit: granting a permission takes effect on the user's next request, with no need for
the identity server to reissue anything. Adding a new permission string is a row in
`permissions` plus a grant, both in `db/seed/004_permissions.sql`;
see the README's "Where permission strings come from" section. Searching this
repository for a seeded permission row is the wrong search: there is nothing to find.

## Create and update return the DTO by re-reading through the projection only when it carries a joined field

`ItemService.CreateAsync`/`UpdateAsync` return `await ReadAsync(id, ct)`, a second
round trip through `ProjectToType<ItemDto>()`; `CategoryService.CreateAsync`/`UpdateAsync`
return `category.Adapt<CategoryDto>()` from the tracked entity, with no extra query.
The difference is not style. `ItemDto` carries `CategoryName`, which lives on the joined
`categories` row, and `Adapt` can only copy what the tracked `Item` already holds — the
navigation property was never loaded, so `Adapt` would return an item whose
`categoryName` is null on every create and update. `CategoryDto` carries nothing from
another table, so the re-read would buy nothing but a second query. Rule: **re-read
through the projection when the DTO carries a field from a joined table; `Adapt` the
tracked entity otherwise.**

## List endpoints return every row; dropdown endpoints return active rows only

`CategoryService.GetAllAsync` has no `IsActive` filter and
`CategoryService.GetDropDownAsync` has `.Where(c => c.IsActive)`; `ItemService`'s table
query is likewise unfiltered. This is deliberate on both sides. A list (or DataTable)
endpoint feeds an admin screen, and an administrator who cannot see a soft-deleted row
cannot reactivate it — the row would be invisible and permanent. A dropdown feeds a
picker for a record being created *now*, and offering a deactivated parent there produces
a new record pointing at something the organisation has retired. Rule: **list endpoints
return all rows including deactivated ones; dropdown endpoints return active rows only.**

## Soft delete deactivates, and uniqueness is scoped to active rows

`DeleteAsync` on both reference services sets `IsActive = false` and issues no `DELETE`
— rows are referenced by other tables and by history, so removing one rewrites the past.
The consequence is that a deactivated row keeps its name, which is why every uniqueness
guard and every unique index must be scoped to active rows as well:
`CategoryService.CreateAsync`/`UpdateAsync` check
`c.Name == request.Name && c.IsActive`, and `UX_categories_name` is created
`WHERE is_active = 1` in both `db/seed/002_reference_module.sql` and
`CategoryConfiguration.cs` (`.HasFilter("[is_active] = 1")`). Scope only one of the two
and the halves disagree: an unfiltered index turns a re-created name into a 500 from
SQL Server, and an unfiltered guard turns it into a 409 for a category the user cannot
see. Rule: **deactivate with `IsActive = false`; scope uniqueness guards *and* unique
indexes to active rows so a deactivated name can be reused.** Do not "reactivate the
existing row" instead — resurrecting a soft-deleted record with new field values hides
the history the soft delete existed to keep.

## A create or update naming a missing or inactive foreign key answers 409, not 400

`ItemService.EnsureCategoryExistsAsync` throws `ConflictException` — 409 — when
`categoryId` matches no active `categories` row, and the FluentValidation rules in
`ItemValidators.cs` never touch it. The split is by *what went wrong*, not by
convenience: FluentValidation owns malformed input (a missing name, a negative price)
and answers 400, because the request itself is unusable. A well-formed request naming a
category that does not exist or has been deactivated is a conflict with the current
state of the referenced set — the same request would have succeeded yesterday and may
succeed again tomorrow — which is what 409 means. Rule: **referential guards throw
`ConflictException`; validators never query the database.**

## `SystemSetting` and `AuditLog` ship unwired — nothing writes to `audit_logs`

`SystemSetting` and `AuditLog` have entities
(`src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/`), configurations,
`DbSet`s on `CurrentApplicationDbContext`, and tables in
`db/seed/001_template_tables.sql`. They ship so that a module needing per-tenant settings
or an audit trail does not re-derive the shape of either. **Nothing in this template
reads or writes them.** In particular `audit_logs` is empty and stays empty:
`AuditableEntityInterceptor` stamps the `created_at`/`created_by`/`updated_at`/`updated_by`
columns on each row, which is a different thing entirely from an audit trail, and no code
anywhere inserts an `AuditLog`. Do not assume auditing is happening because the table
exists — if a module needs an audit trail, it must write one.

## Table and column names are snake_case and set only in `IEntityTypeConfiguration<T>`

Every table, e.g. `builder.ToTable("categories")`, and every column, e.g.
`builder.Property(e => e.Name).HasColumnName("name")`
(`src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/CategoryConfiguration.cs`,
`ItemConfiguration.cs`), is named in its own `IEntityTypeConfiguration<T>` class, never
inferred from the C# property name and never overridden with a `[Column]` /
`[Table]` data annotation on the entity itself. Entities in
`src/CAS.SystemTemplate.Domain/Entities/` stay Pascal-case C# with zero persistence
attributes, so `Domain` keeps its zero-package-reference rule (no
`Microsoft.EntityFrameworkCore` attribute types leaking into it) and every mapping
decision lives in exactly one file per entity, in `Infrastructure`, where a schema
review can find all of it at once.

## Migrations are design-time only, and go through `CurrentApplicationDbContextFactory`

`db/seed/001_template_tables.sql` and `002_reference_module.sql` are the source of truth
for the deployed schema. EF Core migrations exist for local development only, and they
cannot use the app's own startup path: `AddInfrastructure` resolves the
CurrentApplication connection string out of the super application's `database_connections`
table before the host is built, so every `dotnet ef` command would otherwise need a
reachable super application database and a decryptable key row just to scaffold a file.
`CurrentApplicationDbContextFactory`
(`src/CAS.SystemTemplate.Infrastructure/Persistence/DbContexts/CurrentApplicationDbContextFactory.cs`)
is an `IDesignTimeDbContextFactory<CurrentApplicationDbContext>` that reads a plain
connection string from the `CAS_DESIGN_TIME_CONNECTION` environment variable and throws a
message naming that variable when it is absent. It is used by tooling only — runtime
startup is untouched and still fails fast without its database.

```powershell
$env:CAS_DESIGN_TIME_CONNECTION = "Server=...;Database=...;TrustServerCertificate=True"
dotnet ef migrations add <Name> `
  --project src/CAS.SystemTemplate.Infrastructure `
  --startup-project src/CAS.SystemTemplate.Infrastructure `
  --context CurrentApplicationDbContext
```

`--context` is required because this assembly holds two `DbContext`s.

## `user_access` is not an API gate — known enforcement gap

`user_access` is read in two places: `UserAccessRepository.GetLoggedUserAsync` (for
`verify_token` and the menu endpoints) and `CurrentUser.Permissions`, which joins it to
`user_access_type_permissions` to decide authorization for every `[HasPermission]`
endpoint.

Because that join runs per request, setting `user_access.is_active = 0` — the natural
offboarding action — **does** now revoke API access on the user's next call, without
waiting for their token to expire. Deactivating a grant row or a permission row has the
same immediate effect. This was not true when permissions came from the token. Note that
the `is_active` and `is_lock_out` flags on
`vw_combined_user_informations`: they are mapped into the model but are not part of any
authorization decision.

If a system built from this template needs local revocation to take effect immediately,
that is a deliberate addition, not a configuration change: an authorization handler or
global filter that resolves the caller's `user_access` row once per request (caching it in
`HttpContext.Items`) and runs before `PermissionFilter`. It costs one database round-trip
per request, which is why the template does not impose it on every project by default.

This is one of several known, unfixed findings. `docs/SECURITY-NOTES.md` records them
all, with what each one actually exposes and why it was left alone — read it before
putting a system built from this template into production.

## Generated modules

`node tools/generate-module.mjs <Entity>` is the default way to add a module — not a
convenience alongside hand-copying `Categories`/`Items`, but the intended path. It
writes files derived from `tools/templates/`, which is the source of truth for a
module's shape: every rule stated in this document, on both the backend and the
client, is encoded there as a template, not just as prose here.

That has a direct consequence for anyone changing a convention rather than following
one. **A change to a convention means changing the templates too**, and
`npm run verify:templates` (`tools/verify-templates.mjs`) is what catches the
omission: it generates a probe module from the current templates, in both shapes,
and builds and type-checks it against today's shared machinery. Change
`createCrudApi`'s signature, rename `IQueryExecutor`, or add a rule to this document
without touching the matching template, and this is the check that fails — loudly,
before a real project generates a module from a template that quietly no longer
matches what this file says. See `docs/ADDING-A-MODULE.md` for the full walkthrough.

The templates deliberately generate only `Name`, `Description`, and `IsActive`. A
generator that guessed at an entity's real fields would produce code the developer
has to delete rather than code the developer keeps — there is no reasonable
inference from an entity name like `Invoice` to the fields it actually needs.
`docs/ADDING-A-MODULE.md`'s "Adding a field" section states the order additional
fields are added in by hand, and why that order.

## Client conventions

These rules govern `src/cas.systemtemplate.web.client/`, taken from the `categories`
and `items` reference modules in `src/features/`. As with the backend rules above, a
later plan's code generator is written against this section — the rules stated here
become the rules every generated client module follows.

### Features reach the API only through `createCrudApi` + `createCrudQueries`

`createCrudApi` (`src/shared/api/crudFactory.ts`) turns one resource name into a typed
`getAll`/`getById`/`getDropDown`/`getTable`/`create`/`update`/`remove` surface;
`createCrudQueries` (`src/shared/api/queryFactory.ts`) wraps that surface in TanStack
Query hooks whose mutations already invalidate the resource's whole key space on
success. A feature's `api.ts` and `queries.ts` are each one function call — see
`src/features/categories/api.ts` and `queries.ts`. A hand-written `axios` call in a
feature bypasses that invalidation wiring: a create would resolve successfully but
leave the on-screen list stale, because nothing told TanStack Query the cached list
query is now out of date.

### No component reads `res.data.data`

`request<T>` (`src/shared/api/httpClient.ts`) is the single interceptor that unwraps
the server's `ApiResponse<T>` envelope and returns `T` — callers get the payload
directly, never the envelope. A component or hook that unwraps a second time (`res.data
.data`, or checking `.isSuccess` itself) has coupled itself to the envelope's shape;
if that shape changes, every place that duplicated the unwrapping needs to change with
it, instead of the one interceptor.

### A list page is composition, not logic

`CategoriesPage.tsx` and `ItemsPage.tsx` are each `PageHeader` + `DataTable` + a form
dialog + `ConfirmDialog`, wired together with a couple of `useState`/`useDisclosure`
calls — nothing else. Both are held to a target of **100 lines or fewer**
(`wc -l src/features/categories/pages/CategoriesPage.tsx` /
`.../items/pages/ItemsPage.tsx`). Logic that would push a page past that — a derived
filter, a multi-step confirmation, anything beyond wiring — belongs in the feature's
`components/` or a hook, not inline in the page. A page that accretes logic stops being
the thing a developer can read top-to-bottom to understand what the screen does.

### Permission strings are duplicated deliberately

`[HasPermission("category.view")]` on the server and `<Can permission="category.view">`
/ `PermissionGuard` on the client spell the identical string, in exactly two places —
see this file's backend section, "Permissions are `<module>.<action>`". They must never
drift: `<Can>` decides whether an element renders using the permission list the server
sent in the `verify_token` payload, and the server decides whether the call it makes
succeeds by resolving the same strings from its tables. If the two spellings disagree, the UI element still renders
(the client's check passes) but every call it makes 403s — a far harder bug to notice
than an element that simply never appears, because nothing on screen suggests the
button is wired to a permission at all.

### Server-side tables pass `sortKeyFor`

`ItemsPage.tsx` passes `<DataTable sortKeyFor={(columnId) => ITEM_SORT_KEYS[columnId]}
.../>`, mapping each table column id to the server's `SortableColumns` entry
(`ITEM_SORT_KEYS` in `src/features/items/components/columns.tsx`). A column absent from
that map is unsortable by design: `QueryableExtensions.ApplySort` on the server rejects
any `sortColumn` not in its own `SortableColumns` list and falls back to
`DefaultSortColumn` silently (see this file's "DataTable sortable and searchable column
names" rule) — so a client that let a user click a column not in the map would produce
a sort request that quietly does nothing, with no error to explain why. `CategoriesPage`
skips `sortKeyFor` because it fetches the full list client-side and never sends a sort
request to the server at all.

### Client validation mirrors the server's validators and is never trusted

`categorySchema` / `itemSchema` (`src/features/*/schema.ts`) are `yup` schemas that
restate the same rules as `CreateCategoryRequestValidator` /
`CreateItemRequestValidator` on the server — same required fields, same length limits,
same numeric bounds. The server validates every request regardless of what the client
checked; `yup` exists only to give a user immediate feedback without a round trip. When
the server rejects a request anyway (a 400 with field-keyed errors, or a race the
client-side check could not see), both dialogs hand the error to `applyServerErrors`
(`src/shared/lib/applyServerErrors.ts`), which maps each server error back onto the
matching form field via `form.setError` and toasts anything that does not map to a
field the form has. That helper is shared rather than copied per feature for the same
reason `FormDialog` is: it is the single place the PascalCase-to-camelCase bridge and
the unmapped-key fallback are decided, so a new module cannot get either subtly wrong
by re-deriving them. A dialog's whole error path is one call plus a fallback toast.
Never treat a passing client-side schema as a reason to skip handling that 400 path.

### The soft-delete indicator is part of a module, not a decoration

Both reference modules' `columns.tsx` carry an `isActive` Active/Inactive badge, and
both `ConfirmDialog`s say the row will be *deactivated and hidden from pickers* rather
than that it disappears. This follows directly from the backend rules above: soft delete
sets `IsActive = false` and list endpoints return every row, so after a "delete" the row
is still there. Without the badge the operation looks like a no-op and the user clicks
it again; with confirm copy promising the row will vanish, the UI is simply lying about
what the server does. Rule: **a module whose entity has `IsActive` shows it in the table
and says "deactivate" in the confirmation.**

### Mocks are development-only

`src/main.tsx`'s `enableMocking` starts the MSW worker only when `import.meta.env.DEV
&& import.meta.env.VITE_ENABLE_MOCKS === "true"`. `import.meta.env.DEV` is `false` in a
production build regardless of what `VITE_ENABLE_MOCKS` is set to, so a production
build cannot ship a fake API even if that env var leaks into it. The mocked run is
useful for developing UI in isolation, but it verifies composition and wiring only —
never the real contract; only `docs/RUNTIME-ACCEPTANCE.md`'s "Client" section, run
against the real .NET API, verifies the contract itself.

`VITE_MOCK_ROLE=readonly` swaps the seeded fixture token for one carrying
`category.view` only, so `<Can>`'s fallback and `PermissionGuard`'s message branch
actually render under mocks; see the client README's "Mock permission roles".

**Where the mocks are more permissive than the server.** `src/mocks/handlers.ts` gets
every *shape* right — the `ApiResponse` envelope, the `DataTableResponse` counts, the
field-keyed 400 — but three error branches the server does enforce are unreachable
under it, so a mocked run cannot prove the client handles them:

- **Category update does not check for a duplicate name.** `CategoryService.UpdateAsync`
  409s when another *active* row already has the name; the mock accepts it.
- **Item update does not require an active category.** `ItemService.UpdateAsync` runs
  `EnsureCategoryExistsAsync` on update as well as create and 409s; the mock's `PUT
  /api/items/:id` looks the category up without an `IsActive` filter and never rejects.
- **Category delete never 404s.** The mock maps over its array, so deleting an id that
  does not exist succeeds silently; the server throws `NotFoundException`.

The create paths for both resources *do* mock their 409s, so the conflict shape itself
is exercised. Do not read the gaps above as "the mocks are wrong" — read them as the
reason `RUNTIME-ACCEPTANCE.md`'s client section exists, and do not assume mock parity is
total when adding a branch that depends on one of them.
