# Architecture

## Reference graph

```
Domain            --> (nothing)
Application       --> Domain
Infrastructure     --> Domain, Application
Web.Server         --> Application, Infrastructure
```

`CAS.CoreTrack.Domain` has zero project references and zero package references.
It holds entities (`Entities/`), the `IAuditableRecord` marker
(`Common/IAuditableRecord.cs`; INT `CreatedBy`/`UpdatedBy`), and enums (`Enums/`) — plain C#, nothing that
depends on how it is persisted or served. This is enforced, not incidental: a
`[Column]`/`[Table]` attribute or an EF Core package reference here would mean
persistence concerns had leaked into the one project every other project depends on.

`CAS.CoreTrack.Application` references `Domain` only. It holds the feature
services (`Features/SystemMenus/`, `Features/UserAccesses/`, `Features/UserAccessTypes/`, `Features/Authentication/`), the
cross-cutting contracts every service is written against (`Common/Interfaces/`), and
the shared response/paging models (`Common/Models/`). It has no Entity Framework
package reference — see `docs/CONVENTIONS.md` for why, and how services materialise
queries through `IQueryExecutor` instead.

`CAS.CoreTrack.Infrastructure` references `Domain` and `Application`. It provides
the concrete implementations of every interface `Application` declares: EF Core
`DbContext`s and `IEntityTypeConfiguration<T>` mappings (`Persistence/`), the generic
repository and unit of work (`Persistence/Repositories/`, `Persistence/UnitOfWork/`),
the audit interceptor (`Persistence/Interceptors/`), the dynamic-LINQ DataTable builder
(`Persistence/DataTableBuilder.cs`), and identity/crypto services
(`Identity/`). `DependencyInjection.cs` wires all of it into `IServiceCollection` via
`AddInfrastructure`.

`CAS.CoreTrack.Web.Server` references `Application` and `Infrastructure`. It is
the ASP.NET Core host: controllers (`Controllers/`), the exception middleware
(`Middleware/`), the permission attribute and validation filter
(`Authorization/`, `Filters/`), and the two composition extensions
(`Extensions/ServiceCollectionExtensions.cs`, `Extensions/ApplicationBuilderExtensions.cs`)
that `Program.cs` calls.

## Startup sequence

`Program.cs` does three things before building the host, in this order:

```csharp
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddWebServer(builder.Configuration, builder.Environment);
```

`AddApplication` (`Application/DependencyInjection.cs`) registers the feature services
and FluentValidation validators — no configuration needed, nothing it does can fail at
this point.

`AddInfrastructure` (`Infrastructure/DependencyInjection.cs`) is where the one secret in
`appsettings` — `ConnectionStrings:DefaultConnection`, the super-application database —
is read and used immediately, before the DI container exists to hand it out:

1. Read `ConnectionStrings:DefaultConnection`. This is the **super-application**
   database connection string — the one and only plaintext secret this template needs
   in configuration. If it is missing, `AddInfrastructure` throws immediately: there is
   no fallback connection string and none should be added.
2. Register `SuperApplicationDbContext` against that connection string.
3. **Development only:** if `ConnectionStrings:CoreTrack` is set and non-blank,
   `CurrentApplicationConnectionStringResolver.ResolveDevelopmentOverride` returns it
   verbatim and step 4 is skipped entirely — no `database_connections` row and no
   `DbManagerEncryptionKey` setting are needed. This exists so a developer can run
   against a local database without the shared super-application rows. The check is
   `environment.EnvironmentName == "Development"`, so the key is inert in every other
   environment even if it is present in configuration.
4. Call `CurrentApplicationConnectionStringResolver.Resolve(superConnectionString)`
   (`Infrastructure/Identity/CurrentApplicationConnectionStringResolver.cs`). This runs
   **before** the DI container is built, so it constructs its own throwaway
   `SuperApplicationDbContext` by hand rather than resolving one. It queries
   `database_connections` for the active row whose `connection_name` matches the
   constant `CurrentApplicationConnectionStringResolver.ConnectionName` (`"CoreTrack"`
   — a literal `init-project.mjs` rewrites when this template is cloned for a new
   project), and decrypts the `encrypted_connection_string` column via
   `DbManagerCryptoService.DecryptIfEncrypted`. The AES key itself is not in
   configuration either — it is the `DbManagerEncryptionKey` row in the super
   application's `application_settings` table, loaded lazily so resolving the crypto
   service doesn't hit the database until something actually needs to decrypt.
5. Register `CurrentApplicationDbContext` — the actual client/tenant database this
   instance of the template serves — against the connection string from step 3 or 4,
   with `AuditableEntityInterceptor` attached and SQL retry-on-failure enabled.
6. Register `ICurrentUser`, `IDateTimeProvider`, `IQueryExecutor`, `IDataTableBuilder`,
   `IUserAccessRepository`, and `IUnitOfWork`.

This ordering means the application **cannot start** without a reachable
super-application database that already has a `CoreTrack` row in
`database_connections` and a `DbManagerEncryptionKey` row in `application_settings` —
except in Development, where step 3's `ConnectionStrings:CoreTrack` override
skips both requirements. `ConnectionStrings:DefaultConnection` is still mandatory in
every environment, because `SuperApplicationDbContext` is registered against it
regardless.

That is deliberate: there is deliberately no fallback connection string, no in-memory
provider, and no try/catch around this resolver to paper over its absence — see
`docs/RUNTIME-ACCEPTANCE.md` for what a developer with a real environment must supply
before the app will run.

