# CAS System Template — Design

**Date:** 2026-09-03
**Status:** Approved for planning
**Target:** `C:\Source\New\CAS.SystemTemplate.Web`
**Reference:** `C:\Source\Repos\CAS.CommunityPantry.Web`

---

## 1. Purpose

New CAS systems are currently born by copying the most recent project and running a
`cleanup_and_rename.bat` that deletes the previous app's features. The Community Pantry
repo still carries traces of `AdminPortal`, `OpsPortal`, and `AssetMonitoring` from that
lineage. Each copy also inherits accumulated drift: duplicate UI libraries, a module
generator that emits paths the project no longer uses, and 300–750 line page components.

This template replaces that ritual with a purpose-built starting point: a clean-architecture
.NET 9 + React SPA skeleton containing only the reusable spine, plus a single command that
instantiates a named project from it.

**Success criteria**

1. `node tools/init-project.mjs CAS.Payroll.Web` produces a building, running solution with
   zero references to the template name or to any prior project.
2. `npm run create:module Invoice` scaffolds a working vertical slice across all four backend
   layers and the client, with no manual wiring beyond business logic.
3. A CRUD list page in a generated module is **≤ 100 LOC**. (Reference repo: 398–753.)
4. A developer cannot place data-access code in a controller without a compile error.

---

## 2. Decisions

| Question | Decision |
|---|---|
| Derivation | Clean rebuild from patterns — not copy-and-strip |
| Backend layering | Four projects: Domain / Application / Infrastructure / Web.Server |
| Application pattern | Service classes over Repository + Unit of Work |
| Auth and tenancy | Keep the full spine: external identity server JWT, super-application DB, AES-encrypted connection-string resolver |
| Client language | TypeScript |
| Client stack | shadcn/Radix + Tailwind, react-hook-form + yup, TanStack Query, zustand (UI state only) |
| Template contents | Reference CRUD feature + working module generators + cross-cutting infrastructure |
| Instantiation | One self-deleting Node rename script |
| Mapping | Mapster (`ProjectToType<T>()`) — assumption, not a prior instruction |
| Migrations | Idempotent SQL scripts are the deployment mechanism; EF migrations exist for local development only |

---

## 3. Solution structure

```
CAS.SystemTemplate.Web\
├─ CAS.SystemTemplate.Web.sln
├─ src\
│  ├─ CAS.SystemTemplate.Domain\
│  ├─ CAS.SystemTemplate.Application\
│  ├─ CAS.SystemTemplate.Infrastructure\
│  ├─ CAS.SystemTemplate.Web.Server\
│  └─ cas.systemtemplate.web.client\
├─ tools\
│  ├─ init-project.mjs
│  ├─ generate-module.mjs
│  ├─ remove-module.mjs
│  └─ templates\
├─ db\
│  └─ seed\
├─ docs\
│  ├─ ARCHITECTURE.md
│  ├─ CONVENTIONS.md
│  └─ ADDING-A-MODULE.md
└─ README.md
```

### Project reference graph

```
Domain          → (nothing)
Application     → Domain
Infrastructure  → Domain, Application
Web.Server      → Application, Infrastructure
```

The graph is the enforcement mechanism. `Domain` carries no package references, so a domain
entity cannot acquire an EF attribute. `Application` references no EF package, so a service
cannot open a `DbContext`. `Web.Server` references `Infrastructure` only to register DI in
`Program.cs`; controllers depend on `Application` interfaces.

---

## 4. Domain layer

```
Domain\
├─ Common\
│  ├─ BaseEntity.cs            int Id
│  └─ IAuditableEntity.cs      CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
├─ Entities\
│  ├─ SuperApplication\        LoginCredential, CoreSystem, CoreSystemAccess,
│  │                           DatabaseConnection, ApplicationSetting, UserType,
│  │                           ClientInformation
│  └─ CurrentApplication\      UserAccess, UserAccessType, SystemMenu, SystemSetting,
│                              AuditLog, Category, Item
└─ Enums\                      ItemStatus, and app-specific enums
```

Entities are persistence-ignorant POCOs. All mapping — table names, column names, keys,
relationships, view mappings — lives in `IEntityTypeConfiguration<T>` classes in Infrastructure.

