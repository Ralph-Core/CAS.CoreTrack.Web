# CAS System Template — Backend Implementation Plan (Plan 1 of 3)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the four-project .NET 9 backend of the CAS System Template — the auth spine, the cross-cutting DRY machinery, and a Categories + Items reference module — so that a running API returns a single response envelope and a developer cannot put data access in a controller.

**Architecture:** Clean architecture in four projects. `Domain` holds persistence-ignorant entities and has zero package references. `Application` holds DTOs, interfaces, and service implementations, and references no EF package. `Infrastructure` owns EF Core, both DbContexts, repositories, and external services. `Web.Server` holds thin controllers and composes the container. The reference graph is the enforcement mechanism — a boundary violation is a compile error, not a review comment.

**Tech Stack:** .NET 9, EF Core 9 (SQL Server), Mapster, FluentValidation, Serilog, System.Linq.Dynamic.Core, JWT bearer against the CAS identity server, Swashbuckle.

**Spec:** `docs/superpowers/specs/2026-09-03-cas-system-template-design.md`

**Plan 2** (client) and **Plan 3** (generators, init script, seed SQL, docs) are written after this plan lands, so they reflect what was actually built.

---

## Global Constraints

- **Target framework:** `net9.0` on every project. `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>` everywhere.
- **Namespaces:** root namespace is the project name, e.g. `CAS.SystemTemplate.Application.Common.Models`. File-scoped namespace declarations only.
- **Indentation:** tabs in `.cs` files, governed by `.editorconfig` (copied from the reference repo). Code blocks in this plan use spaces for readability — the `.editorconfig` wins.
- **Reference graph — never add a reference outside this set:**
  `Domain → (nothing)` · `Application → Domain` · `Infrastructure → Domain, Application` · `Web.Server → Application, Infrastructure`
- **`Domain` has zero `<PackageReference>` elements.** Not EF, not annotations, not anything.
- **`Application` never references `Microsoft.EntityFrameworkCore`.** Async materialization goes through `IQueryExecutor` (Task 4).
- **No `try/catch` in controllers.** `ExceptionHandlingMiddleware` owns the mapping from exception to status code.
- **No `DateTime.Now` or `DateTime.UtcNow` outside `DateTimeProvider`.** Everything else takes `IDateTimeProvider`.
- **No manual `CreatedAt`/`UpdatedAt` assignment.** `AuditableEntityInterceptor` stamps every `IAuditableEntity`.
- **Table and column names are snake_case, set only in `IEntityTypeConfiguration<T>`.** No data annotations on entities.
- **Permission strings:** `<module>.<action>`, lowercase, singular module — `category.view`, `category.create`, `category.edit`, `category.delete`.
- **Template tokens that Plan 3's `init-project.mjs` will rewrite** — use these exact literals: solution/namespace prefix `CAS.SystemTemplate`, database connection name `System_Template`, Swagger title `CAS System Template API`.
- **Identity server:** authority `https://system.onecoredevit.com/cas/services/identity_server`, audience `CoreAgileSystem`, user id claim `user_id`, permissions claim `permissions` (comma-separated).
- **Response envelope:** every endpoint returns `ApiResponse` or `ApiResponse<T>`. No bare DTOs, no anonymous objects.

---

## Refinements to the spec

Three details surfaced while planning that the spec did not anticipate. They are implemented as described here; the spec should be updated to match.

1. **`IQueryExecutor` is added to Application.** The spec put `ApplyDataTable` in Application, but materializing a query needs EF's `ToListAsync`/`CountAsync`, which Application cannot reference. `IQueryExecutor` (Application) is implemented by `QueryExecutor` (Infrastructure) and keeps the boundary intact.
2. **`IUnitOfWork` is not `IAsyncDisposable`.** The DI container owns the scoped `DbContext` lifetime; a unit of work that disposes an injected context invites double-dispose and surprising failures in nested scopes. The reference repo did this and it is not carried forward.
3. **DataTable sortable and searchable columns are server-supplied.** The spec implied they travel on the request. Passing client strings into System.Linq.Dynamic.Core is an injection vector, so they come from a `DataTableOptions` value the service owns, and an unrecognised `SortColumn` falls back to the default instead of being interpolated.

---

## Prerequisites

Before Task 1, confirm all four. Tasks 5 onward cannot be verified without them.

1. **.NET 9 SDK** — `dotnet --version` prints `9.*`.
2. **EF Core tools** — `dotnet tool install --global dotnet-ef` (or `dotnet tool update`).
3. **Super-application database access.** A reachable SQL Server holding `application_settings`, `database_connections`, `login_credentials`, `user_types`, `core_systems`, `core_system_accesses`, `client_informations`. Its connection string goes in `ConnectionStrings:DefaultConnection`.
4. **A `System_Template` row in `database_connections`** whose `encrypted_connection_string` points at a development application database, and a `DbManagerEncryptionKey` row in `application_settings` (base64, decoding to exactly 32 bytes). Without this row the API cannot start — that is by design.
5. **A bearer token for verification.** Log into any CAS system at `https://system.onecoredevit.com`, copy `localStorage.accessToken` from the browser console, and set it once per shell:
   ```powershell
   $env:CAS_TOKEN = "<paste the token>"
   $headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
   ```
   The template deliberately ships **no** development auth bypass — a bypass flag is exactly the kind of thing that survives into production.

---

## File Structure

```
CAS.SystemTemplate.Web.sln
src/CAS.SystemTemplate.Domain/
  Common/BaseEntity.cs, IAuditableEntity.cs
  Entities/SuperApplication/*.cs          7 entities
  Entities/CurrentApplication/Tables/*.cs 7 entities
  Entities/CurrentApplication/Views/VwCombinedUserInformation.cs
  Enums/ItemStatus.cs
src/CAS.SystemTemplate.Application/
  Common/Models/     ApiResponse.cs, DataTable.cs, DropDownDto.cs, PagedResult.cs
  Common/Exceptions/ AppExceptions.cs
  Common/Interfaces/ IGenericRepository.cs, IUnitOfWork.cs, IQueryExecutor.cs,
                     ICurrentUser.cs, IDateTimeProvider.cs, IDataTableBuilder.cs,
                     IApplicationSettingsService.cs, IUserAccessRepository.cs
  Common/Extensions/ QueryableExtensions.cs
  Features/Categories/  CategoryDtos.cs, CategoryValidators.cs, ICategoryService.cs, CategoryService.cs
  Features/Items/       ItemDtos.cs, ItemValidators.cs, IItemService.cs, ItemService.cs
  Features/Authentication/ UserDtos.cs, IUserAuthenticationService.cs, UserAuthenticationService.cs
  DependencyInjection.cs
src/CAS.SystemTemplate.Infrastructure/
  Persistence/DbContexts/      SuperApplicationDbContext.cs, CurrentApplicationDbContext.cs
  Persistence/Configurations/  SuperApplication/*.cs, CurrentApplication/Tables/*.cs, CurrentApplication/Views/*.cs
  Persistence/Repositories/    GenericRepository.cs, UserAccessRepository.cs
  Persistence/UnitOfWork/      UnitOfWork.cs
  Persistence/Interceptors/    AuditableEntityInterceptor.cs
  Persistence/QueryExecutor.cs, DataTableBuilder.cs
  Identity/                    DbManagerCryptoService.cs, CurrentApplicationConnectionStringResolver.cs, CurrentUser.cs
  Services/                    DateTimeProvider.cs, ApplicationSettingsService.cs
  DependencyInjection.cs
src/CAS.SystemTemplate.Web.Server/
  Controllers/    ApiControllerBase.cs, HealthController.cs, CategoriesController.cs,
                  ItemsController.cs, AuthenticationController.cs
  Middleware/     ExceptionHandlingMiddleware.cs
  Authorization/  HasPermissionAttribute.cs
  Filters/        ValidationFilter.cs
  Extensions/     ServiceCollectionExtensions.cs, ApplicationBuilderExtensions.cs
  Program.cs, appsettings.json, appsettings.Development.json
db/seed/001_template_tables.sql, 002_reference_module.sql
```

---

### Task 1: Solution scaffold and enforced reference graph

**Files:**
- Create: `CAS.SystemTemplate.Web.sln`, four `.csproj` files, `.gitignore`, `.editorconfig`, `README.md`

**Interfaces:**
- Consumes: nothing.
- Produces: four projects — `CAS.SystemTemplate.Domain`, `CAS.SystemTemplate.Application`, `CAS.SystemTemplate.Infrastructure`, `CAS.SystemTemplate.Web.Server` — wired in the reference graph every later task depends on.

- [ ] **Step 1: Initialise the repository**

```powershell
cd C:\Source\New\CAS.SystemTemplate.Web
git init
Copy-Item C:\Source\Repos\CAS.CommunityPantry.Web\.gitignore .
Copy-Item C:\Source\Repos\CAS.CommunityPantry.Web\.editorconfig .
Copy-Item C:\Source\Repos\CAS.CommunityPantry.Web\.gitattributes .
```

- [ ] **Step 2: Create the solution and four projects**

```powershell
dotnet new sln -n CAS.SystemTemplate.Web
dotnet new classlib -o src/CAS.SystemTemplate.Domain -f net9.0
dotnet new classlib -o src/CAS.SystemTemplate.Application -f net9.0
dotnet new classlib -o src/CAS.SystemTemplate.Infrastructure -f net9.0
dotnet new webapi -o src/CAS.SystemTemplate.Web.Server -f net9.0 --use-controllers
Remove-Item src/CAS.SystemTemplate.Domain/Class1.cs, src/CAS.SystemTemplate.Application/Class1.cs, src/CAS.SystemTemplate.Infrastructure/Class1.cs
dotnet sln add (Get-ChildItem -Recurse src -Filter *.csproj)
```

- [ ] **Step 3: Wire the reference graph**

```powershell
dotnet add src/CAS.SystemTemplate.Application reference src/CAS.SystemTemplate.Domain
dotnet add src/CAS.SystemTemplate.Infrastructure reference src/CAS.SystemTemplate.Domain
dotnet add src/CAS.SystemTemplate.Infrastructure reference src/CAS.SystemTemplate.Application
dotnet add src/CAS.SystemTemplate.Web.Server reference src/CAS.SystemTemplate.Application
dotnet add src/CAS.SystemTemplate.Web.Server reference src/CAS.SystemTemplate.Infrastructure
```

- [ ] **Step 4: Add packages to the layers that own them**

`Domain` gets none — that is the point.

```powershell
dotnet add src/CAS.SystemTemplate.Application package Mapster --version 7.4.0
dotnet add src/CAS.SystemTemplate.Application package FluentValidation --version 11.11.0
dotnet add src/CAS.SystemTemplate.Application package System.Linq.Dynamic.Core --version 1.6.9

dotnet add src/CAS.SystemTemplate.Infrastructure package Microsoft.EntityFrameworkCore.SqlServer --version 9.0.4
dotnet add src/CAS.SystemTemplate.Infrastructure package Microsoft.EntityFrameworkCore.Design --version 9.0.4
dotnet add src/CAS.SystemTemplate.Infrastructure package Microsoft.Extensions.Configuration.Abstractions --version 9.0.4
dotnet add src/CAS.SystemTemplate.Infrastructure package Microsoft.AspNetCore.Http.Abstractions --version 2.3.0

dotnet add src/CAS.SystemTemplate.Web.Server package Microsoft.AspNetCore.Authentication.JwtBearer --version 9.0.4
dotnet add src/CAS.SystemTemplate.Web.Server package Swashbuckle.AspNetCore --version 8.1.1
dotnet add src/CAS.SystemTemplate.Web.Server package Serilog.AspNetCore --version 9.0.0
dotnet add src/CAS.SystemTemplate.Web.Server package FluentValidation.DependencyInjectionExtensions --version 11.11.0
```

- [ ] **Step 5: Set the SPA properties on Web.Server**

Add inside the existing `<PropertyGroup>` of `src/CAS.SystemTemplate.Web.Server/CAS.SystemTemplate.Web.Server.csproj`:

```xml
<RootNamespace>CAS.SystemTemplate.Web.Server</RootNamespace>
<AssemblyName>CAS.SystemTemplate.Web.Server</AssemblyName>
<SpaRoot>..\cas.systemtemplate.web.client</SpaRoot>
<SpaProxyLaunchCommand>npm run dev</SpaProxyLaunchCommand>
<SpaProxyServerUrl>https://localhost:5173</SpaProxyServerUrl>
```

- [ ] **Step 6: Verify the build and the graph**

```powershell
dotnet build CAS.SystemTemplate.Web.sln
dotnet list src/CAS.SystemTemplate.Domain reference
```

Expected: `Build succeeded`, and the Domain reference listing reports **no** project references. Confirm `src/CAS.SystemTemplate.Domain/CAS.SystemTemplate.Domain.csproj` contains no `<PackageReference>` element.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "chore: scaffold four-project clean architecture solution"
```

---

### Task 2: Domain layer

**Files:**
- Create: 15 entity files plus `Common/BaseEntity.cs`, `Common/IAuditableEntity.cs`, `Enums/ItemStatus.cs`

**Interfaces:**
- Consumes: Task 1's `Domain` project.
- Produces: entity types used by every later task — `Category`, `Item`, `UserAccess`, `UserAccessType`, `SystemMenu`, `SystemSetting`, `AuditLog`, `VwCombinedUserInformation`, and the seven super-application entities. `BaseEntity` supplies `int Id`; `IAuditableEntity` supplies `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`.

- [ ] **Step 1: Create the common types**

`src/CAS.SystemTemplate.Domain/Common/BaseEntity.cs`:

```csharp
namespace CAS.SystemTemplate.Domain.Common;

public abstract class BaseEntity
{
    public int Id { get; set; }
}
```

`src/CAS.SystemTemplate.Domain/Common/IAuditableEntity.cs`:

```csharp
namespace CAS.SystemTemplate.Domain.Common;

