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
malicious value is silently ignored rather than evaluated.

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

## Permissions are `<module>.<action>`; the same string appears in three places

`[HasPermission("category.view")]` on the controller action
(`src/CAS.SystemTemplate.Web.Server/Authorization/HasPermissionAttribute.cs`,
used in `Controllers/CategoriesController.cs` and `Controllers/ItemsController.cs`),
the client's `<Can permission="category.view">` gate, and the seeded `system_menus`
row's associated permission all use the exact same string. `HasPermission` throws
`ForbiddenException` when `ICurrentUser.HasPermission` returns false, which the
exception middleware turns into 403. If the three spellings drifted — say
`category.view` on the server and `categories.view` on the client — the UI element
would render (the client's own copy of the permission list would say it can) but every
call it makes would 403, which is a much harder bug to notice than an element that
simply does not render.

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