---

## 5. Application layer

```
Application\
├─ Common\
│  ├─ Models\        ApiResponse<T>, ApiResponse, PagedResult<T>,
│  │                 DataTableRequest, DataTableResponse<T>, DropDownDto
│  ├─ Interfaces\    IUnitOfWork, IGenericRepository<T>, IQueryExecutor,
│  │                 IDataTableBuilder, ICurrentUser, IDateTimeProvider,
│  │                 IApplicationSettingsService
│  │                 (IEmailService / IFileService deferred to Plan 3)
│  ├─ Exceptions\    NotFoundException, ValidationException, ForbiddenException,
│  │                 ConflictException
│  └─ Extensions\    QueryableExtensions (ApplyDataTable)
├─ Features\
│  ├─ Categories\    Dtos\, Validators\, ICategoryService, CategoryService, Mapping\
│  ├─ Items\         Dtos\, Validators\, IItemService, ItemService, Mapping\
│  ├─ Authentication\
│  ├─ Menus\
│  └─ SystemSettings\
└─ DependencyInjection.cs      AddApplication()
```

Service implementations live here, not in Infrastructure, because they depend only on
interfaces. This is what makes them unit-testable without a database and what keeps the
Application layer free of EF.

### Contracts

```csharp
public interface IGenericRepository<T> where T : class
{
    Task<T?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    IQueryable<T> Query();                 // read-only; AsNoTracking applied
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}

public interface IUnitOfWork
{
    IGenericRepository<T> Repository<T>() where T : class;   // no per-entity class needed
    IUserAccessRepository UserAccess { get; }                // typed only where custom logic exists
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken ct = default);
}
```

`Repository<T>()` is the DRY lever: a new entity needs no repository class. A typed property is
added only when an entity needs queries that do not fit the generic surface.

`Query()` returns `IQueryable<T>` so read-heavy endpoints can project with Mapster's
`ProjectToType<TDto>()` and let the database do the work. `IQueryable` is `System.Linq`, not EF,
so exposing it does not leak the ORM into Application.

Three details settled while planning:

- **`IQueryExecutor`** materialises a query (`ToListAsync`, `CountAsync`, `FirstOrDefaultAsync`).
  Those are EF extension methods, which Application cannot reference, so the interface lives in
  Application and its implementation in Infrastructure.
- **`IUnitOfWork` is not `IAsyncDisposable`.** The DI container owns the scoped `DbContext`
  lifetime; a unit of work that disposes an injected context invites double-dispose. The
  reference repo did this and it is not carried forward.
- **DataTable sortable and searchable column names are server-supplied**, via a `DataTableOptions`
  value the service owns. Those names reach System.Linq.Dynamic.Core, so accepting them from the
  request would be an injection vector; an unrecognised `SortColumn` falls back to the default.

### Cross-cutting mechanisms

| Mechanism | Location | Replaces (source repo) |
|---|---|---|
| `ExceptionHandlingMiddleware` maps exception type to status + `ApiResponse` | Web.Server | ~45 lines of `try/catch` per controller |
| `ApiResponse<T>` as the single envelope | Application | three competing shapes: `ServiceResponse`, `{success, responseText}`, raw `Ok` |
| `AuditableEntityInterceptor` (EF `SaveChangesInterceptor`) | Infrastructure | manual `CreatedAt`/`UpdatedAt` in every create and update |
| `IDateTimeProvider` — `Now` in Asia/Manila, `UtcNow` | Application / Infrastructure | `DateTime.UtcNow.AddHours(8)` scattered through services |
| `ICurrentUser` — Id, Username, Permissions from JWT claims | Application / Web.Server | per-service claim parsing |
| `IUnitOfWork.Repository<T>()` | Application / Infrastructure | a hand-written repository class per entity |
| FluentValidation + auto-validating action filter | Application / Web.Server | ad-hoc `if (x is null) throw` guards |
| `IQueryable<T>.ApplyDataTable(request)` via System.Linq.Dynamic.Core | Application | server paging/sort/search re-implemented per module |
| Serilog + request logging | Web.Server | inconsistent or absent logging |
| `[HasPermission("item.create")]` authorization attribute | Web.Server | manual permission checks in action bodies |