public interface IAuditableEntity
{
    DateTime CreatedAt { get; set; }
    string? CreatedBy { get; set; }
    DateTime? UpdatedAt { get; set; }
    string? UpdatedBy { get; set; }
}
```

- [ ] **Step 2: Create the reference-module entities and enum**

`src/CAS.SystemTemplate.Domain/Enums/ItemStatus.cs`:

```csharp
namespace CAS.SystemTemplate.Domain.Enums;

public enum ItemStatus
{
    Draft = 1,
    Active = 2,
    Discontinued = 3
}
```

`src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/Category.cs`:

```csharp
using CAS.SystemTemplate.Domain.Common;

namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class Category : BaseEntity, IAuditableEntity
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<Item> Items { get; set; } = [];
}
```

`src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/Item.cs`:

```csharp
using CAS.SystemTemplate.Domain.Common;
using CAS.SystemTemplate.Domain.Enums;

namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class Item : BaseEntity, IAuditableEntity
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Draft;
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public Category Category { get; set; } = null!;
}
```

- [ ] **Step 3: Create the current-application spine entities**

All five in `src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Tables/`, namespace `CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables`. Column shapes match the existing CAS databases exactly — do not "improve" them, other systems read these tables.

```csharp
// UserAccessType.cs
public class UserAccessType
{
    public int Id { get; set; }
    public string AccessType { get; set; } = null!;
    public bool IsActive { get; set; }
    public ICollection<SystemMenu> SystemMenus { get; set; } = [];
    public ICollection<UserAccess> UserAccesses { get; set; } = [];
}

// UserAccess.cs
public class UserAccess
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int UserAccessId { get; set; }
    public bool IsActive { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public UserAccessType UserAccessNavigation { get; set; } = null!;
}

// SystemMenu.cs
public class SystemMenu
{
    public int Id { get; set; }
    public int UserAccessTypeId { get; set; }
    public string MenuName { get; set; } = null!;
    public string MenuPath { get; set; } = null!;
    public string? MenuIcon { get; set; }
    public int? ParentId { get; set; }
    public bool? IsParent { get; set; }
    public bool? IsSubParent { get; set; }
    public int? OrderBy { get; set; }
    public UserAccessType UserAccessType { get; set; } = null!;
}