`AddWebServer` (`Web.Server/Extensions/ServiceCollectionExtensions.cs`) registers MVC
controllers with the validation filter, JSON options (camelCase, nulls omitted,
reference cycles ignored), an `InvalidModelStateResponseFactory` that re-shapes
`[ApiController]`'s built-in RFC-7807 model-binding failure into the same `ApiResponse`
envelope every other error uses, JWT bearer authentication against
`Authentication:Authority`/`Authentication:Audience`, authorization, CORS, and Swagger —
Swagger generation is registered unconditionally but only served in Development
(`ApplicationBuilderExtensions.UseWebServerPipeline`).

CORS is why `AddWebServer` also takes `IWebHostEnvironment`. In Development the policy
accepts any `localhost` origin (via `Uri.TryCreate`, so a hand-crafted non-URI `Origin`
header is rejected rather than throwing); in every other environment it accepts exactly
the origins in the `Cors:AllowedOrigins` configuration array, and no origin at all when
that array is empty or absent. The permissive predicate must never be registered outside
Development — a deployed host would otherwise accept cross-origin calls from any page on
any localhost port of the victim's own machine.

After `builder.Build()`, the pipeline in `UseWebServerPipeline`
(`Web.Server/Extensions/ApplicationBuilderExtensions.cs`) runs, in order:
`ExceptionHandlingMiddleware` first (so it wraps everything downstream, including MVC
filters), then Swagger (Development only), HTTPS redirection, routing, CORS,
authentication, authorization, and controller mapping. There is no SPA fallback on this
branch — no client project exists yet; a later client plan restores it after
`MapControllers`.

`ExceptionHandlingMiddleware` writes the error envelope only while the response has not
started. Once headers are on the wire (a query-translation failure surfacing mid-write on
a large table response, say), `Response.Clear()` would itself throw, so the middleware
logs the exception and rethrows instead — the connection is already lost at that point
and there is nothing truthful left to write.

## Request lifecycle

A request to, say, `POST /api/system-menus` flows:

1. **Controller** (`SystemMenusController.Create`) — `[Authorize]` (from
   `ApiControllerBase`) and `[HasPermission("systemsettings.create")]` gate the action;
   `[FromBody] CreateSystemMenuRequest` binds the payload. The action body is one line:
   call the service, wrap the result in `Ok(...)`. No `try`/`catch`, no envelope
   construction — see `docs/CONVENTIONS.md`.
2. **Filters**, in the order ASP.NET Core runs them for this pipeline:
   - `HasPermissionAttribute`'s `PermissionFilter` (`Authorization/HasPermissionAttribute.cs`)
     is an `IAuthorizationFilter` — it runs before model binding completes action
     execution, and throws `ForbiddenException` if `ICurrentUser.HasPermission` is false.
   - `ValidationFilter` (`Filters/ValidationFilter.cs`) is a global `IAsyncActionFilter`
     — it looks up an `IValidator<T>` for each bound action argument and, if one is
     registered (FluentValidation validators from `AddApplication`), runs it and throws
     `ValidationException` on failure. Exists so no controller or service needs to ask
     "is this valid" itself.
3. **Service** (`SystemMenuService.CreateAsync`, `Application/Features/SystemMenus/SystemMenuService.cs`)
   holds the actual business rule (the active-access-type and parent checks that raise `ConflictException`),
   builds the `SystemMenu` entity, and calls the unit of work.
4. **Unit of work** (`Infrastructure/Persistence/UnitOfWork/UnitOfWork.cs`) —
   `Repository<SystemMenu>().AddAsync(...)` stages the add against the tracked
   `CurrentApplicationDbContext`; `SaveChangesAsync` commits it.
5. **Interceptor** (`AuditableEntityInterceptor`,
   `Infrastructure/Persistence/Interceptors/AuditableEntityInterceptor.cs`) runs inside
   `SaveChangesAsync`, before the SQL is sent: it walks every tracked `IAuditableRecord`
   and stamps `CreatedAt`/`CreatedBy` (added rows) and `UpdatedAt`/`UpdatedBy`
   (modified rows) from `ICurrentUser.UserId` (an INT) and `IDateTimeProvider.Now`. It throws
   a `ConflictException` when a NOT NULL `CreatedBy` has no signed-in user.
6. Any exception raised anywhere in steps 1-5 unwinds past the filters and the
   controller action back to `ExceptionHandlingMiddleware`
   (`Web.Server/Middleware/ExceptionHandlingMiddleware.cs`), which is why it must be
   registered first in the pipeline — it maps the exception type to an HTTP status and
   an `ApiResponse`/`ApiResponse<T>` envelope (`NotFoundException` → 404,
   `ValidationException` → 400 with field errors, `ForbiddenException` → 403,
   `ConflictException` → 409, anything else → 500 with a trace-id reference, logging the
   full exception server-side only).

A read path that uses server-side paging (`POST /api/system-menus/table`) is the same shape
through steps 1-2, then the service calls `IDataTableBuilder.BuildAsync`
(`Infrastructure/Persistence/DataTableBuilder.cs`), which counts, filters
(`QueryableExtensions.ApplySearch`), sorts (`ApplySearch`/`ApplySort`, guarded by the
server-owned `DataTableOptions` — see `docs/CONVENTIONS.md`), pages, and projects
through `IQueryExecutor` — no interceptor involved, since nothing is written.