### Error contract

| Exception | HTTP | Body |
|---|---|---|
| `NotFoundException` | 404 | `ApiResponse { isSuccess: false, message }` |
| `ValidationException` | 400 | `ApiResponse` + `errors: { field: [messages] }` |
| `ForbiddenException` | 403 | `ApiResponse { isSuccess: false, message }` |
| `ConflictException` | 409 | `ApiResponse { isSuccess: false, message }` |
| unhandled | 500 | generic message; full detail to Serilog with a correlation id |

Controllers contain no `try/catch`. This is a hard convention, checked in code review.

---

## 6. Infrastructure layer

```
Infrastructure\
├─ Persistence\
│  ├─ DbContexts\        SuperApplicationDbContext, CurrentApplicationDbContext
│  ├─ Configurations\    SuperApplication\, CurrentApplication\Tables\, CurrentApplication\Views\
│  ├─ Repositories\      GenericRepository<T>, UserAccessRepository
│  ├─ UnitOfWork\        UnitOfWork (lazy repository cache)
│  ├─ Interceptors\      AuditableEntityInterceptor
│  └─ Migrations\        local development only — see section 10

├─ Identity\             CurrentApplicationConnectionStringResolver, DbManagerCryptoService,
│                        CurrentUser
├─ Services\             EmailService, GraphService, FileService, ApplicationSettingsService,
│                        DateTimeProvider
└─ DependencyInjection.cs    AddInfrastructure(IConfiguration)
```

### Startup sequence

1. `ConnectionStrings:DefaultConnection` (appsettings or `ConnectionStrings__DefaultConnection`)
   is the single bootstrap secret and points at the super-application database.
2. `CurrentApplicationConnectionStringResolver` reads the row from `database_connections` whose
   `connection_name` matches the value configured for this system, and AES-decrypts it via
   `DbManagerCryptoService`. This runs before the DI container exists, so its dependencies are
   constructed by hand.
3. `CurrentApplicationDbContext` is registered against the decrypted string with
   `EnableRetryOnFailure()`.
4. Azure AD credentials for `GraphService` are read from `application_settings`, also AES-encrypted.

The connection name is a template token that `init-project.mjs` rewrites.

---

## 7. Web.Server layer

```
Web.Server\
├─ Controllers\      ApiControllerBase, CategoriesController, ItemsController,
│                    AuthenticationController, MenusController, SystemSettingsController
├─ Middleware\       ExceptionHandlingMiddleware, RequestLoggingMiddleware
├─ Authorization\    HasPermissionAttribute, PermissionAuthorizationHandler
├─ Filters\          ValidationFilter
├─ Extensions\       AddWebServer(), UseWebServerPipeline()
├─ Properties\       launchSettings.json
├─ appsettings.json, appsettings.Development.json
└─ Program.cs
```

`Program.cs` reduces to composition:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog(...);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddWebServer(builder.Configuration);