// SystemSetting.cs
public class SystemSetting
{
    public int Id { get; set; }
    public string SettingKey { get; set; } = null!;
    public string? SettingValue { get; set; }
    public string? Description { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int? UpdatedByUserId { get; set; }
}

// AuditLog.cs
public class AuditLog
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string Action { get; set; } = null!;
    public string EntityName { get; set; } = null!;
    public int? EntityId { get; set; }
    public string? OldValueJson { get; set; }
    public string? NewValueJson { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

- [ ] **Step 4: Create the user view**

`src/CAS.SystemTemplate.Domain/Entities/CurrentApplication/Views/VwCombinedUserInformation.cs`:

```csharp
namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Views;

public class VwCombinedUserInformation
{
    public int UserId { get; set; }
    public string UserEmail { get; set; } = null!;
    public int UserType { get; set; }
    public bool IsActive { get; set; }
    public bool IsLockOut { get; set; }
    public int LoginAttemps { get; set; }
    public int UserReferenceId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public int DepartmentId { get; set; }
}
```

The reference repo's version of this view carries a `Password` property. It is deliberately omitted: nothing in this template authenticates locally, so the hash has no reason to travel into application memory.

- [ ] **Step 5: Create the super-application entities**

All seven in `src/CAS.SystemTemplate.Domain/Entities/SuperApplication/`, namespace `CAS.SystemTemplate.Domain.Entities.SuperApplication`.

```csharp
// ApplicationSetting.cs
public class ApplicationSetting
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Value { get; set; } = null!;
    public bool IsActive { get; set; }
}

// DatabaseConnection.cs
public class DatabaseConnection
{
    public int Id { get; set; }
    public string ConnectionName { get; set; } = null!;
    public string EncryptedConnectionString { get; set; } = null!;
    public string Environment { get; set; } = null!;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastAccessedAt { get; set; }
}

// UserType.cs
public class UserType
{
    public int Id { get; set; }
    public string UserTypeName { get; set; } = null!;
    public ICollection<LoginCredential> LoginCredentials { get; set; } = [];
}

// LoginCredential.cs
public class LoginCredential
{
    public int Id { get; set; }
    public int UserReferenceId { get; set; }
    public string UserEmail { get; set; } = null!;
    public string Password { get; set; } = null!;
    public int LoginAttemps { get; set; }
    public bool IsLockOut { get; set; }
    public bool IsActive { get; set; }
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedDate { get; set; }
    public int UserType { get; set; }
    public UserType UserTypeNavigation { get; set; } = null!;
    public ICollection<CoreSystemAccess> CoreSystemAccesses { get; set; } = [];
}

// CoreSystem.cs
public class CoreSystem
{
    public int SystemId { get; set; }
    public string SystemName { get; set; } = null!;
    public string? Description { get; set; }
    public string? SystemUrl { get; set; }
    public string? SystemIcon { get; set; }
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedDate { get; set; }
    public ICollection<CoreSystemAccess> CoreSystemAccesses { get; set; } = [];
}

// CoreSystemAccess.cs
public class CoreSystemAccess
{
    public int Id { get; set; }
    public int SystemId { get; set; }
    public int UserId { get; set; }
    public string CreatedBy { get; set; } = null!;
    public DateTime CreatedDate { get; set; }
    public bool IsActive { get; set; }
    public CoreSystem System { get; set; } = null!;
    public LoginCredential User { get; set; } = null!;
}

// ClientInformation.cs
public class ClientInformation
{
    public int Id { get; set; }
    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string EmailAddress { get; set; } = null!;
    public int ClientDepartment { get; set; }
    public bool IsActive { get; set; }
    public string CompanyName { get; set; } = null!;
}
```

- [ ] **Step 2 through 5 use file-scoped namespaces.** Each file above needs its `namespace` line; the snippets omit it only where the namespace was stated in the step text.

- [ ] **Step 6: Verify**

```powershell
dotnet build src/CAS.SystemTemplate.Domain
Select-String -Path src/CAS.SystemTemplate.Domain/**/*.cs -Pattern "using Microsoft|System.ComponentModel.DataAnnotations"
```

Expected: `Build succeeded`, and the `Select-String` returns **no matches** — the domain has no framework coupling.

- [ ] **Step 7: Commit**

```bash
git add src/CAS.SystemTemplate.Domain
git commit -m "feat(domain): add entities, enums, and auditable contract"
```

---

### Task 3: Application common models and exceptions

**Files:**
- Create: `Common/Models/ApiResponse.cs`, `Common/Models/DataTable.cs`, `Common/Models/DropDownDto.cs`, `Common/Models/PagedResult.cs`, `Common/Exceptions/AppExceptions.cs`

**Interfaces:**
- Consumes: nothing from earlier tasks.
- Produces: `ApiResponse`, `ApiResponse<T>`, `ApiResponses.Ok/Fail`, `DataTableRequest`, `DataTableResponse<T>`, `DataTableOptions`, `DropDownDto`, `PagedResult<T>`, and the four exception types Task 8's middleware maps to status codes.

- [ ] **Step 1: Create the response envelope**

`src/CAS.SystemTemplate.Application/Common/Models/ApiResponse.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Models;

public class ApiResponse
{
    public bool IsSuccess { get; init; } = true;
    public string Message { get; init; } = string.Empty;
    public IDictionary<string, string[]>? Errors { get; init; }
}

public sealed class ApiResponse<T> : ApiResponse
{
    public T? Data { get; init; }
}

public static class ApiResponses
{
    public static ApiResponse<T> Ok<T>(T data, string message = "") =>
        new() { Data = data, Message = message };

    public static ApiResponse Ok(string message = "") =>
        new() { Message = message };

    public static ApiResponse Fail(string message, IDictionary<string, string[]>? errors = null) =>
        new() { IsSuccess = false, Message = message, Errors = errors };
}
```

`ApiResponse<T>` does not redeclare the static factories, so `ApiResponses` is the single construction point and there is no static-hiding ambiguity.

- [ ] **Step 2: Create the DataTable contract**

`src/CAS.SystemTemplate.Application/Common/Models/DataTable.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Models;

/// <summary>Client-supplied. Every value here is untrusted.</summary>
public class DataTableRequest
{
    public int Draw { get; set; } = 1;
    public int Start { get; set; }
    public int Length { get; set; } = 10;
    public string? Search { get; set; }
    public string? SortColumn { get; set; }
    public string SortDirection { get; set; } = "asc";
}

/// <summary>Server-supplied. Names here reach System.Linq.Dynamic.Core, so they
/// must never originate from the request.</summary>
public sealed class DataTableOptions
{
    public required string DefaultSortColumn { get; init; }
    public string[] SortableColumns { get; init; } = [];
    public string[] SearchableColumns { get; init; } = [];
}

public sealed class DataTableResponse<T>
{
    public int Draw { get; set; }
    public int RecordsTotal { get; set; }
    public int RecordsFiltered { get; set; }
    public IReadOnlyList<T> Data { get; set; } = [];
}
```

- [ ] **Step 3: Create the small shared DTOs**

`src/CAS.SystemTemplate.Application/Common/Models/DropDownDto.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Models;

public sealed record DropDownDto(int Id, string Name);
```

`src/CAS.SystemTemplate.Application/Common/Models/PagedResult.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Models;

public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
```

- [ ] **Step 4: Create the exception types**

`src/CAS.SystemTemplate.Application/Common/Exceptions/AppExceptions.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Exceptions;

public class NotFoundException(string message) : Exception(message)
{
    public static NotFoundException For(string entity, object key) =>
        new($"{entity} with id {key} was not found.");
}

public class ValidationException(IDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}

public class ForbiddenException(string message) : Exception(message);

public class ConflictException(string message) : Exception(message);
```

- [ ] **Step 5: Verify**

```powershell
dotnet build src/CAS.SystemTemplate.Application
```

Expected: `Build succeeded`.

- [ ] **Step 6: Commit**

```bash
git add src/CAS.SystemTemplate.Application
git commit -m "feat(application): add response envelope, datatable contract, and exceptions"
```

---

### Task 4: Application interfaces and query shaping

**Files:**
- Create: `Common/Interfaces/IGenericRepository.cs`, `IUnitOfWork.cs`, `IQueryExecutor.cs`, `ICurrentUser.cs`, `IDateTimeProvider.cs`, `IDataTableBuilder.cs`, `IApplicationSettingsService.cs`, `IUserAccessRepository.cs`; `Common/Extensions/QueryableExtensions.cs`; `DependencyInjection.cs`

**Interfaces:**
- Consumes: Task 3's `DataTableRequest`, `DataTableOptions`, `DataTableResponse<T>`.
- Produces: every abstraction Infrastructure implements in Tasks 5–7 and every service consumes in Tasks 9–12 — `IGenericRepository<T>` (with `Query()`), `IUnitOfWork.Repository<T>()`, `IQueryExecutor.ToListAsync/CountAsync/FirstOrDefaultAsync`, `ICurrentUser.UserId/Permissions/HasPermission`, `IDateTimeProvider.Now/UtcNow`, `IDataTableBuilder.BuildAsync`, and `AddApplication()`.

- [ ] **Step 1: Create the persistence abstractions**

`src/CAS.SystemTemplate.Application/Common/Interfaces/IGenericRepository.cs`:

```csharp
using System.Linq.Expressions;

namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IGenericRepository<T> where T : class
{
    /// <summary>Tracked lookup by primary key.</summary>
    Task<T?> GetByIdAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>Untracked composable query. Materialise it with IQueryExecutor.</summary>
    IQueryable<T> Query();

    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}
```

`src/CAS.SystemTemplate.Application/Common/Interfaces/IUnitOfWork.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IUnitOfWork
{
    /// <summary>A repository for any entity, with no per-entity class to write.</summary>
    IGenericRepository<T> Repository<T>() where T : class;

    /// <summary>Typed only where an entity needs queries the generic surface cannot express.</summary>
    IUserAccessRepository UserAccess { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Runs the action inside a retriable transaction and saves once at the end.</summary>
    Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken ct = default);
}
```

Note the absence of `IAsyncDisposable` — see "Refinements to the spec".

`src/CAS.SystemTemplate.Application/Common/Interfaces/IQueryExecutor.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Interfaces;

/// <summary>Async materialisation of an IQueryable. Exists so Application can compose
/// queries without referencing Entity Framework.</summary>
public interface IQueryExecutor
{
    Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default);
    Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default);
    Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default);
}
```

- [ ] **Step 2: Create the ambient-context abstractions**

`src/CAS.SystemTemplate.Application/Common/Interfaces/ICurrentUser.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface ICurrentUser
{
    int? UserId { get; }
    string? Email { get; }
    IReadOnlyCollection<string> Permissions { get; }
    bool HasPermission(string permission);
}
```

`src/CAS.SystemTemplate.Application/Common/Interfaces/IDateTimeProvider.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IDateTimeProvider
{
    /// <summary>Wall-clock time in Asia/Manila. Use this for anything a user reads.</summary>
    DateTime Now { get; }
    DateTime UtcNow { get; }
    DateOnly Today { get; }
}
```

`src/CAS.SystemTemplate.Application/Common/Interfaces/IApplicationSettingsService.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IApplicationSettingsService
{
    string? GetValue(string name);
    string GetRequiredValue(string name);
}
```

`src/CAS.SystemTemplate.Application/Common/Interfaces/IUserAccessRepository.cs`:

```csharp
using CAS.SystemTemplate.Application.Features.Authentication;

namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IUserAccessRepository
{
    Task<UserDto?> GetLoggedUserAsync(int userId, CancellationToken ct = default);
    Task<List<UserSystemMenuDto>> GetUserMenusAsync(int userId, CancellationToken ct = default);
    Task<List<string>> GetUserMenuPathsAsync(int userId, CancellationToken ct = default);
}
```

This references DTOs created in Task 12. Create the two DTO files now, in Task 12's location, so the solution compiles at the end of this task:

`src/CAS.SystemTemplate.Application/Features/Authentication/UserDtos.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Features.Authentication;

public sealed class UserDto
{
    public int UserId { get; init; }
    public int ReferenceId { get; init; }
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string Email { get; init; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}".Trim();
    public int DepartmentId { get; init; }
    public int UserAccessId { get; init; }
    public string AccessType { get; init; } = string.Empty;
}

public sealed class UserSystemMenuDto
{
    public int MenuId { get; init; }
    public string MenuName { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public string? Icon { get; init; }
    public int? ParentId { get; init; }
    public bool? IsParent { get; init; }
    public bool? IsSubParent { get; init; }
    public List<UserSystemMenuDto> SubMenus { get; set; } = [];
}
```

- [ ] **Step 3: Create the DataTable builder abstraction**

`src/CAS.SystemTemplate.Application/Common/Interfaces/IDataTableBuilder.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IDataTableBuilder
{
    /// <summary>The one place server-side paging, sorting, and searching lives.</summary>
    Task<DataTableResponse<TDto>> BuildAsync<TEntity, TDto>(
        IQueryable<TEntity> source,
        DataTableRequest request,
        DataTableOptions options,
        CancellationToken ct = default);
}
```

- [ ] **Step 4: Create the query-shaping extensions**

`src/CAS.SystemTemplate.Application/Common/Extensions/QueryableExtensions.cs`:

```csharp
using System.Linq.Dynamic.Core;
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Common.Extensions;

public static class QueryableExtensions
{
    public static IQueryable<T> ApplySearch<T>(
        this IQueryable<T> query, DataTableRequest request, DataTableOptions options)
    {
        if (string.IsNullOrWhiteSpace(request.Search) || options.SearchableColumns.Length == 0)
            return query;

        // Column names come from DataTableOptions (server-owned), never from the request.
        var predicate = string.Join(" or ",
            options.SearchableColumns.Select(c => $"{c} != null and {c}.ToString().Contains(@0)"));

        return query.Where(predicate, request.Search);
    }

    public static IQueryable<T> ApplySort<T>(
        this IQueryable<T> query, DataTableRequest request, DataTableOptions options)
    {
        var column = request.SortColumn is not null
                     && options.SortableColumns.Contains(request.SortColumn, StringComparer.OrdinalIgnoreCase)
            ? request.SortColumn
            : options.DefaultSortColumn;

        var direction = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";

        return query.OrderBy($"{column} {direction}");
    }

    public static IQueryable<T> ApplyPaging<T>(this IQueryable<T> query, DataTableRequest request)
    {
        var start = Math.Max(0, request.Start);
        var length = request.Length is <= 0 or > 500 ? 10 : request.Length;
        return query.Skip(start).Take(length);
    }
}
```

An unrecognised `SortColumn` falls back to the default rather than reaching Dynamic LINQ, and `Length` is clamped so a client cannot ask for the whole table.

- [ ] **Step 5: Create the Application DI entry point**

`src/CAS.SystemTemplate.Application/DependencyInjection.cs`:

```csharp
using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.SystemTemplate.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddValidatorsFromAssembly(assembly);

        // Every I*Service in Features/ is registered by convention, so adding a module
        // never means editing this file.
        var serviceTypes = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && t.Namespace?.StartsWith("CAS.SystemTemplate.Application.Features") == true
                        && t.Name.EndsWith("Service"));

        foreach (var implementation in serviceTypes)
        {
            var contract = implementation.GetInterfaces()
                .FirstOrDefault(i => i.Name == $"I{implementation.Name}");
            if (contract is not null)
                services.AddScoped(contract, implementation);
        }

        return services;
    }
}
```

Add the DI abstractions package first:

```powershell
dotnet add src/CAS.SystemTemplate.Application package Microsoft.Extensions.DependencyInjection.Abstractions --version 9.0.4
```

- [ ] **Step 6: Verify**

```powershell
dotnet build src/CAS.SystemTemplate.Application
Select-String -Path src/CAS.SystemTemplate.Application/**/*.cs -Pattern "using Microsoft.EntityFrameworkCore"
```

Expected: `Build succeeded`, and **no matches** for the EF using — the boundary holds.

- [ ] **Step 7: Commit**

```bash
git add src/CAS.SystemTemplate.Application
git commit -m "feat(application): add persistence, clock, user, and datatable abstractions"
```

---

### Task 5: Infrastructure persistence — contexts, configurations, audit interceptor

**Files:**
- Create: `Persistence/DbContexts/SuperApplicationDbContext.cs`, `CurrentApplicationDbContext.cs`; 15 configuration files under `Persistence/Configurations/`; `Persistence/Interceptors/AuditableEntityInterceptor.cs`

**Interfaces:**
- Consumes: Task 2's entities, Task 4's `ICurrentUser` and `IDateTimeProvider`.
- Produces: `SuperApplicationDbContext` (exposing `ApplicationSettings`, `DatabaseConnections`, `LoginCredentials`, `UserTypes`, `CoreSystems`, `CoreSystemAccesses`, `ClientInformations`) and `CurrentApplicationDbContext` (exposing `Categories`, `Items`, `UserAccesses`, `UserAccessTypes`, `SystemMenus`, `SystemSettings`, `AuditLogs`, `VwCombinedUserInformations`).

- [ ] **Step 1: Create the two DbContexts**

`src/CAS.SystemTemplate.Infrastructure/Persistence/DbContexts/SuperApplicationDbContext.cs`:

```csharp
using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

public class SuperApplicationDbContext(DbContextOptions<SuperApplicationDbContext> options)
    : DbContext(options)
{
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
    public DbSet<DatabaseConnection> DatabaseConnections => Set<DatabaseConnection>();
    public DbSet<LoginCredential> LoginCredentials => Set<LoginCredential>();
    public DbSet<UserType> UserTypes => Set<UserType>();
    public DbSet<CoreSystem> CoreSystems => Set<CoreSystem>();
    public DbSet<CoreSystemAccess> CoreSystemAccesses => Set<CoreSystemAccess>();
    public DbSet<ClientInformation> ClientInformations => Set<ClientInformation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SuperApplicationDbContext).Assembly,
            t => t.Namespace!.Contains("Configurations.SuperApplication"));
    }
}
```

`src/CAS.SystemTemplate.Infrastructure/Persistence/DbContexts/CurrentApplicationDbContext.cs`:

```csharp
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Views;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

public class CurrentApplicationDbContext(DbContextOptions<CurrentApplicationDbContext> options)
    : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<UserAccess> UserAccesses => Set<UserAccess>();
    public DbSet<UserAccessType> UserAccessTypes => Set<UserAccessType>();
    public DbSet<SystemMenu> SystemMenus => Set<SystemMenu>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<VwCombinedUserInformation> VwCombinedUserInformations => Set<VwCombinedUserInformation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CurrentApplicationDbContext).Assembly,
            t => t.Namespace!.Contains("Configurations.CurrentApplication"));
    }
}
```

Filtering by namespace keeps the two models from bleeding into each other, which a bare `ApplyConfigurationsFromAssembly` would do.

- [ ] **Step 2: Configure the reference module**

`src/CAS.SystemTemplate.Infrastructure/Persistence/Configurations/CurrentApplication/Tables/CategoryConfiguration.cs`:

```csharp
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).HasColumnName("id");
        builder.Property(e => e.Name).IsRequired().HasMaxLength(150).HasColumnName("name");
        builder.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
        builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
        builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
        builder.Property(e => e.CreatedBy).HasMaxLength(50).HasColumnName("created_by");
        builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
        builder.Property(e => e.UpdatedBy).HasMaxLength(50).HasColumnName("updated_by");

        builder.HasIndex(e => e.Name).IsUnique().HasDatabaseName("UX_categories_name");
    }
}
```

`ItemConfiguration.cs`, same namespace:

```csharp
public class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("items");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).HasColumnName("id");
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200).HasColumnName("name");
        builder.Property(e => e.Description).HasMaxLength(1000).HasColumnName("description");
        builder.Property(e => e.CategoryId).HasColumnName("category_id");
        builder.Property(e => e.UnitPrice).HasColumnType("decimal(18,2)").HasColumnName("unit_price");
        builder.Property(e => e.Quantity).HasColumnName("quantity");
        builder.Property(e => e.Status).HasConversion<int>().HasColumnName("status");
        builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
        builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
        builder.Property(e => e.CreatedBy).HasMaxLength(50).HasColumnName("created_by");
        builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
        builder.Property(e => e.UpdatedBy).HasMaxLength(50).HasColumnName("updated_by");

        builder.HasOne(e => e.Category)
            .WithMany(c => c.Items)
            .HasForeignKey(e => e.CategoryId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_items_categories");
    }
}
```

- [ ] **Step 3: Configure the current-application spine**

Four files in the same namespace. Column names match the live CAS databases.

```csharp
// UserAccessTypeConfiguration.cs
builder.ToTable("user_access_types");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.AccessType).IsRequired().HasMaxLength(50).HasColumnName("access_type");
builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");

// UserAccessConfiguration.cs
builder.ToTable("user_access");
builder.HasKey(e => e.Id).HasName("PK_user_access_1");
builder.Property(e => e.Id).ValueGeneratedNever().HasColumnName("id");
builder.Property(e => e.UserId).HasColumnName("user_id");
builder.Property(e => e.UserAccessId).HasColumnName("user_access_id");
builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
builder.Property(e => e.CreatedBy).HasColumnName("created_by");
builder.Property(e => e.CreatedDate).HasColumnName("created_date");
builder.HasOne(d => d.UserAccessNavigation).WithMany(p => p.UserAccesses)
    .HasForeignKey(d => d.UserAccessId)
    .OnDelete(DeleteBehavior.ClientSetNull)
    .HasConstraintName("FK_user_access_user_access_types");

// SystemMenuConfiguration.cs
builder.ToTable("system_menus");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.UserAccessTypeId).HasColumnName("user_access_type_id");
builder.Property(e => e.MenuName).IsRequired().HasMaxLength(50).HasColumnName("menu_name");
builder.Property(e => e.MenuPath).IsRequired().HasMaxLength(50).HasColumnName("menu_path");
builder.Property(e => e.MenuIcon).HasMaxLength(50).HasColumnName("menu_icon");
builder.Property(e => e.ParentId).HasColumnName("parent_id");
builder.Property(e => e.IsParent).HasColumnName("is_parent");
builder.Property(e => e.IsSubParent).HasColumnName("is_sub_parent");
builder.Property(e => e.OrderBy).HasColumnName("order_by");
builder.HasOne(d => d.UserAccessType).WithMany(p => p.SystemMenus)
    .HasForeignKey(d => d.UserAccessTypeId)
    .OnDelete(DeleteBehavior.ClientSetNull)
    .HasConstraintName("FK_system_menus_user_access_types");

// SystemSettingConfiguration.cs
builder.ToTable("system_settings");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.SettingKey).IsRequired().HasMaxLength(100).HasColumnName("setting_key");
builder.Property(e => e.SettingValue).HasColumnName("setting_value");
builder.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
builder.Property(e => e.UpdatedByUserId).HasColumnName("updated_by_user_id");
builder.HasIndex(e => e.SettingKey).IsUnique().HasDatabaseName("UX_system_settings_setting_key");

// AuditLogConfiguration.cs
builder.ToTable("audit_logs");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.UserId).HasColumnName("user_id");
builder.Property(e => e.Action).IsRequired().HasMaxLength(50).HasColumnName("action");
builder.Property(e => e.EntityName).IsRequired().HasMaxLength(100).HasColumnName("entity_name");
builder.Property(e => e.EntityId).HasColumnName("entity_id");
builder.Property(e => e.OldValueJson).HasColumnName("old_value_json");
builder.Property(e => e.NewValueJson).HasColumnName("new_value_json");
builder.Property(e => e.IpAddress).HasMaxLength(45).HasColumnName("ip_address");
builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
```

Each block goes in its own file with the full class wrapper shown in Step 2 — `public class XConfiguration : IEntityTypeConfiguration<X> { public void Configure(EntityTypeBuilder<X> builder) { ... } }` — plus the three `using` lines.

- [ ] **Step 4: Configure the user view**

`Persistence/Configurations/CurrentApplication/Views/VwCombinedUserInformationConfiguration.cs`:

```csharp
builder.ToView("vw_combined_user_informations");
builder.HasKey(e => e.UserId);
builder.Property(e => e.UserId).HasColumnName("user_id");
builder.Property(e => e.UserEmail).IsRequired().HasColumnName("user_email");
builder.Property(e => e.UserType).HasColumnName("user_type");
builder.Property(e => e.IsActive).HasColumnName("is_active");
builder.Property(e => e.IsLockOut).HasColumnName("is_lock_out");
builder.Property(e => e.LoginAttemps).HasColumnName("login_attemps");
builder.Property(e => e.UserReferenceId).HasColumnName("user_reference_id");
builder.Property(e => e.FirstName).HasMaxLength(500).HasColumnName("first_name");
builder.Property(e => e.LastName).HasMaxLength(500).HasColumnName("last_name");
builder.Property(e => e.DepartmentId).HasColumnName("department_id");
```

`ToView` rather than `ToTable`, so EF never tries to generate DDL for it.

- [ ] **Step 5: Configure the super-application entities**

Seven files under `Persistence/Configurations/SuperApplication/`, namespace `CAS.SystemTemplate.Infrastructure.Persistence.Configurations.SuperApplication`:

```csharp
// ApplicationSettingConfiguration.cs
builder.ToTable("application_settings");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.Name).IsRequired().HasMaxLength(200).HasColumnName("name");
builder.Property(e => e.Value).IsRequired().HasColumnName("value");
builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");

// DatabaseConnectionConfiguration.cs
builder.ToTable("database_connections");
builder.HasKey(e => e.Id);
builder.Property(e => e.ConnectionName).IsRequired().HasMaxLength(200);
builder.Property(e => e.EncryptedConnectionString).IsRequired();
builder.Property(e => e.Environment).IsRequired().HasMaxLength(50);
builder.Property(e => e.IsActive).HasDefaultValue(true);

// UserTypeConfiguration.cs
builder.ToTable("user_types");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.UserTypeName).IsRequired().HasMaxLength(50).HasColumnName("user_type_name");

// LoginCredentialConfiguration.cs
builder.ToTable("login_credentials");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).ValueGeneratedNever().HasColumnName("id");
builder.Property(e => e.UserReferenceId).HasColumnName("user_reference_id");
builder.Property(e => e.UserEmail).IsRequired().HasColumnName("user_email");
builder.Property(e => e.Password).IsRequired().HasColumnName("password");
builder.Property(e => e.LoginAttemps).HasColumnName("login_attemps");
builder.Property(e => e.IsLockOut).HasColumnName("is_lock_out");
builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
builder.Property(e => e.CreatedBy).IsRequired().HasMaxLength(50).HasColumnName("created_by");
builder.Property(e => e.CreatedDate).HasColumnType("datetime").HasColumnName("created_date");
builder.Property(e => e.UserType).HasColumnName("user_type");
builder.HasOne(d => d.UserTypeNavigation).WithMany(p => p.LoginCredentials)
    .HasForeignKey(d => d.UserType)
    .OnDelete(DeleteBehavior.ClientSetNull)
    .HasConstraintName("FK_login_credentials_user_types_id");

// CoreSystemConfiguration.cs
builder.ToTable("core_systems");
builder.HasKey(e => e.SystemId);
builder.Property(e => e.SystemId).HasColumnName("system_id");
builder.Property(e => e.SystemName).IsRequired().HasMaxLength(200).HasColumnName("system_name");
builder.Property(e => e.Description).HasColumnName("description");
builder.Property(e => e.SystemUrl).HasColumnName("system_url");
builder.Property(e => e.SystemIcon).HasColumnName("system_icon");
builder.Property(e => e.CreatedBy).IsRequired().HasMaxLength(50).HasColumnName("created_by");
builder.Property(e => e.CreatedDate).HasColumnType("datetime").HasColumnName("created_date");

// CoreSystemAccessConfiguration.cs
builder.ToTable("core_system_accesses");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.SystemId).HasColumnName("system_id");
builder.Property(e => e.UserId).HasColumnName("user_id");
builder.Property(e => e.CreatedBy).IsRequired().HasMaxLength(50).HasColumnName("created_by");
builder.Property(e => e.CreatedDate).HasColumnType("datetime").HasColumnName("created_date");
builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
builder.HasOne(d => d.System).WithMany(p => p.CoreSystemAccesses).HasForeignKey(d => d.SystemId);
builder.HasOne(d => d.User).WithMany(p => p.CoreSystemAccesses).HasForeignKey(d => d.UserId);

// ClientInformationConfiguration.cs
builder.ToTable("client_informations");
builder.HasKey(e => e.Id);
builder.Property(e => e.Id).HasColumnName("id");
builder.Property(e => e.FirstName).IsRequired().HasMaxLength(200).HasColumnName("first_name");
builder.Property(e => e.LastName).IsRequired().HasMaxLength(200).HasColumnName("last_name");
builder.Property(e => e.EmailAddress).IsRequired().HasMaxLength(200).HasColumnName("email_address");
builder.Property(e => e.ClientDepartment).HasColumnName("client_department");
builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
builder.Property(e => e.CompanyName).IsRequired().HasMaxLength(200).HasColumnName("company_name");
```

- [ ] **Step 6: Create the audit interceptor**

`src/CAS.SystemTemplate.Infrastructure/Persistence/Interceptors/AuditableEntityInterceptor.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Interceptors;

public sealed class AuditableEntityInterceptor(ICurrentUser currentUser, IDateTimeProvider clock)
    : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, ct);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null) return;

        var user = currentUser.UserId?.ToString() ?? "system";
        var now = clock.Now;

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = user;
            }

            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = user;
            }
        }
    }
}
```

- [ ] **Step 7: Verify**

```powershell
dotnet build src/CAS.SystemTemplate.Infrastructure
```

Expected: `Build succeeded`. The model itself is verified against a live database in Task 8, once the contexts are registered.

- [ ] **Step 8: Commit**

```bash
git add src/CAS.SystemTemplate.Infrastructure
git commit -m "feat(infrastructure): add dbcontexts, entity configurations, and audit interceptor"
```

---

### Task 6: Repositories, unit of work, query execution

**Files:**
- Create: `Persistence/Repositories/GenericRepository.cs`, `Persistence/Repositories/UserAccessRepository.cs`, `Persistence/UnitOfWork/UnitOfWork.cs`, `Persistence/QueryExecutor.cs`, `Persistence/DataTableBuilder.cs`

**Interfaces:**
- Consumes: Task 4's `IGenericRepository<T>`, `IUnitOfWork`, `IQueryExecutor`, `IDataTableBuilder`, `IUserAccessRepository`; Task 5's `CurrentApplicationDbContext`.
- Produces: concrete `GenericRepository<T>`, `UnitOfWork`, `QueryExecutor`, `DataTableBuilder` — registered in Task 7 and consumed by every service from Task 9 onward.

- [ ] **Step 1: Implement the generic repository**

`src/CAS.SystemTemplate.Infrastructure/Persistence/Repositories/GenericRepository.cs`:

```csharp
using System.Linq.Expressions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Repositories;

public class GenericRepository<T>(DbContext context) : IGenericRepository<T> where T : class
{
    private readonly DbSet<T> _dbSet = context.Set<T>();

    public async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await _dbSet.FindAsync([id], ct);

    public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) =>
        await _dbSet.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
        await _dbSet.AsNoTracking().Where(predicate).ToListAsync(ct);

    public Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
        _dbSet.AsNoTracking().AnyAsync(predicate, ct);

    public IQueryable<T> Query() => _dbSet.AsNoTracking();

    public async Task AddAsync(T entity, CancellationToken ct = default) =>
        await _dbSet.AddAsync(entity, ct);

    public void Update(T entity) => _dbSet.Update(entity);

    public void Remove(T entity) => _dbSet.Remove(entity);
}
```

- [ ] **Step 2: Implement the unit of work**

`src/CAS.SystemTemplate.Infrastructure/Persistence/UnitOfWork/UnitOfWork.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using CAS.SystemTemplate.Infrastructure.Persistence.Repositories;

namespace CAS.SystemTemplate.Infrastructure.Persistence.UnitOfWork;

public sealed class UnitOfWork(CurrentApplicationDbContext db, IUserAccessRepository userAccess)
    : IUnitOfWork
{
    private readonly Dictionary<Type, object> _repositories = [];

    public IUserAccessRepository UserAccess { get; } = userAccess;

    public IGenericRepository<T> Repository<T>() where T : class
    {
        if (_repositories.TryGetValue(typeof(T), out var existing))
            return (IGenericRepository<T>)existing;

        var repository = new GenericRepository<T>(db);
        _repositories[typeof(T)] = repository;
        return repository;
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken ct = default)
    {
        // The execution strategy owns the retry loop, so the transaction is opened
        // inside it — reopening on retry is the whole point.
        var strategy = db.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await action();
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        });
    }
}
```

The DbContext is not disposed here: the DI container owns its lifetime.

- [ ] **Step 3: Implement the query executor**

`src/CAS.SystemTemplate.Infrastructure/Persistence/QueryExecutor.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence;

public sealed class QueryExecutor : IQueryExecutor
{
    public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default) =>
        query.ToListAsync(ct);

    public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default) =>
        query.CountAsync(ct);

    public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default) =>
        query.FirstOrDefaultAsync(ct);
}
```

- [ ] **Step 4: Implement the DataTable builder**

`src/CAS.SystemTemplate.Infrastructure/Persistence/DataTableBuilder.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Extensions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using Mapster;

namespace CAS.SystemTemplate.Infrastructure.Persistence;

public sealed class DataTableBuilder(IQueryExecutor executor) : IDataTableBuilder
{
    public async Task<DataTableResponse<TDto>> BuildAsync<TEntity, TDto>(
        IQueryable<TEntity> source,
        DataTableRequest request,
        DataTableOptions options,
        CancellationToken ct = default)
    {
        var recordsTotal = await executor.CountAsync(source, ct);

        var filtered = source.ApplySearch(request, options);
        var recordsFiltered = await executor.CountAsync(filtered, ct);

        var page = filtered
            .ApplySort(request, options)
            .ApplyPaging(request)
            .ProjectToType<TDto>();

        var data = await executor.ToListAsync(page, ct);

        return new DataTableResponse<TDto>
        {
            Draw = request.Draw,
            RecordsTotal = recordsTotal,
            RecordsFiltered = recordsFiltered,
            Data = data
        };
    }
}
```

`ProjectToType` builds a `Select` in the expression tree, so only the projected columns leave SQL Server.

Add Mapster to Infrastructure:

```powershell
dotnet add src/CAS.SystemTemplate.Infrastructure package Mapster --version 7.4.0
```

- [ ] **Step 5: Implement the user access repository**

`src/CAS.SystemTemplate.Infrastructure/Persistence/Repositories/UserAccessRepository.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Features.Authentication;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Repositories;

public sealed class UserAccessRepository(CurrentApplicationDbContext db) : IUserAccessRepository
{
    public async Task<UserDto?> GetLoggedUserAsync(int userId, CancellationToken ct = default)
    {
        return await (
            from user in db.VwCombinedUserInformations.AsNoTracking()
            join access in db.UserAccesses.AsNoTracking() on user.UserId equals access.UserId
            join accessType in db.UserAccessTypes.AsNoTracking()
                on access.UserAccessId equals accessType.Id
            where user.UserId == userId && access.IsActive
            select new UserDto
            {
                UserId = user.UserId,
                ReferenceId = user.UserReferenceId,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.UserEmail,
                DepartmentId = user.DepartmentId,
                UserAccessId = access.UserAccessId,
                AccessType = accessType.AccessType
            }).FirstOrDefaultAsync(ct);
    }

    public async Task<List<UserSystemMenuDto>> GetUserMenusAsync(int userId, CancellationToken ct = default)
    {
        var flat = await (
            from access in db.UserAccesses.AsNoTracking()
            join menu in db.SystemMenus.AsNoTracking()
                on access.UserAccessId equals menu.UserAccessTypeId
            where access.UserId == userId && access.IsActive
            orderby menu.OrderBy ?? int.MaxValue, menu.MenuName
            select new UserSystemMenuDto
            {
                MenuId = menu.Id,
                MenuName = menu.MenuName,
                Path = menu.MenuPath,
                Icon = menu.MenuIcon,
                ParentId = menu.ParentId,
                IsParent = menu.IsParent,
                IsSubParent = menu.IsSubParent
            }).ToListAsync(ct);

        // Nest children under parents; a menu whose ParentId matches no row stays top-level
        // so a misconfigured menu row is still reachable rather than silently invisible.
        var byId = flat.ToDictionary(m => m.MenuId);

        foreach (var menu in flat.Where(m => m.ParentId is not null))
            if (byId.TryGetValue(menu.ParentId!.Value, out var parent))
                parent.SubMenus.Add(menu);

        return flat
            .Where(m => m.ParentId is null || !byId.ContainsKey(m.ParentId.Value))
            .ToList();
    }

    public async Task<List<string>> GetUserMenuPathsAsync(int userId, CancellationToken ct = default)
    {
        return await (
            from access in db.UserAccesses.AsNoTracking()
            join menu in db.SystemMenus.AsNoTracking()
                on access.UserAccessId equals menu.UserAccessTypeId
            where access.UserId == userId && access.IsActive
            select menu.MenuPath).Distinct().ToListAsync(ct);
    }
}
```

- [ ] **Step 6: Verify**

```powershell
dotnet build CAS.SystemTemplate.Web.sln
```

Expected: `Build succeeded`.

- [ ] **Step 7: Commit**

```bash
git add src/CAS.SystemTemplate.Infrastructure
git commit -m "feat(infrastructure): add generic repository, unit of work, query executor, datatable builder"
```

---

### Task 7: Identity, clock, settings, and Infrastructure DI

**Files:**
- Create: `Identity/DbManagerCryptoService.cs`, `Identity/CurrentApplicationConnectionStringResolver.cs`, `Identity/CurrentUser.cs`, `Services/DateTimeProvider.cs`, `Services/ApplicationSettingsService.cs`, `DependencyInjection.cs`

**Interfaces:**
- Consumes: Task 4's `ICurrentUser`, `IDateTimeProvider`, `IApplicationSettingsService`; Task 5's contexts and interceptor; Task 6's implementations.
- Produces: `AddInfrastructure(IConfiguration)` — the single call Task 8's `Program.cs` makes, registering both contexts, the resolver, the interceptor, and all Infrastructure services.

- [ ] **Step 1: Implement the crypto service**

`src/CAS.SystemTemplate.Infrastructure/Identity/DbManagerCryptoService.cs`:

```csharp
using System.Security.Cryptography;
using System.Text;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

namespace CAS.SystemTemplate.Infrastructure.Identity;

public sealed class DbManagerCryptoService(SuperApplicationDbContext dbContext)
{
    private const string Prefix = "ENC:";
    private const string KeySettingName = "DbManagerEncryptionKey";

    // Lazy so resolving the service does not hit the database until a crypto
    // operation actually needs the key.
    private readonly Lazy<byte[]> _key = new(() => LoadKey(dbContext));

    public string Encrypt(string plaintext)
    {
        using var aes = Aes.Create();
        aes.Key = _key.Value;
        aes.GenerateIV();

        using var encryptor = aes.CreateEncryptor();
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var ciphertextBytes = encryptor.TransformFinalBlock(plaintextBytes, 0, plaintextBytes.Length);

        var combined = new byte[16 + ciphertextBytes.Length];
        Buffer.BlockCopy(aes.IV, 0, combined, 0, 16);
        Buffer.BlockCopy(ciphertextBytes, 0, combined, 16, ciphertextBytes.Length);

        return Prefix + Convert.ToBase64String(combined);
    }

    public string Decrypt(string ciphertext)
    {
        if (!ciphertext.StartsWith(Prefix, StringComparison.Ordinal))
            throw new ArgumentException("Value is not an encrypted string.");

        var combined = Convert.FromBase64String(ciphertext[Prefix.Length..]);
        if (combined.Length < 17)
            throw new ArgumentException("Encrypted value is too short to be valid.");

        using var aes = Aes.Create();
        aes.Key = _key.Value;
        aes.IV = combined[..16];

        using var decryptor = aes.CreateDecryptor();
        var decrypted = decryptor.TransformFinalBlock(combined, 16, combined.Length - 16);
        return Encoding.UTF8.GetString(decrypted);
    }

    public string DecryptIfEncrypted(string value)
    {
        if (value.StartsWith(Prefix, StringComparison.Ordinal))
            value = Decrypt(value);

        // Tolerate values seeded with surrounding quotes; SqlClient rejects them as malformed.
        return value.Trim('"');
    }

    private static byte[] LoadKey(SuperApplicationDbContext dbContext)
    {
        var keyBase64 = dbContext.ApplicationSettings
            .Where(x => x.Name == KeySettingName && x.IsActive)
            .Select(x => x.Value)
            .FirstOrDefault()
            ?? throw new InvalidOperationException(
                $"{KeySettingName} is not configured in the application_settings table.");

        var key = Convert.FromBase64String(keyBase64);
        if (key.Length != 32)
            throw new InvalidOperationException($"{KeySettingName} must decode to exactly 32 bytes.");

        return key;
    }
}
```

- [ ] **Step 2: Implement the connection string resolver**

`src/CAS.SystemTemplate.Infrastructure/Identity/CurrentApplicationConnectionStringResolver.cs`:

```csharp
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Identity;

/// <summary>
/// Resolves the CurrentApplication connection string at startup. It is stored
/// AES-encrypted in the super application's database_connections table rather than
/// in appsettings, so it must be fetched before the host is built.
/// </summary>
public static class CurrentApplicationConnectionStringResolver
{
    // init-project.mjs rewrites this literal.
    public const string ConnectionName = "System_Template";

    public static string Resolve(string superApplicationConnectionString)
    {
        // Runs before the DI container exists, so dependencies are constructed by hand.
        var options = new DbContextOptionsBuilder<SuperApplicationDbContext>()
            .UseSqlServer(superApplicationConnectionString)
            .Options;

        using var dbContext = new SuperApplicationDbContext(options);

        var encrypted = dbContext.DatabaseConnections
            .Where(x => x.ConnectionName == ConnectionName && x.IsActive)
            .OrderByDescending(x => x.Id)
            .Select(x => x.EncryptedConnectionString)
            .FirstOrDefault()
            ?? throw new InvalidOperationException(
                $"No active '{ConnectionName}' entry found in the database_connections table.");

        return new DbManagerCryptoService(dbContext).DecryptIfEncrypted(encrypted);
    }
}
```

- [ ] **Step 3: Implement the current user**

`src/CAS.SystemTemplate.Infrastructure/Identity/CurrentUser.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace CAS.SystemTemplate.Infrastructure.Identity;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private readonly Lazy<IReadOnlyCollection<string>> _permissions = new(() =>
    {
        var raw = accessor.HttpContext?.User.FindFirst("permissions")?.Value;

        return string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    });

    public int? UserId =>
        int.TryParse(accessor.HttpContext?.User.FindFirst("user_id")?.Value, out var id) ? id : null;

    public string? Email => accessor.HttpContext?.User.FindFirst("email")?.Value;

    public IReadOnlyCollection<string> Permissions => _permissions.Value;

    public bool HasPermission(string permission) =>
        Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
}
```

- [ ] **Step 4: Implement the clock and settings services**

`src/CAS.SystemTemplate.Infrastructure/Services/DateTimeProvider.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;

namespace CAS.SystemTemplate.Infrastructure.Services;

public sealed class DateTimeProvider : IDateTimeProvider
{
    private static readonly TimeZoneInfo PhilippineTime = ResolveTimeZone();

    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, PhilippineTime);
    public DateOnly Today => DateOnly.FromDateTime(Now);

    private static TimeZoneInfo ResolveTimeZone()
    {
        // .NET on Windows accepts IANA ids via ICU, but a machine with ICU disabled
        // still needs the Windows id.
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Singapore Standard Time"); }
    }
}
```

`src/CAS.SystemTemplate.Infrastructure/Services/ApplicationSettingsService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Infrastructure.Identity;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

namespace CAS.SystemTemplate.Infrastructure.Services;

public sealed class ApplicationSettingsService(
    SuperApplicationDbContext db,
    DbManagerCryptoService crypto) : IApplicationSettingsService
{
    public string? GetValue(string name)
    {
        var value = db.ApplicationSettings
            .Where(x => x.Name == name && x.IsActive)
            .Select(x => x.Value)
            .FirstOrDefault();

        return value is null ? null : crypto.DecryptIfEncrypted(value);
    }

    public string GetRequiredValue(string name) =>
        GetValue(name)
        ?? throw new InvalidOperationException(
            $"'{name}' is not configured in the application_settings table.");
}
```

- [ ] **Step 5: Create the Infrastructure DI entry point**

`src/CAS.SystemTemplate.Infrastructure/DependencyInjection.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Infrastructure.Identity;
using CAS.SystemTemplate.Infrastructure.Persistence;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using CAS.SystemTemplate.Infrastructure.Persistence.Interceptors;
using CAS.SystemTemplate.Infrastructure.Persistence.Repositories;
using CAS.SystemTemplate.Infrastructure.Persistence.UnitOfWork;
using CAS.SystemTemplate.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.SystemTemplate.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        // The only secret in configuration. Everything else is resolved from the
        // super application database at runtime.
        var superConnectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddHttpContextAccessor();

        services.AddDbContext<SuperApplicationDbContext>(options =>
            options.UseSqlServer(superConnectionString));

        var currentConnectionString =
            CurrentApplicationConnectionStringResolver.Resolve(superConnectionString);

        services.AddScoped<AuditableEntityInterceptor>();

        services.AddDbContext<CurrentApplicationDbContext>((provider, options) =>
            options
                .UseSqlServer(currentConnectionString, sql => sql.EnableRetryOnFailure())
                .AddInterceptors(provider.GetRequiredService<AuditableEntityInterceptor>()));

        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        services.AddScoped<DbManagerCryptoService>();
        services.AddScoped<IApplicationSettingsService, ApplicationSettingsService>();

        services.AddScoped<IQueryExecutor, QueryExecutor>();
        services.AddScoped<IDataTableBuilder, DataTableBuilder>();
        services.AddScoped<IUserAccessRepository, UserAccessRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
```

- [ ] **Step 6: Verify**

```powershell
dotnet build CAS.SystemTemplate.Web.sln
```

Expected: `Build succeeded`.

- [ ] **Step 7: Commit**

```bash
git add src/CAS.SystemTemplate.Infrastructure
git commit -m "feat(infrastructure): add identity, clock, settings services, and DI composition"
```

---

### Task 8: Web.Server foundation — composition, middleware, first live response

**Files:**
- Create: `Extensions/ServiceCollectionExtensions.cs`, `Extensions/ApplicationBuilderExtensions.cs`, `Middleware/ExceptionHandlingMiddleware.cs`, `Controllers/ApiControllerBase.cs`, `Controllers/HealthController.cs`
- Modify: `Program.cs`, `appsettings.json`, `appsettings.Development.json`

**Interfaces:**
- Consumes: `AddApplication()` (Task 4), `AddInfrastructure(configuration)` (Task 7), the exception types (Task 3), `ApiResponses` (Task 3).
- Produces: a running API; `ApiControllerBase` that Tasks 9, 11, and 12's controllers inherit; `GET /api/health` returning the envelope.

- [ ] **Step 1: Write the exception middleware**

`src/CAS.SystemTemplate.Web.Server/Middleware/ExceptionHandlingMiddleware.cs`:

```csharp
using System.Text.Json;
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Web.Server.Middleware;

public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            await HandleAsync(context, exception);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        var (status, response) = exception switch
        {
            NotFoundException e => (StatusCodes.Status404NotFound, ApiResponses.Fail(e.Message)),
            ValidationException e => (StatusCodes.Status400BadRequest, ApiResponses.Fail(e.Message, e.Errors)),
            ForbiddenException e => (StatusCodes.Status403Forbidden, ApiResponses.Fail(e.Message)),
            ConflictException e => (StatusCodes.Status409Conflict, ApiResponses.Fail(e.Message)),
            _ => (StatusCodes.Status500InternalServerError,
                  ApiResponses.Fail("An unexpected error occurred. Reference: " + context.TraceIdentifier))
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception on {Method} {Path} ({TraceId})",
                context.Request.Method, context.Request.Path, context.TraceIdentifier);
        else
            logger.LogWarning("{ExceptionType} on {Method} {Path}: {Message}",
                exception.GetType().Name, context.Request.Method, context.Request.Path, exception.Message);

        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";

        await context.Response.WriteAsync(JsonSerializer.Serialize(response,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}
```

The 500 branch returns a trace id and nothing else — the detail goes to the log, not to the caller.

- [ ] **Step 2: Write the controller base and health endpoint**

`src/CAS.SystemTemplate.Web.Server/Controllers/ApiControllerBase.cs`:

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[ApiController]
[Authorize]
public abstract class ApiControllerBase : ControllerBase;
```

`src/CAS.SystemTemplate.Web.Server/Controllers/HealthController.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/health")]
public class HealthController(IDateTimeProvider clock) : ApiControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public ActionResult<ApiResponse<object>> Get() =>
        Ok(ApiResponses.Ok<object>(new { status = "ok", serverTime = clock.Now }));

    /// <summary>Deliberately throws, so the error envelope can be verified end to end.</summary>
    [HttpGet("boom")]
    [AllowAnonymous]
    public ActionResult Boom() => throw new NotImplementedException("verification only");
}
```

Remove `/api/health/boom` in Task 13 — it exists to prove the middleware works.

- [ ] **Step 3: Write the service registration extension**

`src/CAS.SystemTemplate.Web.Server/Extensions/ServiceCollectionExtensions.cs`:

```csharp
using System.Text.Json.Serialization;
using Microsoft.IdentityModel.Tokens;

namespace CAS.SystemTemplate.Web.Server.Extensions;

public static class ServiceCollectionExtensions
{
    public const string CorsPolicy = "AllowSpaClient";

    public static IServiceCollection AddWebServer(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers(options =>
            {
                // Keeps non-nullable strings from being treated as implicitly [Required],
                // so optional DTO fields can be null.
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
                options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
            });

        services.AddAuthentication("Bearer")
            .AddJwtBearer("Bearer", options =>
            {
                options.Authority = configuration["Authentication:Authority"];
                options.RequireHttpsMetadata = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateAudience = true,
                    ValidAudience = configuration["Authentication:Audience"]
                };
            });

        services.AddAuthorization();

        services.AddCors(options => options.AddPolicy(CorsPolicy, policy =>
            policy.SetIsOriginAllowed(origin => new Uri(origin).Host == "localhost")
                  .AllowAnyHeader()
                  .AllowAnyMethod()));

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options => options.SwaggerDoc("v1",
            new Microsoft.OpenApi.Models.OpenApiInfo { Title = "CAS System Template API", Version = "v1" }));

        return services;
    }
}
```

- [ ] **Step 4: Write the pipeline extension**

`src/CAS.SystemTemplate.Web.Server/Extensions/ApplicationBuilderExtensions.cs`:

```csharp
using CAS.SystemTemplate.Web.Server.Middleware;

namespace CAS.SystemTemplate.Web.Server.Extensions;

public static class ApplicationBuilderExtensions
{
    public static WebApplication UseWebServerPipeline(this WebApplication app)
    {
        // First in the pipeline, so it catches everything downstream including MVC filters.
        app.UseMiddleware<ExceptionHandlingMiddleware>();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();
        app.UseRouting();

        // CORS must precede authentication.
        app.UseCors(ServiceCollectionExtensions.CorsPolicy);
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
        app.MapFallbackToFile("/index.html");

        return app;
    }
}
```

- [ ] **Step 5: Rewrite Program.cs**

`src/CAS.SystemTemplate.Web.Server/Program.cs`, replacing the template's generated content entirely:

```csharp
using CAS.SystemTemplate.Application;
using CAS.SystemTemplate.Infrastructure;
using CAS.SystemTemplate.Web.Server.Extensions;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddWebServer(builder.Configuration);

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseWebServerPipeline();