var app = builder.Build();
app.UseWebServerPipeline();
app.Run();
```

Each `Add*` extension lives beside the layer it configures, so a new service is registered in
the layer that owns it rather than in a growing list in `Program.cs`.

### Reference controller

```csharp
[ApiController]
[Route("api/categories")]
[Authorize]
public class CategoriesController(ICategoryService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<CategoryDto>>>> GetAll(CancellationToken ct)
        => Ok(await service.GetAllAsync(ct));

    [HttpPost]
    [HasPermission("category.create")]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> Create(CreateCategoryRequest request, CancellationToken ct)
        => Ok(await service.CreateAsync(request, ct));
}
```

No `try/catch`, no manual validation, no permission checks in the body.

---

## 8. Client

```
cas.systemtemplate.web.client\
├─ src\
│  ├─ app\
│  │  ├─ layouts\      AuthLayout, DashboardLayout (sidebar, header, breadcrumbs)
│  │  ├─ providers\    QueryProvider, ThemeProvider, AuthProvider, MenuProvider,
│  │  │                SettingsProvider, AppProviders (composed root)
│  │  ├─ routes\       router.tsx, routes.config.tsx, authGuard, guestGuard, permissionGuard
│  │  └─ App.tsx
│  ├─ features\<name>\
│  │  ├─ api\          <name>.api.ts, <name>.queries.ts
│  │  ├─ components\   <Name>Table.tsx, <Name>FormDialog.tsx
│  │  ├─ schemas\      <name>.schema.ts
│  │  ├─ types\        <name>.types.ts
│  │  └─ pages\        <Name>Page.tsx
│  ├─ shared\
│  │  ├─ api\          httpClient.ts, crudFactory.ts, queryFactory.ts, types.ts
│  │  ├─ components\ui\        shadcn primitives
│  │  ├─ components\common\    DataTable, FormDialog, ConfirmDialog, PageHeader,
│  │  │                        RHF field wrappers (TextField, SelectField, DateField)
│  │  ├─ hooks\        usePermission, useDebounce, useDataTable, useDisclosure
│  │  ├─ lib\          cn, date, format, storage
│  │  ├─ config\       api.config.ts, menu.config.ts, theme.config.ts
│  │  └─ types\        api.types.ts (generated + hand-written)
│  └─ main.tsx
├─ tsconfig.json        paths: @app/* @features/* @shared/*
├─ vite.config.ts       aliases, /api proxy, base path token
└─ package.json
```

### Client DRY mechanisms

| Mechanism | Replaces |
|---|---|
| `createCrudApi<TDto, TCreate, TUpdate>('categories')` | the ~35-line hand-written `*.api.js` per feature |
| `createCrudQueries(key, api)` — typed TanStack hooks with invalidation pre-wired | repeated `useQuery`/`useMutation` and manual cache busting |
| `<DataTable>` bound to the server `DataTableRequest` contract | 300-line inline tables and client-side paging that misreports totals |
| `<FormDialog>` + RHF field wrappers + yup resolver | per-page dialog, submit, toast, and reset code |
| `usePermission()` / `<Can permission="...">` | mirrors `[HasPermission]` so the two sides cannot drift |
| Response interceptor unwrapping `ApiResponse<T>` | every caller reaching into `res.data.data` |
| `npm run gen:api-types` (openapi-typescript against the .NET swagger) | hand-maintained DTO types |

A generated list page is **≤ 100 LOC** and reads as composition:

```tsx
export default function CategoriesPage() {
  const table = useDataTable({ defaultSort: "name" });
  const { data, isLoading } = useCategories(table.request);
  const dialog = useDisclosure<CategoryDto>();

  return (
    <>
      <PageHeader title="Categories" action={<Button onClick={() => dialog.open()}>New</Button>} />
      <DataTable columns={columns(dialog.open)} data={data} isLoading={isLoading} {...table} />
      <CategoryFormDialog {...dialog} />
    </>
  );
}
```

### Auth flow

Unchanged from the reference repo: the external identity server issues the JWT, the client
stores it, `httpClient` attaches it, guards read permissions from the token, and the sidebar is
built from server-provided menus filtered by those permissions. The client never mints tokens.

### Dependency baseline

Included: react, react-dom, react-router-dom, @tanstack/react-query, @tanstack/react-table,
react-hook-form, @hookform/resolvers, yup, axios, zustand, tailwindcss, radix primitives,
class-variance-authority, clsx, tailwind-merge, lucide-react, date-fns, sonner, recharts.

Excluded from the baseline, installed per project on demand: MUI and emotion, styled-components,
Formik, react-query v3, jotai, CKEditor, EditorJS, Quill, FullCalendar, Leaflet, webcam and QR
readers, jsPDF, ExcelJS, docx, firebase, auth0, socket.io-client.

---

## 9. Reference module

Two entities, chosen to cover what every real module does:

- **Categories** — plain CRUD, soft delete via `IsActive`, plus a `/dropdown` endpoint.
- **Items** — CRUD with a foreign key to Category, a status enum, and a server-side DataTable
  endpoint with paging, sorting, and search.

Between them they exercise every mechanism above: generic repository, transaction, validator,
permission attribute, DataTable extension, projection, dropdown, FK select field, and the
table/dialog/form composition on the client. They are the copy source for hand-written modules
and the fixture the generator is verified against.

---

## 10. Tooling

### `tools/init-project.mjs`

`node tools/init-project.mjs CAS.Payroll.Web` performs, in one pass:

1. Rename solution, project folders, `.csproj`, and `.sln` entries.
2. Rewrite namespaces and `using` statements across `.cs` files.
3. Rewrite the client folder name, `package.json` name, Vite `base` path, and PWA manifest.
4. Rewrite the `database_connections.connection_name` token and `launchSettings.json` ports.
5. Update `README.md` title.
6. Delete itself and the `docs/superpowers/specs` folder.

It is a plain Node script — no install step, runs from PowerShell or bash, and is readable by
anyone who needs to know what it touched.

### `tools/generate-module.mjs`

`npm run create:module Invoice` emits both sides from `tools/templates/`:

**Backend** — Domain entity, EF configuration, DTOs (`InvoiceDto`, `CreateInvoiceRequest`,
`UpdateInvoiceRequest`), validators, `IInvoiceService` + `InvoiceService`, `InvoicesController`,
and the DI registration line.

**Client** — the full `features/invoices/` folder (api, queries, components, schema, types, page)
plus the route entry and menu constant.

The templates live beside the generator and are the same files the reference module is built
from, so the generator cannot drift from the architecture — the failure mode that left the
reference repo emitting `src/pages/dashboard` paths that no longer existed.

`npm run delete:module Invoice` reverses it, listing every file before removing anything.

### `db/seed/`

Idempotent SQL for the template tables — `user_access`, `user_access_types`, `system_menus`,
`system_settings`, `audit_logs`, and the reference `categories` / `items` — written as
`IF NOT EXISTS` inserts so it can be re-run against an existing client database.

SQL scripts, not EF migrations, are the deployment mechanism, because client databases are
provisioned ahead of the application and are not owned by it. EF migrations remain enabled in
Infrastructure so a developer can iterate against a local database, but a migration is never the
artifact handed to a client — the equivalent SQL script is.

### Permission naming

`[HasPermission("<module>.<action>")]`, lowercase, singular module name, actions limited to
`view`, `create`, `edit`, `delete`, plus module-specific verbs where a real one exists
(`invoice.approve`). The same strings are the values `usePermission()` and `<Can>` check on the
client, and the rows seeded into `user_access`. One vocabulary, three consumers.

---

## 11. Out of scope

| Excluded | Reason |
|---|---|
| Socket.IO realtime and the sidecar `socket\` server | only some systems need it; it adds a second runtime to every project |
| PWA / service worker | configured but disabled; one flag enables it |
| Test scaffolding (xUnit, Vitest) | not selected; the four-project boundary is what makes it easy to add later |
| Heavy editors, calendar, maps, camera, PDF/Excel export | per-project installs, not baseline weight |
| CI/CD pipelines | deployment differs per client environment |

---

## 12. Risks

| Risk | Mitigation |
|---|---|
| TypeScript slows the team initially | `gen:api-types` gives immediate payoff; generated modules are already typed, so most work is filling bodies |
| Four projects feel heavy for a small system | `Program.cs` and the generator hide the ceremony; a developer adding a module touches four files they did not have to create |
| Mapster is a new dependency | isolated in `Mapping\` per feature; a hand-written projection can replace it per-entity without touching callers |
| The generator drifts again | its templates *are* the reference module's files; a change to the pattern is a change to the templates |
| Ported shared components need TS annotations | components are re-authored as needed rather than bulk-ported, per the clean-rebuild decision |

---

## 13. Open assumptions

1. **Mapster** is the mapping library. Chosen, not instructed — replaceable.
2. The identity server authority stays `https://system.onecoredevit.com/cas/services/identity_server`
   with audience `CoreAgileSystem`; both become `init-project` tokens.
3. Target framework is **.NET 9**, matching the reference repo.
4. The template's own connection name is `System_Template` and must be rewritten at init.
5. Timezone is **Asia/Manila**, centralized in `IDateTimeProvider`.