app.Run();
```

- [ ] **Step 6: Write the configuration files**

`src/CAS.SystemTemplate.Web.Server/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": ""
  },
  "Authentication": {
    "Authority": "https://system.onecoredevit.com/cas/services/identity_server",
    "Audience": "CoreAgileSystem"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft.AspNetCore": "Warning",
        "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
      }
    },
    "WriteTo": [
      { "Name": "Console" },
      {
        "Name": "File",
        "Args": {
          "path": "logs/log-.txt",
          "rollingInterval": "Day",
          "retainedFileCountLimit": 14
        }
      }
    ]
  },
  "AllowedHosts": "*"
}
```

Add the file sink:

```powershell
dotnet add src/CAS.SystemTemplate.Web.Server package Serilog.Sinks.File --version 6.0.0
dotnet add src/CAS.SystemTemplate.Web.Server package Serilog.Sinks.Console --version 6.0.0
```

`appsettings.Development.json` carries only the local connection string, and `logs/` is already covered by the copied `.gitignore` — confirm it is, and add it if not.

- [ ] **Step 7: Verify the API starts and both envelopes are correct**

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
```

In a second shell:

```powershell
Invoke-RestMethod https://localhost:7001/api/health | ConvertTo-Json
```

Expected — success envelope, and `serverTime` in Philippine time, not UTC:

```json
{ "isSuccess": true, "message": "", "data": { "status": "ok", "serverTime": "2026-09-03T20:15:00" } }
```

```powershell
try { Invoke-RestMethod https://localhost:7001/api/health/boom } catch { $_.ErrorDetails.Message }
```

Expected — the 500 envelope with a trace reference and no stack trace:

```json
{ "isSuccess": false, "message": "An unexpected error occurred. Reference: 0HN..." }
```

Confirm the full exception, with stack trace, appears in the console log and in `logs/log-<date>.txt`.

- [ ] **Step 8: Verify the EF model against the real databases**

```powershell
dotnet ef dbcontext info --project src/CAS.SystemTemplate.Infrastructure --startup-project src/CAS.SystemTemplate.Web.Server --context CurrentApplicationDbContext
```

Expected: context information printed with no model errors. A failure here means a configuration in Task 5 disagrees with the database.

- [ ] **Step 9: Commit**

```bash
git add src/CAS.SystemTemplate.Web.Server
git commit -m "feat(api): compose host, add exception middleware, serilog, jwt, and health endpoint"
```

---

### Task 9: Categories reference module

**Files:**
- Create: `Application/Features/Categories/CategoryDtos.cs`, `ICategoryService.cs`, `CategoryService.cs`; `Web.Server/Controllers/CategoriesController.cs`

**Interfaces:**
- Consumes: `IUnitOfWork`, `IQueryExecutor` (Task 4); `ApiResponse`, `DropDownDto`, `NotFoundException`, `ConflictException` (Task 3); `Category` (Task 2); `ApiControllerBase` (Task 8).
- Produces: `ICategoryService` with `GetAllAsync`, `GetByIdAsync`, `GetDropDownAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`; `CategoryDto`, `CreateCategoryRequest`, `UpdateCategoryRequest` — all reused by Task 10's validators and Task 11's Items module.

- [ ] **Step 1: Create the DTOs**

`src/CAS.SystemTemplate.Application/Features/Categories/CategoryDtos.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Features.Categories;

public sealed record CategoryDto(
    int Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateCategoryRequest(string Name, string? Description);

public sealed record UpdateCategoryRequest(string Name, string? Description, bool IsActive);
```

- [ ] **Step 2: Create the service contract**

`src/CAS.SystemTemplate.Application/Features/Categories/ICategoryService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Categories;

public interface ICategoryService
{
    Task<ApiResponse<List<CategoryDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ApiResponse<CategoryDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default);
    Task<ApiResponse<CategoryDto>> CreateAsync(CreateCategoryRequest request, CancellationToken ct = default);
    Task<ApiResponse<CategoryDto>> UpdateAsync(int id, UpdateCategoryRequest request, CancellationToken ct = default);
    Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
```

- [ ] **Step 3: Implement the service**

`src/CAS.SystemTemplate.Application/Features/Categories/CategoryService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Mapster;

namespace CAS.SystemTemplate.Application.Features.Categories;

public sealed class CategoryService(IUnitOfWork unitOfWork, IQueryExecutor executor) : ICategoryService
{
    private IGenericRepository<Category> Repository => unitOfWork.Repository<Category>();

    public async Task<ApiResponse<List<CategoryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        var data = await executor.ToListAsync(
            Repository.Query().OrderBy(c => c.Name).ProjectToType<CategoryDto>(), ct);

        return ApiResponses.Ok(data);
    }

    public async Task<ApiResponse<CategoryDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var data = await executor.FirstOrDefaultAsync(
            Repository.Query().Where(c => c.Id == id).ProjectToType<CategoryDto>(), ct)
            ?? throw NotFoundException.For(nameof(Category), id);

        return ApiResponses.Ok(data);
    }

    public async Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default)
    {
        var data = await executor.ToListAsync(
            Repository.Query()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new DropDownDto(c.Id, c.Name)), ct);

        return ApiResponses.Ok(data);
    }

    public async Task<ApiResponse<CategoryDto>> CreateAsync(
        CreateCategoryRequest request, CancellationToken ct = default)
    {
        if (await Repository.ExistsAsync(c => c.Name == request.Name, ct))
            throw new ConflictException($"A category named '{request.Name}' already exists.");

        var category = new Category
        {
            Name = request.Name,
            Description = request.Description,
            IsActive = true
        };

        // CreatedAt/CreatedBy are stamped by AuditableEntityInterceptor.
        await Repository.AddAsync(category, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ApiResponses.Ok(category.Adapt<CategoryDto>(), "Category created.");
    }

    public async Task<ApiResponse<CategoryDto>> UpdateAsync(
        int id, UpdateCategoryRequest request, CancellationToken ct = default)
    {
        var category = await Repository.GetByIdAsync(id, ct)
            ?? throw NotFoundException.For(nameof(Category), id);

        if (await Repository.ExistsAsync(c => c.Name == request.Name && c.Id != id, ct))
            throw new ConflictException($"A category named '{request.Name}' already exists.");

        category.Name = request.Name;
        category.Description = request.Description;
        category.IsActive = request.IsActive;

        Repository.Update(category);
        await unitOfWork.SaveChangesAsync(ct);

        return ApiResponses.Ok(category.Adapt<CategoryDto>(), "Category updated.");
    }

    public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
    {
        var category = await Repository.GetByIdAsync(id, ct)
            ?? throw NotFoundException.For(nameof(Category), id);

        // Soft delete: rows are referenced by items and by historical records.
        category.IsActive = false;

        Repository.Update(category);
        await unitOfWork.SaveChangesAsync(ct);

        return ApiResponses.Ok("Category deactivated.");
    }
}
```

- [ ] **Step 4: Create the controller**

`src/CAS.SystemTemplate.Web.Server/Controllers/CategoriesController.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.Categories;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/categories")]
public class CategoriesController(ICategoryService service) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<CategoryDto>>>> GetAll(CancellationToken ct) =>
        Ok(await service.GetAllAsync(ct));

    [HttpGet("dropdown")]
    public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
        Ok(await service.GetDropDownAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> GetById(int id, CancellationToken ct) =>
        Ok(await service.GetByIdAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> Create(
        [FromBody] CreateCategoryRequest request, CancellationToken ct) =>
        Ok(await service.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> Update(
        int id, [FromBody] UpdateCategoryRequest request, CancellationToken ct) =>
        Ok(await service.UpdateAsync(id, request, ct));

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
        Ok(await service.DeleteAsync(id, ct));
}
```

Six actions, no `try/catch`, no `DbContext`, no manual timestamps.

- [ ] **Step 5: Create the tables**

Run against the development application database:

```sql
CREATE TABLE categories (
    id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_categories PRIMARY KEY,
    name         NVARCHAR(150)  NOT NULL,
    description  NVARCHAR(500)  NULL,
    is_active    BIT            NOT NULL CONSTRAINT DF_categories_is_active DEFAULT (1),
    created_at   DATETIME       NOT NULL,
    created_by   NVARCHAR(50)   NULL,
    updated_at   DATETIME       NULL,
    updated_by   NVARCHAR(50)   NULL
);
CREATE UNIQUE INDEX UX_categories_name ON categories (name);
```

This SQL is folded into `db/seed/002_reference_module.sql` in Task 13.

- [ ] **Step 6: Verify CRUD and the envelopes end to end**

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
```

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
$base = "https://localhost:7001/api/categories"

# Create
$created = Invoke-RestMethod -Method Post -Uri $base -Headers $headers `
  -ContentType "application/json" -Body '{"name":"Office Supplies","description":"Pens and paper"}'
$created | ConvertTo-Json -Depth 4
```

Expected: `isSuccess: true`, `message: "Category created."`, `data.id` populated, and **`data.createdAt` set to the current Philippine time** — proving the interceptor stamped it without any service code doing so.

```powershell
# Conflict
try {
  Invoke-RestMethod -Method Post -Uri $base -Headers $headers `
    -ContentType "application/json" -Body '{"name":"Office Supplies"}'
} catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `Conflict` (409) and `{"isSuccess":false,"message":"A category named 'Office Supplies' already exists."}`.

```powershell
# Not found
try { Invoke-RestMethod -Uri "$base/999999" -Headers $headers }
catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `NotFound` (404) and `"Category with id 999999 was not found."`.

```powershell
# Update, dropdown, soft delete
Invoke-RestMethod -Method Put -Uri "$base/$($created.data.id)" -Headers $headers `
  -ContentType "application/json" -Body '{"name":"Office Supplies","description":"Updated","isActive":true}'
Invoke-RestMethod -Uri "$base/dropdown" -Headers $headers | ConvertTo-Json
Invoke-RestMethod -Method Delete -Uri "$base/$($created.data.id)" -Headers $headers
Invoke-RestMethod -Uri "$base/dropdown" -Headers $headers | ConvertTo-Json
```

Expected: the update returns `updatedAt` newer than `createdAt`; the first dropdown contains the category; after the delete the second dropdown does **not**, while `GET /api/categories` still returns the row with `isActive: false`.

```powershell
# Unauthenticated
try { Invoke-RestMethod -Uri $base } catch { $_.Exception.Response.StatusCode }
```

Expected: `Unauthorized` (401).

- [ ] **Step 7: Commit**

```bash
git add src/CAS.SystemTemplate.Application src/CAS.SystemTemplate.Web.Server
git commit -m "feat(categories): add reference CRUD module"
```

---

### Task 10: Validation and permissions

**Files:**
- Create: `Application/Features/Categories/CategoryValidators.cs`, `Web.Server/Filters/ValidationFilter.cs`, `Web.Server/Authorization/HasPermissionAttribute.cs`
- Modify: `Web.Server/Extensions/ServiceCollectionExtensions.cs`, `Web.Server/Controllers/CategoriesController.cs`

**Interfaces:**
- Consumes: `ICurrentUser` (Task 4), `ValidationException`/`ForbiddenException` (Task 3), Task 9's request records and controller.
- Produces: `[HasPermission("...")]` for every later controller, and automatic validation for any request type with a registered `AbstractValidator<T>`.

- [ ] **Step 1: Write the validators**

`src/CAS.SystemTemplate.Application/Features/Categories/CategoryValidators.cs`:

```csharp
using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.Categories;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}
```

`AddValidatorsFromAssembly` in Task 4's `AddApplication()` already registers these, so no registration line is needed.

- [ ] **Step 2: Write the validation filter**

`src/CAS.SystemTemplate.Web.Server/Filters/ValidationFilter.cs`:

```csharp
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using AppValidationException = CAS.SystemTemplate.Application.Common.Exceptions.ValidationException;

namespace CAS.SystemTemplate.Web.Server.Filters;

/// <summary>Validates every action argument that has a registered validator, so no
/// controller or service needs to ask.</summary>
public sealed class ValidationFilter(IServiceProvider provider) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (provider.GetService(validatorType) is not IValidator validator) continue;

            var contextType = typeof(ValidationContext<>).MakeGenericType(argument.GetType());
            var validationContext = (IValidationContext)Activator.CreateInstance(contextType, argument)!;

            var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);

            if (!result.IsValid)
                throw new AppValidationException(result.ToDictionary());
        }

        await next();
    }
}
```

The `using` alias is deliberate: FluentValidation ships its own `ValidationException`, and the middleware maps ours.

- [ ] **Step 3: Write the permission attribute**

`src/CAS.SystemTemplate.Web.Server/Authorization/HasPermissionAttribute.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CAS.SystemTemplate.Web.Server.Authorization;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class HasPermissionAttribute(string permission) : Attribute, IFilterFactory
{
    public bool IsReusable => false;

    public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) =>
        new PermissionFilter(serviceProvider.GetRequiredService<ICurrentUser>(), permission);
}

internal sealed class PermissionFilter(ICurrentUser currentUser, string permission) : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (!currentUser.HasPermission(permission))
            throw new ForbiddenException($"Missing permission '{permission}'.");
    }
}
```

Throwing rather than short-circuiting keeps every failure shape in one place — the middleware.

- [ ] **Step 4: Register the filter**

In `ServiceCollectionExtensions.AddWebServer`, change the `AddControllers` call to register the filter globally:

```csharp
services.AddControllers(options =>
    {
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        options.Filters.Add<Filters.ValidationFilter>();
    })
```

Add the using: `using CAS.SystemTemplate.Web.Server.Filters;` — or reference it fully as above.

- [ ] **Step 5: Apply permissions to the Categories controller**

Add to `CategoriesController`, one attribute per action:

```csharp
[HttpGet]
[HasPermission("category.view")]
public async Task<ActionResult<ApiResponse<List<CategoryDto>>>> GetAll(CancellationToken ct) =>
    Ok(await service.GetAllAsync(ct));
```

Apply `category.view` to `GetAll`, `GetById`, and `GetDropDown`; `category.create` to `Create`; `category.edit` to `Update`; `category.delete` to `Delete`. Add `using CAS.SystemTemplate.Web.Server.Authorization;`.

- [ ] **Step 6: Verify validation and permissions**

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
```

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
try {
  Invoke-RestMethod -Method Post -Uri "https://localhost:7001/api/categories" -Headers $headers `
    -ContentType "application/json" -Body '{"name":"","description":null}'
} catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `BadRequest` (400) with the field-keyed errors object:

```json
{"isSuccess":false,"message":"One or more validation errors occurred.","errors":{"Name":["'Name' must not be empty."]}}
```

```powershell
Invoke-RestMethod -Uri "https://localhost:7001/api/categories" -Headers $headers
```

Expected: if the token's `permissions` claim contains `category.view`, a 200 envelope. If it does not, `Forbidden` (403) with `"Missing permission 'category.view'."` — **either result verifies the filter**; note which one you got and why, by decoding the token's `permissions` claim at jwt.io.

- [ ] **Step 7: Commit**

```bash
git add src/CAS.SystemTemplate.Application src/CAS.SystemTemplate.Web.Server
git commit -m "feat(api): add automatic validation and permission enforcement"
```

---

### Task 11: Items module and server-side DataTable

**Files:**
- Create: `Application/Features/Items/ItemDtos.cs`, `ItemValidators.cs`, `IItemService.cs`, `ItemService.cs`; `Web.Server/Controllers/ItemsController.cs`

**Interfaces:**
- Consumes: `IDataTableBuilder`, `IUnitOfWork`, `IQueryExecutor` (Task 4); `DataTableRequest`, `DataTableOptions`, `DataTableResponse<T>` (Task 3); `Item`, `Category`, `ItemStatus` (Task 2); `[HasPermission]` (Task 10).
- Produces: `IItemService` with `GetTableAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`; `ItemDto`, `CreateItemRequest`, `UpdateItemRequest` — the shapes Plan 2's client types are generated from.

- [ ] **Step 1: Create the DTOs**

`src/CAS.SystemTemplate.Application/Features/Items/ItemDtos.cs`:

```csharp
using CAS.SystemTemplate.Domain.Enums;

namespace CAS.SystemTemplate.Application.Features.Items;

public sealed record ItemDto(
    int Id,
    string Name,
    string? Description,
    int CategoryId,
    string CategoryName,
    decimal UnitPrice,
    int Quantity,
    ItemStatus Status,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record CreateItemRequest(
    string Name, string? Description, int CategoryId, decimal UnitPrice, int Quantity, ItemStatus Status);

public sealed record UpdateItemRequest(
    string Name, string? Description, int CategoryId, decimal UnitPrice, int Quantity,
    ItemStatus Status, bool IsActive);
```

`CategoryName` maps from `Item.Category.Name` — Mapster flattens `Category.Name` to `CategoryName` by convention, and `ProjectToType` turns it into a SQL join.

- [ ] **Step 2: Create the validators**

`src/CAS.SystemTemplate.Application/Features/Items/ItemValidators.cs`:

```csharp
using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.Items;

public sealed class CreateItemRequestValidator : AbstractValidator<CreateItemRequest>
{
    public CreateItemRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.CategoryId).GreaterThan(0);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class UpdateItemRequestValidator : AbstractValidator<UpdateItemRequest>
{
    public UpdateItemRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.CategoryId).GreaterThan(0);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Status).IsInEnum();
    }
}
```

- [ ] **Step 3: Create the service contract**

`src/CAS.SystemTemplate.Application/Features/Items/IItemService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Items;

public interface IItemService
{
    Task<ApiResponse<DataTableResponse<ItemDto>>> GetTableAsync(
        DataTableRequest request, int? categoryId, CancellationToken ct = default);
    Task<ApiResponse<ItemDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ApiResponse<ItemDto>> CreateAsync(CreateItemRequest request, CancellationToken ct = default);
    Task<ApiResponse<ItemDto>> UpdateAsync(int id, UpdateItemRequest request, CancellationToken ct = default);
    Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
```

- [ ] **Step 4: Implement the service**

`src/CAS.SystemTemplate.Application/Features/Items/ItemService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Mapster;

namespace CAS.SystemTemplate.Application.Features.Items;

public sealed class ItemService(
    IUnitOfWork unitOfWork,
    IQueryExecutor executor,
    IDataTableBuilder dataTable) : IItemService
{
    private IGenericRepository<Item> Repository => unitOfWork.Repository<Item>();

    /// <summary>Server-owned. These names reach Dynamic LINQ, so they never come from the client.</summary>
    private static readonly DataTableOptions TableOptions = new()
    {
        DefaultSortColumn = "Name",
        SortableColumns = ["Name", "UnitPrice", "Quantity", "Status", "CreatedAt"],
        SearchableColumns = ["Name", "Description", "Category.Name"]
    };

    public async Task<ApiResponse<DataTableResponse<ItemDto>>> GetTableAsync(
        DataTableRequest request, int? categoryId, CancellationToken ct = default)
    {
        var query = Repository.Query();

        if (categoryId is > 0)
            query = query.Where(i => i.CategoryId == categoryId);

        var result = await dataTable.BuildAsync<Item, ItemDto>(query, request, TableOptions, ct);
        return ApiResponses.Ok(result);
    }

    public async Task<ApiResponse<ItemDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var data = await executor.FirstOrDefaultAsync(
            Repository.Query().Where(i => i.Id == id).ProjectToType<ItemDto>(), ct)
            ?? throw NotFoundException.For(nameof(Item), id);

        return ApiResponses.Ok(data);
    }

    public async Task<ApiResponse<ItemDto>> CreateAsync(
        CreateItemRequest request, CancellationToken ct = default)
    {
        await EnsureCategoryExistsAsync(request.CategoryId, ct);

        var item = new Item
        {
            Name = request.Name,
            Description = request.Description,
            CategoryId = request.CategoryId,
            UnitPrice = request.UnitPrice,
            Quantity = request.Quantity,
            Status = request.Status,
            IsActive = true
        };

        await Repository.AddAsync(item, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ApiResponses.Ok(await ReadAsync(item.Id, ct), "Item created.");
    }

    public async Task<ApiResponse<ItemDto>> UpdateAsync(
        int id, UpdateItemRequest request, CancellationToken ct = default)
    {
        var item = await Repository.GetByIdAsync(id, ct)
            ?? throw NotFoundException.For(nameof(Item), id);

        await EnsureCategoryExistsAsync(request.CategoryId, ct);

        item.Name = request.Name;
        item.Description = request.Description;
        item.CategoryId = request.CategoryId;
        item.UnitPrice = request.UnitPrice;
        item.Quantity = request.Quantity;
        item.Status = request.Status;
        item.IsActive = request.IsActive;

        Repository.Update(item);
        await unitOfWork.SaveChangesAsync(ct);

        return ApiResponses.Ok(await ReadAsync(id, ct), "Item updated.");
    }

    public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
    {
        var item = await Repository.GetByIdAsync(id, ct)
            ?? throw NotFoundException.For(nameof(Item), id);

        item.IsActive = false;

        Repository.Update(item);
        await unitOfWork.SaveChangesAsync(ct);

        return ApiResponses.Ok("Item deactivated.");
    }

    private async Task EnsureCategoryExistsAsync(int categoryId, CancellationToken ct)
    {
        if (!await unitOfWork.Repository<Category>().ExistsAsync(c => c.Id == categoryId && c.IsActive, ct))
            throw new ConflictException($"Category {categoryId} does not exist or is inactive.");
    }

    // Re-reads through the projection so CategoryName is populated from the join
    // rather than guessed from the tracked entity.
    private async Task<ItemDto> ReadAsync(int id, CancellationToken ct) =>
        await executor.FirstOrDefaultAsync(
            Repository.Query().Where(i => i.Id == id).ProjectToType<ItemDto>(), ct)
        ?? throw NotFoundException.For(nameof(Item), id);
}
```

- [ ] **Step 5: Create the controller**

`src/CAS.SystemTemplate.Web.Server/Controllers/ItemsController.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.Items;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/items")]
public class ItemsController(IItemService service) : ApiControllerBase
{
    [HttpPost("table")]
    [HasPermission("item.view")]
    public async Task<ActionResult<ApiResponse<DataTableResponse<ItemDto>>>> GetTable(
        [FromBody] DataTableRequest request, [FromQuery] int? categoryId, CancellationToken ct) =>
        Ok(await service.GetTableAsync(request, categoryId, ct));

    [HttpGet("{id:int}")]
    [HasPermission("item.view")]
    public async Task<ActionResult<ApiResponse<ItemDto>>> GetById(int id, CancellationToken ct) =>
        Ok(await service.GetByIdAsync(id, ct));

    [HttpPost]
    [HasPermission("item.create")]
    public async Task<ActionResult<ApiResponse<ItemDto>>> Create(
        [FromBody] CreateItemRequest request, CancellationToken ct) =>
        Ok(await service.CreateAsync(request, ct));

    [HttpPut("{id:int}")]
    [HasPermission("item.edit")]
    public async Task<ActionResult<ApiResponse<ItemDto>>> Update(
        int id, [FromBody] UpdateItemRequest request, CancellationToken ct) =>
        Ok(await service.UpdateAsync(id, request, ct));

    [HttpDelete("{id:int}")]
    [HasPermission("item.delete")]
    public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
        Ok(await service.DeleteAsync(id, ct));
}
```

`POST /api/items/table` rather than `GET` because the request is a body, matching how the client's `DataTable` will call it.

- [ ] **Step 6: Create the table**

```sql
CREATE TABLE items (
    id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_items PRIMARY KEY,
    name         NVARCHAR(200)  NOT NULL,
    description  NVARCHAR(1000) NULL,
    category_id  INT            NOT NULL,
    unit_price   DECIMAL(18,2)  NOT NULL CONSTRAINT DF_items_unit_price DEFAULT (0),
    quantity     INT            NOT NULL CONSTRAINT DF_items_quantity DEFAULT (0),
    status       INT            NOT NULL CONSTRAINT DF_items_status DEFAULT (1),
    is_active    BIT            NOT NULL CONSTRAINT DF_items_is_active DEFAULT (1),
    created_at   DATETIME       NOT NULL,
    created_by   NVARCHAR(50)   NULL,
    updated_at   DATETIME       NULL,
    updated_by   NVARCHAR(50)   NULL,
    CONSTRAINT FK_items_categories FOREIGN KEY (category_id) REFERENCES categories (id)
);
CREATE INDEX IX_items_category_id ON items (category_id);
```

- [ ] **Step 7: Verify paging, sorting, search, and the FK guard**

Seed a few rows first:

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
$cat = (Invoke-RestMethod -Method Post -Uri "https://localhost:7001/api/categories" -Headers $headers `
  -ContentType "application/json" -Body '{"name":"Stationery"}').data

1..25 | ForEach-Object {
  Invoke-RestMethod -Method Post -Uri "https://localhost:7001/api/items" -Headers $headers `
    -ContentType "application/json" `
    -Body (@{ name = "Item $_"; categoryId = $cat.id; unitPrice = $_; quantity = $_; status = 2 } | ConvertTo-Json)
} | Out-Null
```

```powershell
$body = '{"draw":1,"start":0,"length":10,"sortColumn":"UnitPrice","sortDirection":"desc"}'
$page = Invoke-RestMethod -Method Post -Uri "https://localhost:7001/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $body
$page.data.recordsTotal; $page.data.data.Count; $page.data.data[0].unitPrice; $page.data.data[0].categoryName
```

Expected: `recordsTotal` 25, exactly `10` rows returned, first row's `unitPrice` is `25`, and `categoryName` is `"Stationery"` — proving paging, sorting, and the projection's join all work server-side.

```powershell
# Search
$search = '{"draw":1,"start":0,"length":10,"search":"Item 1"}'
(Invoke-RestMethod -Method Post -Uri "https://localhost:7001/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $search).data.recordsFiltered
```

Expected: `11` — `Item 1` plus `Item 10` through `Item 19` — and `recordsTotal` still `25`.

```powershell
# Sort-column injection is ignored, not executed
$evil = '{"draw":1,"start":0,"length":5,"sortColumn":"Name.Substring(0,1) + \"x\""}'
(Invoke-RestMethod -Method Post -Uri "https://localhost:7001/api/items/table" -Headers $headers `
  -ContentType "application/json" -Body $evil).data.data[0].name
```

Expected: a 200 sorted by `Name` (the default), **not** a 500 and not an evaluated expression.

```powershell
# FK guard
try {
  Invoke-RestMethod -Method Post -Uri "https://localhost:7001/api/items" -Headers $headers `
    -ContentType "application/json" -Body '{"name":"Orphan","categoryId":999999,"unitPrice":1,"quantity":1,"status":1}'
} catch { $_.Exception.Response.StatusCode; $_.ErrorDetails.Message }
```

Expected: `Conflict` (409), `"Category 999999 does not exist or is inactive."` — not a SQL FK violation surfacing as a 500.

- [ ] **Step 8: Commit**

```bash
git add src/CAS.SystemTemplate.Application src/CAS.SystemTemplate.Web.Server
git commit -m "feat(items): add reference module with server-side datatable"
```

---

### Task 12: Authentication spine endpoints

**Files:**
- Create: `Application/Features/Authentication/IUserAuthenticationService.cs`, `UserAuthenticationService.cs`; `Web.Server/Controllers/AuthenticationController.cs`
- Modify: `Application/Features/Authentication/UserDtos.cs` (created in Task 4) if any field is missing

**Interfaces:**
- Consumes: `IUnitOfWork.UserAccess` (Task 4), `IUserAccessRepository` implementation (Task 6), `ICurrentUser` (Task 4), `UserDto`/`UserSystemMenuDto` (Task 4).
- Produces: `GET /api/authentication/verify_token`, `/user_menus`, `/user_menu_paths` — the three endpoints Plan 2's `AuthProvider`, `MenuProvider`, and route guards call on startup.

- [ ] **Step 1: Create the service contract**

`src/CAS.SystemTemplate.Application/Features/Authentication/IUserAuthenticationService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Authentication;

public interface IUserAuthenticationService
{
    Task<ApiResponse<UserDto>> VerifyTokenAsync(CancellationToken ct = default);
    Task<ApiResponse<List<UserSystemMenuDto>>> GetMenusAsync(CancellationToken ct = default);
    Task<ApiResponse<List<string>>> GetMenuPathsAsync(CancellationToken ct = default);
}
```

The user id is not a parameter — it comes from `ICurrentUser`, so no caller can ask about a different user by changing a route value.

- [ ] **Step 2: Implement the service**

`src/CAS.SystemTemplate.Application/Features/Authentication/UserAuthenticationService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Authentication;

public sealed class UserAuthenticationService(IUnitOfWork unitOfWork, ICurrentUser currentUser)
    : IUserAuthenticationService
{
    private int UserId => currentUser.UserId
        ?? throw new ForbiddenException("The token does not carry a user_id claim.");

    public async Task<ApiResponse<UserDto>> VerifyTokenAsync(CancellationToken ct = default)
    {
        var user = await unitOfWork.UserAccess.GetLoggedUserAsync(UserId, ct)
            ?? throw new NotFoundException(
                $"User {UserId} has no active access record in this system.");

        return ApiResponses.Ok(user);
    }

    public async Task<ApiResponse<List<UserSystemMenuDto>>> GetMenusAsync(CancellationToken ct = default) =>
        ApiResponses.Ok(await unitOfWork.UserAccess.GetUserMenusAsync(UserId, ct));

    public async Task<ApiResponse<List<string>>> GetMenuPathsAsync(CancellationToken ct = default) =>
        ApiResponses.Ok(await unitOfWork.UserAccess.GetUserMenuPathsAsync(UserId, ct));
}
```

A user with a valid CAS token but no `user_access` row for this system gets a clean 404 rather than an empty page.

- [ ] **Step 3: Create the controller**

`src/CAS.SystemTemplate.Web.Server/Controllers/AuthenticationController.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/authentication")]
public class AuthenticationController(IUserAuthenticationService service) : ApiControllerBase
{
    [HttpGet("verify_token")]
    public async Task<ActionResult<ApiResponse<UserDto>>> VerifyToken(CancellationToken ct) =>
        Ok(await service.VerifyTokenAsync(ct));

    [HttpGet("user_menus")]
    public async Task<ActionResult<ApiResponse<List<UserSystemMenuDto>>>> UserMenus(CancellationToken ct) =>
        Ok(await service.GetMenusAsync(ct));

    [HttpGet("user_menu_paths")]
    public async Task<ActionResult<ApiResponse<List<string>>>> UserMenuPaths(CancellationToken ct) =>
        Ok(await service.GetMenuPathsAsync(ct));
}
```

No `[AllowAnonymous]` on `verify_token`: it verifies the *bearer* token, which must therefore be present.

- [ ] **Step 4: Verify against a real token**

```powershell
dotnet run --project src/CAS.SystemTemplate.Web.Server
```

```powershell
$headers = @{ Authorization = "Bearer $env:CAS_TOKEN" }
Invoke-RestMethod -Uri "https://localhost:7001/api/authentication/verify_token" -Headers $headers | ConvertTo-Json -Depth 4
Invoke-RestMethod -Uri "https://localhost:7001/api/authentication/user_menus" -Headers $headers | ConvertTo-Json -Depth 6
Invoke-RestMethod -Uri "https://localhost:7001/api/authentication/user_menu_paths" -Headers $headers | ConvertTo-Json
```

Expected: `verify_token` returns your own `userId`, `fullName`, and `accessType`; `user_menus` returns a nested tree where child menus appear under `subMenus` and not at the top level; `user_menu_paths` returns a flat, deduplicated list of paths.

If `verify_token` returns 404, your user has no row in `user_access` for this database — add one (Task 13's seed script includes an example) rather than loosening the check.

```powershell
try { Invoke-RestMethod -Uri "https://localhost:7001/api/authentication/user_menus" } catch { $_.Exception.Response.StatusCode }
```

Expected: `Unauthorized` (401).

- [ ] **Step 5: Commit**

```bash
git add src/CAS.SystemTemplate.Application src/CAS.SystemTemplate.Web.Server
git commit -m "feat(auth): add token verification and menu endpoints"
```

---

### Task 13: Seed scripts, documentation, and full-stack verification

**Files:**
- Create: `db/seed/001_template_tables.sql`, `db/seed/002_reference_module.sql`, `docs/ARCHITECTURE.md`, `docs/CONVENTIONS.md`, `README.md`
- Modify: `Web.Server/Controllers/HealthController.cs` (remove the `boom` action)

**Interfaces:**
- Consumes: everything built in Tasks 1–12.
- Produces: the reproducible database setup and the conventions document Plan 3's generator templates are written against.

- [ ] **Step 1: Write the template tables script**

`db/seed/001_template_tables.sql` — idempotent, safe to re-run against an existing client database:

```sql
-- CAS System Template: spine tables.
-- Idempotent. Safe to re-run. Does NOT touch the super application database.

IF OBJECT_ID('user_access_types', 'U') IS NULL
CREATE TABLE user_access_types (
    id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_user_access_types PRIMARY KEY,
    access_type NVARCHAR(50) NOT NULL,
    is_active   BIT NOT NULL CONSTRAINT DF_user_access_types_is_active DEFAULT (1)
);

IF OBJECT_ID('user_access', 'U') IS NULL
CREATE TABLE user_access (
    id             INT NOT NULL CONSTRAINT PK_user_access_1 PRIMARY KEY,
    user_id        INT NOT NULL,
    user_access_id INT NOT NULL,
    is_active      BIT NOT NULL CONSTRAINT DF_user_access_is_active DEFAULT (1),
    created_by     INT NOT NULL,
    created_date   DATETIME NOT NULL,
    CONSTRAINT FK_user_access_user_access_types
        FOREIGN KEY (user_access_id) REFERENCES user_access_types (id)
);

IF OBJECT_ID('system_menus', 'U') IS NULL
CREATE TABLE system_menus (
    id                   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_system_menus PRIMARY KEY,
    user_access_type_id  INT NOT NULL,
    menu_name            NVARCHAR(50) NOT NULL,
    menu_path            NVARCHAR(50) NOT NULL,
    menu_icon            NVARCHAR(50) NULL,
    parent_id            INT NULL,
    is_parent            BIT NULL,
    is_sub_parent        BIT NULL,
    order_by             INT NULL,
    CONSTRAINT FK_system_menus_user_access_types
        FOREIGN KEY (user_access_type_id) REFERENCES user_access_types (id)
);

IF OBJECT_ID('system_settings', 'U') IS NULL
CREATE TABLE system_settings (
    id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_system_settings PRIMARY KEY,
    setting_key        NVARCHAR(100) NOT NULL,
    setting_value      NVARCHAR(MAX) NULL,
    description        NVARCHAR(500) NULL,
    updated_at         DATETIME NOT NULL,
    updated_by_user_id INT NULL
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_system_settings_setting_key')
CREATE UNIQUE INDEX UX_system_settings_setting_key ON system_settings (setting_key);

IF OBJECT_ID('audit_logs', 'U') IS NULL
CREATE TABLE audit_logs (
    id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_audit_logs PRIMARY KEY,
    user_id         INT NULL,
    action          NVARCHAR(50) NOT NULL,
    entity_name     NVARCHAR(100) NOT NULL,
    entity_id       INT NULL,
    old_value_json  NVARCHAR(MAX) NULL,
    new_value_json  NVARCHAR(MAX) NULL,
    ip_address      NVARCHAR(45) NULL,
    created_at      DATETIME NOT NULL
);

-- Baseline access types.
IF NOT EXISTS (SELECT 1 FROM user_access_types WHERE access_type = 'Administrator')
    INSERT INTO user_access_types (access_type, is_active) VALUES ('Administrator', 1);
IF NOT EXISTS (SELECT 1 FROM user_access_types WHERE access_type = 'User')
    INSERT INTO user_access_types (access_type, is_active) VALUES ('User', 1);

-- Example: grant a user administrator access. Replace 0 with a real login_credentials.id.
-- INSERT INTO user_access (id, user_id, user_access_id, is_active, created_by, created_date)
-- VALUES (0, 0, (SELECT id FROM user_access_types WHERE access_type = 'Administrator'), 1, 0, GETDATE());
```

- [ ] **Step 2: Write the reference module script**

`db/seed/002_reference_module.sql` — the `categories` and `items` DDL from Tasks 9 and 11, each wrapped in `IF OBJECT_ID(...) IS NULL`, followed by the menu rows:

```sql
IF NOT EXISTS (SELECT 1 FROM system_menus WHERE menu_path = '/categories')
INSERT INTO system_menus (user_access_type_id, menu_name, menu_path, menu_icon, parent_id, is_parent, is_sub_parent, order_by)
SELECT id, 'Categories', '/categories', 'tags', NULL, 0, 0, 10
FROM user_access_types WHERE access_type = 'Administrator';

IF NOT EXISTS (SELECT 1 FROM system_menus WHERE menu_path = '/items')
INSERT INTO system_menus (user_access_type_id, menu_name, menu_path, menu_icon, parent_id, is_parent, is_sub_parent, order_by)
SELECT id, 'Items', '/items', 'package', NULL, 0, 0, 20
FROM user_access_types WHERE access_type = 'Administrator';
```

Copy the two `CREATE TABLE` statements verbatim from Task 9 Step 5 and Task 11 Step 6 above the inserts, each guarded by `IF OBJECT_ID('<table>', 'U') IS NULL`.

- [ ] **Step 3: Remove the verification-only endpoint**

Delete the `Boom` action from `HealthController`. The middleware is proven; a route that throws on purpose should not ship.

- [ ] **Step 4: Write the conventions document**

`docs/CONVENTIONS.md` — the rules Plan 3's generator templates encode. State each as a rule with its reason:

- Controllers contain no `try/catch`; `ExceptionHandlingMiddleware` owns error shape.
- Services return `ApiResponse`/`ApiResponse<T>`; controllers never build envelopes.
- `Application` never references EF; materialise via `IQueryExecutor`.
- Timestamps come from `IDateTimeProvider`; audit fields are stamped by the interceptor, never assigned in a service.
- A new entity gets no repository class — use `unitOfWork.Repository<T>()`. Add a typed repository only for queries the generic surface cannot express, and say why in a comment.
- DataTable sortable and searchable column names live in the service's `DataTableOptions`, never in the request.
- Permissions are `<module>.<action>`; the same string appears in `[HasPermission]`, in the client's `<Can>`, and in the seeded menu rows.
- Table and column names are snake_case and set only in `IEntityTypeConfiguration<T>`.

- [ ] **Step 5: Write ARCHITECTURE.md and README.md**

`docs/ARCHITECTURE.md`: the reference graph, what each project may and may not reference, the startup sequence for the encrypted connection string, and the request lifecycle from controller through filter, service, unit of work, and interceptor.

`README.md`: prerequisites, how to configure `ConnectionStrings:DefaultConnection`, how to run the two seed scripts, `dotnet run`, where Swagger lives, and a pointer to `docs/CONVENTIONS.md` before writing any module.

- [ ] **Step 6: Full-stack verification**

```powershell
dotnet build CAS.SystemTemplate.Web.sln
dotnet run --project src/CAS.SystemTemplate.Web.Server
```

Confirm each of the following:

1. `https://localhost:7001/swagger` lists **health, categories, items, authentication** and nothing else.
2. `GET /api/health` returns the success envelope; `/api/health/boom` now returns **404**, not 500.
3. A `Select-String` for `try` across `Controllers/` returns no matches:
   ```powershell
   Select-String -Path src/CAS.SystemTemplate.Web.Server/Controllers/*.cs -Pattern "\btry\b"
   ```
   Expected: no output.
4. A `Select-String` for direct clock use outside the provider returns no matches:
   ```powershell
   Select-String -Path src/CAS.SystemTemplate.Application/**/*.cs, src/CAS.SystemTemplate.Web.Server/**/*.cs -Pattern "DateTime\.(Now|UtcNow)"
   ```
   Expected: no output.
5. Dropping the database's `categories` table and re-running `db/seed/002_reference_module.sql` twice in a row succeeds both times, proving idempotency.

- [ ] **Step 7: Commit**

```bash
git add -A
git commit -m "docs: add architecture, conventions, and idempotent seed scripts"
```

---

## Self-Review

**Spec coverage.** Every section of the spec maps to a task: §3 structure → Task 1; §4 Domain → Task 2; §5 Application models, interfaces, error contract → Tasks 3, 4, 8; §5 cross-cutting table — middleware Task 8, envelope Task 3, interceptor Task 5, clock Task 7, current user Task 7, `Repository<T>()` Task 6, FluentValidation Task 10, `ApplyDataTable` Tasks 4 and 6, Serilog Task 8, `[HasPermission]` Task 10; §6 Infrastructure → Tasks 5, 6, 7; §7 Web.Server → Tasks 8, 9, 11, 12; §9 reference module → Tasks 9 and 11; §10 `db/seed` → Task 13. Spec §8 (client) and §10 tooling are Plans 2 and 3 by design.

**Gap found and closed.** The spec lists `IEmailService` and `IFileService` among Application interfaces. Neither has a task here: nothing in the reference module sends mail or stores files, and shipping an unused `EmailService` in a template guarantees every future project inherits an SMTP dependency it may not want. They are deferred to Plan 3, where they belong with the optional-services decision. Flagged rather than silently dropped.

**Placeholder scan.** No TBD, no "add error handling", no "similar to Task N". Every code step carries the actual code; every verification step carries the actual command and its expected output.

**Type consistency.** `IUnitOfWork.Repository<T>()`, `IQueryExecutor.ToListAsync/CountAsync/FirstOrDefaultAsync`, `IDataTableBuilder.BuildAsync`, `ICurrentUser.HasPermission`, `IDateTimeProvider.Now`, `ApiResponses.Ok/Fail`, `NotFoundException.For`, `DataTableOptions.DefaultSortColumn/SortableColumns/SearchableColumns` are spelled identically in the task that defines each and in every task that consumes it. `IUserAccessRepository` is declared in Task 4 and implemented in Task 6, with `UserDto`/`UserSystemMenuDto` created in Task 4 to keep the solution compiling before Task 12 uses them.
