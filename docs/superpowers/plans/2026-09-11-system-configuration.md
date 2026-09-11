# System Configuration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a System Configuration page with CRUD over `system_menus`, `user_access`, and `user_access_types`, guarded so an administrator cannot lock themselves out.

**Architecture:** Three feature folders in `Application/Features/` following the `Categories` reference module exactly, three controllers, one tabbed client page, and one xUnit project covering the guard rails. No schema work — all three tables, entities, and EF configurations already exist. Services register by assembly scan, so no existing backend file changes.

**Tech Stack:** .NET 9, EF Core, Mapster, FluentValidation, xUnit + NSubstitute, React 19, TanStack Query/Table, react-hook-form + yup, shadcn/ui.

**Spec:** `docs/superpowers/specs/2026-09-11-system-configuration-design.md`

## Global Constraints

- Target framework `net9.0`; C# tabs for indentation, matching every existing `.cs` file.
- Controllers contain no `try`/`catch` — `ExceptionHandlingMiddleware` maps exceptions. `ConflictException` → 409, `NotFoundException` → 404, `ValidationException` → 400.
- Services return `ApiResponse` / `ApiResponse<T>` built with `ApiResponses.Ok(...)`.
- `Application` never references Entity Framework. Materialise `IQueryable` via `IQueryExecutor` only.
- Entities are reached through `unitOfWork.Repository<T>()` — no per-entity repository class.
- Timestamps come from `IDateTimeProvider.Now` (Asia/Manila), never `DateTime.Now`/`UtcNow`.
- No service here exposes `GetTableAsync`; these lists are small and filtered client-side, as `CategoriesPage` does. See the spec's "Backend structure" for why.
- Permission strings are `<module>.<action>`, issued by the identity server — nothing to seed.
- Table/column names live only in `IEntityTypeConfiguration<T>`; these already exist and are not edited.
- "Your own account" always means `ICurrentUser.UserId`.
- Client indentation is 2 spaces. Path aliases: `@app`, `@features`, `@shared`.

## Known schema constraints (from the spec — each changes the code)

1. **`user_access.id` is not an identity column.** `UserAccessConfiguration` marks it `ValueGeneratedNever()`. `CreateAsync` assigns `MAX(id) + 1` inside `ExecuteInTransactionAsync`. The concurrent-create race is accepted; it surfaces as a primary-key violation, not corruption.
2. **`user_access` and `system_menus` are not `IAuditableEntity`.** The interceptor does not stamp them. `user_access` has its own `created_by`/`created_date`, set explicitly on create and never on update. `system_menus` has no audit columns; none are added.
3. **`system_menus` has no `is_active` column.** Its delete is a hard `Remove`, which is why the orphan guard is load-bearing.

---

### Task 1: UserAccessTypes service

**Files:**
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccessTypes/IUserAccessTypeService.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccessTypes/UserAccessTypeDtos.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccessTypes/UserAccessTypeValidators.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccessTypes/UserAccessTypeService.cs`
- Create: `tests/CAS.SystemTemplate.Application.Tests/CAS.SystemTemplate.Application.Tests.csproj`
- Create: `tests/CAS.SystemTemplate.Application.Tests/UserAccessTypeServiceTests.cs`
- Modify: `CAS.SystemTemplate.Web.Server.sln` (add the test project)

**Interfaces:**
- Consumes: `IUnitOfWork`, `IQueryExecutor`, `ICurrentUser` from `Application/Common/Interfaces`; `UserAccessType`, `UserAccess`, `SystemMenu` from `Domain/Entities/CurrentApplication/Tables`; `ApiResponses`, `ApiResponse<T>`, `DropDownDto` from `Application/Common/Models`; `ConflictException`, `NotFoundException` from `Application/Common/Exceptions`.
- Produces: `IUserAccessTypeService` with `GetAllAsync`, `GetByIdAsync`, `GetDropDownAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`; records `UserAccessTypeDto(int Id, string AccessType, bool IsActive, int MenuCount, int ActiveGrantCount)`, `CreateUserAccessTypeRequest(string AccessType)`, `UpdateUserAccessTypeRequest(string AccessType, bool IsActive)`.

- [ ] **Step 1: Create the test project and add it to the solution**

```bash
dotnet new xunit -o tests/CAS.SystemTemplate.Application.Tests -f net9.0
dotnet add tests/CAS.SystemTemplate.Application.Tests package NSubstitute
dotnet add tests/CAS.SystemTemplate.Application.Tests reference src/CAS.SystemTemplate.Application/CAS.SystemTemplate.Application.csproj
dotnet sln CAS.SystemTemplate.Web.sln add tests/CAS.SystemTemplate.Application.Tests/CAS.SystemTemplate.Application.Tests.csproj
```

- [ ] **Step 2: Write the DTOs**

`UserAccessTypeDtos.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

public sealed record UserAccessTypeDto(
	int Id,
	string AccessType,
	bool IsActive,
	int MenuCount,
	int ActiveGrantCount);

public sealed record CreateUserAccessTypeRequest(string AccessType);

public sealed record UpdateUserAccessTypeRequest(string AccessType, bool IsActive);
```

- [ ] **Step 3: Write the failing guard tests**

`UserAccessTypeServiceTests.cs`. `IUnitOfWork.Repository<T>()` is generic, so each entity's repository is substituted separately.

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Features.UserAccessTypes;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.SystemTemplate.Application.Tests;

public class UserAccessTypeServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();
	private readonly IGenericRepository<UserAccess> _grants = Substitute.For<IGenericRepository<UserAccess>>();
	private readonly IGenericRepository<SystemMenu> _menus = Substitute.For<IGenericRepository<SystemMenu>>();

	private UserAccessTypeService CreateSut()
	{
		_uow.Repository<UserAccessType>().Returns(_types);
		_uow.Repository<UserAccess>().Returns(_grants);
		_uow.Repository<SystemMenu>().Returns(_menus);
		_currentUser.UserId.Returns(7);
		return new UserAccessTypeService(_uow, _executor, _currentUser);
	}

	[Fact]
	public async Task CreateAsync_rejects_a_duplicate_active_name()
	{
		var sut = CreateSut();
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.CreateAsync(new CreateUserAccessTypeRequest("Administrator"));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("Administrator", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_to_deactivate_the_callers_own_access_type()
	{
		var sut = CreateSut();
		_types.GetByIdAsync(3, Arg.Any<CancellationToken>())
			.Returns(new UserAccessType { Id = 3, AccessType = "Administrator", IsActive = true });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);
		// The caller (user 7) holds an active grant on type 3.
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.UpdateAsync(3, new UpdateUserAccessTypeRequest("Administrator", false));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own account", ex.Message);
	}

	[Fact]
	public async Task DeleteAsync_refuses_a_type_that_still_has_menus()
	{
		var sut = CreateSut();
		_types.GetByIdAsync(4, Arg.Any<CancellationToken>())
			.Returns(new UserAccessType { Id = 4, AccessType = "Auditor", IsActive = true });
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);
		_executor.CountAsync(Arg.Any<IQueryable<SystemMenu>>(), Arg.Any<CancellationToken>()).Returns(2);

		var act = () => sut.DeleteAsync(4);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("menu", ex.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task DeleteAsync_soft_deletes_when_no_guard_trips()
	{
		var sut = CreateSut();
		var type = new UserAccessType { Id = 5, AccessType = "Auditor", IsActive = true };
		_types.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(type);
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);
		_executor.CountAsync(Arg.Any<IQueryable<SystemMenu>>(), Arg.Any<CancellationToken>()).Returns(0);

		var response = await sut.DeleteAsync(5);

		Assert.True(response.IsSuccess);
		Assert.False(type.IsActive);
		await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}
}
```

- [ ] **Step 4: Run the tests to verify they fail**

Run: `dotnet test tests/CAS.SystemTemplate.Application.Tests --filter UserAccessTypeServiceTests`
Expected: FAIL — `UserAccessTypeService` does not exist (compile error).

- [ ] **Step 5: Write the interface**

`IUserAccessTypeService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

public interface IUserAccessTypeService
{
	Task<ApiResponse<List<UserAccessTypeDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<UserAccessTypeDto>> GetByIdAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default);
	Task<ApiResponse<UserAccessTypeDto>> CreateAsync(CreateUserAccessTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse<UserAccessTypeDto>> UpdateAsync(int id, UpdateUserAccessTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
```

- [ ] **Step 6: Write the service**

`UserAccessTypeService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

public sealed class UserAccessTypeService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser) : IUserAccessTypeService
{
	private IGenericRepository<UserAccessType> Repository => unitOfWork.Repository<UserAccessType>();

	public async Task<ApiResponse<List<UserAccessTypeDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var menus = unitOfWork.Repository<SystemMenu>().Query();
		var grants = unitOfWork.Repository<UserAccess>().Query();

		var data = await executor.ToListAsync(
			Repository.Query()
				.OrderBy(t => t.AccessType)
				.Select(t => new UserAccessTypeDto(
					t.Id,
					t.AccessType,
					t.IsActive,
					menus.Count(m => m.UserAccessTypeId == t.Id),
					grants.Count(g => g.UserAccessId == t.Id && g.IsActive))), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessTypeDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var menus = unitOfWork.Repository<SystemMenu>().Query();
		var grants = unitOfWork.Repository<UserAccess>().Query();

		var data = await executor.FirstOrDefaultAsync(
			Repository.Query()
				.Where(t => t.Id == id)
				.Select(t => new UserAccessTypeDto(
					t.Id,
					t.AccessType,
					t.IsActive,
					menus.Count(m => m.UserAccessTypeId == t.Id),
					grants.Count(g => g.UserAccessId == t.Id && g.IsActive))), ct)
			?? throw NotFoundException.For(nameof(UserAccessType), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query()
				.Where(t => t.IsActive)
				.OrderBy(t => t.AccessType)
				.Select(t => new DropDownDto(t.Id, t.AccessType)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessTypeDto>> CreateAsync(
		CreateUserAccessTypeRequest request, CancellationToken ct = default)
	{
		// Scoped to active rows so a deactivated name can be reused.
		if (await Repository.ExistsAsync(t => t.AccessType == request.AccessType && t.IsActive, ct))
			throw new ConflictException($"An access type named '{request.AccessType}' already exists.");

		var entity = new UserAccessType { AccessType = request.AccessType, IsActive = true };

		await Repository.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(
			new UserAccessTypeDto(entity.Id, entity.AccessType, entity.IsActive, 0, 0),
			"Access type created.");
	}

	public async Task<ApiResponse<UserAccessTypeDto>> UpdateAsync(
		int id, UpdateUserAccessTypeRequest request, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccessType), id);

		if (await Repository.ExistsAsync(
			t => t.AccessType == request.AccessType && t.IsActive && t.Id != id, ct))
			throw new ConflictException($"An access type named '{request.AccessType}' already exists.");

		// Deactivating the type the caller's own grant points at would remove their
		// access at next login, so it is refused rather than warned about.
		if (entity.IsActive && !request.IsActive)
			await EnsureNotCallersOwnTypeAsync(id, "deactivate", ct);

		entity.AccessType = request.AccessType;
		entity.IsActive = request.IsActive;

		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(id, ct);
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccessType), id);

		await EnsureNotCallersOwnTypeAsync(id, "delete", ct);

		var grantCount = await executor.CountAsync(
			unitOfWork.Repository<UserAccess>().Query().Where(g => g.UserAccessId == id && g.IsActive), ct);
		if (grantCount > 0)
			throw new ConflictException(
				$"'{entity.AccessType}' still has {grantCount} active user grant(s). Remove them first.");

		// The FK would reject this too; the guard replaces an opaque SQL error.
		var menuCount = await executor.CountAsync(
			unitOfWork.Repository<SystemMenu>().Query().Where(m => m.UserAccessTypeId == id), ct);
		if (menuCount > 0)
			throw new ConflictException(
				$"'{entity.AccessType}' still has {menuCount} menu(s). Reassign or delete them first.");

		// Soft delete: user_access_types has is_active.
		entity.IsActive = false;
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Access type deactivated.");
	}

	private async Task EnsureNotCallersOwnTypeAsync(int accessTypeId, string verb, CancellationToken ct)
	{
		var userId = currentUser.UserId;
		if (userId is null) return;

		if (await unitOfWork.Repository<UserAccess>()
			.ExistsAsync(g => g.UserId == userId && g.UserAccessId == accessTypeId && g.IsActive, ct))
			throw new ConflictException(
				$"Cannot {verb} this access type — it is the access type of your own account.");
	}
}
```

- [ ] **Step 7: Write the validators**

`UserAccessTypeValidators.cs` — `access_type` is `NVARCHAR(50)`:

```csharp
using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

public sealed class CreateUserAccessTypeRequestValidator : AbstractValidator<CreateUserAccessTypeRequest>
{
	public CreateUserAccessTypeRequestValidator()
	{
		RuleFor(x => x.AccessType).NotEmpty().MaximumLength(50);
	}
}

public sealed class UpdateUserAccessTypeRequestValidator : AbstractValidator<UpdateUserAccessTypeRequest>
{
	public UpdateUserAccessTypeRequestValidator()
	{
		RuleFor(x => x.AccessType).NotEmpty().MaximumLength(50);
	}
}
```

- [ ] **Step 8: Run the tests to verify they pass**

Run: `dotnet test tests/CAS.SystemTemplate.Application.Tests --filter UserAccessTypeServiceTests`
Expected: PASS, 4 tests.

- [ ] **Step 9: Commit**

```bash
git add tests src/CAS.SystemTemplate.Application/Features/UserAccessTypes CAS.SystemTemplate.Web.sln
git commit -m "feat(api): add UserAccessTypes service with lockout guards"
```

---

### Task 2: UserAccess service

**Files:**
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccesses/IUserAccessService.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccesses/UserAccessDtos.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccesses/UserAccessValidators.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/UserAccesses/UserAccessService.cs`
- Test: `tests/CAS.SystemTemplate.Application.Tests/UserAccessServiceTests.cs`

**Interfaces:**
- Consumes: everything from Task 1's Consumes list, plus `VwCombinedUserInformation` from `Domain/Entities/CurrentApplication/Views` and `IDateTimeProvider` from `Application/Common/Interfaces`.
- Produces: `IUserAccessService` with `GetAllAsync`, `GetByIdAsync`, `GetAvailableUsersAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`; records `UserAccessDto(int Id, int UserId, string UserFullName, string UserEmail, int UserAccessId, string AccessType, bool IsActive, DateTime CreatedDate)`, `CreateUserAccessRequest(int UserId, int UserAccessId)`, `UpdateUserAccessRequest(int UserAccessId, bool IsActive)`.

- [ ] **Step 1: Write the DTOs**

`UserAccessDtos.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Features.UserAccesses;

public sealed record UserAccessDto(
	int Id,
	int UserId,
	string UserFullName,
	string UserEmail,
	int UserAccessId,
	string AccessType,
	bool IsActive,
	DateTime CreatedDate);

public sealed record CreateUserAccessRequest(int UserId, int UserAccessId);

public sealed record UpdateUserAccessRequest(int UserAccessId, bool IsActive);
```

- [ ] **Step 2: Write the failing guard tests**

`UserAccessServiceTests.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Features.UserAccesses;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.SystemTemplate.Application.Tests;

public class UserAccessServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
	private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
	private readonly IGenericRepository<UserAccess> _grants = Substitute.For<IGenericRepository<UserAccess>>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();

	private UserAccessService CreateSut()
	{
		_uow.Repository<UserAccess>().Returns(_grants);
		_uow.Repository<UserAccessType>().Returns(_types);
		_currentUser.UserId.Returns(7);
		_clock.Now.Returns(new DateTime(2026, 9, 11, 8, 0, 0));
		return new UserAccessService(_uow, _executor, _currentUser, _clock);
	}

	[Fact]
	public async Task DeleteAsync_refuses_to_remove_the_callers_own_grant()
	{
		var sut = CreateSut();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { Id = 1, UserId = 7, UserAccessId = 3, IsActive = true });

		var act = () => sut.DeleteAsync(1);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_to_deactivate_the_callers_own_grant()
	{
		var sut = CreateSut();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { Id = 1, UserId = 7, UserAccessId = 3, IsActive = true });

		var act = () => sut.UpdateAsync(1, new UpdateUserAccessRequest(3, false));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
	}

	[Fact]
	public async Task CreateAsync_rejects_an_inactive_access_type()
	{
		var sut = CreateSut();
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(99, 4));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("does not exist or is inactive", ex.Message);
	}

	[Fact]
	public async Task CreateAsync_rejects_a_second_active_grant_for_the_same_user()
	{
		var sut = CreateSut();
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(99, 3));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("already has an active", ex.Message);
	}
}
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test tests/CAS.SystemTemplate.Application.Tests --filter UserAccessServiceTests`
Expected: FAIL — `UserAccessService` does not exist.

- [ ] **Step 4: Write the interface**

`IUserAccessService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.UserAccesses;

public interface IUserAccessService
{
	Task<ApiResponse<List<UserAccessDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<UserAccessDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>Users from vw_combined_user_informations who hold no active grant yet.</summary>
	Task<ApiResponse<List<DropDownDto>>> GetAvailableUsersAsync(CancellationToken ct = default);

	Task<ApiResponse<UserAccessDto>> CreateAsync(CreateUserAccessRequest request, CancellationToken ct = default);
	Task<ApiResponse<UserAccessDto>> UpdateAsync(int id, UpdateUserAccessRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
```

- [ ] **Step 5: Write the service**

`UserAccessService.cs`. Note the manual id assignment — `user_access.id` is not an identity column.

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Views;

namespace CAS.SystemTemplate.Application.Features.UserAccesses;

public sealed class UserAccessService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IDateTimeProvider clock) : IUserAccessService
{
	private IGenericRepository<UserAccess> Repository => unitOfWork.Repository<UserAccess>();

	/// <summary>Joins the user view for names; user_access stores only a bare user_id.</summary>
	private IQueryable<UserAccessDto> ProjectedQuery()
	{
		var users = unitOfWork.Repository<VwCombinedUserInformation>().Query();
		var types = unitOfWork.Repository<UserAccessType>().Query();

		return from grant in Repository.Query()
			   join user in users on grant.UserId equals user.UserId
			   join type in types on grant.UserAccessId equals type.Id
			   select new UserAccessDto(
				   grant.Id,
				   grant.UserId,
				   ((user.FirstName ?? "") + " " + (user.LastName ?? "")).Trim(),
				   user.UserEmail,
				   grant.UserAccessId,
				   type.AccessType,
				   grant.IsActive,
				   grant.CreatedDate);
	}

	public async Task<ApiResponse<List<UserAccessDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(ProjectedQuery().OrderBy(g => g.UserFullName), ct);
		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(ProjectedQuery().Where(g => g.Id == id), ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetAvailableUsersAsync(CancellationToken ct = default)
	{
		var granted = Repository.Query().Where(g => g.IsActive).Select(g => g.UserId);

		var data = await executor.ToListAsync(
			unitOfWork.Repository<VwCombinedUserInformation>().Query()
				.Where(u => u.IsActive && !granted.Contains(u.UserId))
				.OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
				.Select(u => new DropDownDto(
					u.UserId,
					((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim() + " (" + u.UserEmail + ")")), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessDto>> CreateAsync(
		CreateUserAccessRequest request, CancellationToken ct = default)
	{
		await EnsureAccessTypeIsActiveAsync(request.UserAccessId, ct);

		// GetLoggedUserAsync takes the first active grant, so a second would make the
		// user's effective role depend on row order.
		if (await Repository.ExistsAsync(g => g.UserId == request.UserId && g.IsActive, ct))
			throw new ConflictException($"User {request.UserId} already has an active access grant.");

		var entity = new UserAccess
		{
			UserId = request.UserId,
			UserAccessId = request.UserAccessId,
			IsActive = true,
			// No audit interceptor on this entity: user_access is not IAuditableEntity.
			CreatedBy = currentUser.UserId ?? 0,
			CreatedDate = clock.Now
		};

		// user_access.id is not an identity column, so the id is assigned here.
		// MAX(id)+1 and the insert share one transaction; a concurrent create is a
		// primary-key violation, which is acceptable for an admin screen.
		await unitOfWork.ExecuteInTransactionAsync(async () =>
		{
			var maxId = await executor.FirstOrDefaultAsync(
				Repository.Query().OrderByDescending(g => g.Id).Select(g => (int?)g.Id), ct);

			entity.Id = (maxId ?? 0) + 1;
			await Repository.AddAsync(entity, ct);
		}, ct);

		return await GetByIdAsync(entity.Id, ct);
	}

	public async Task<ApiResponse<UserAccessDto>> UpdateAsync(
		int id, UpdateUserAccessRequest request, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		if (entity.IsActive && !request.IsActive)
			EnsureNotCallersOwnGrant(entity, "deactivate");

		if (entity.UserAccessId != request.UserAccessId)
			await EnsureAccessTypeIsActiveAsync(request.UserAccessId, ct);

		entity.UserAccessId = request.UserAccessId;
		entity.IsActive = request.IsActive;

		// CreatedBy/CreatedDate are set once on create and never touched here.
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(id, ct);
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		EnsureNotCallersOwnGrant(entity, "remove");

		// Soft delete: user_access has is_active.
		entity.IsActive = false;
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Access grant deactivated.");
	}

	private void EnsureNotCallersOwnGrant(UserAccess entity, string verb)
	{
		if (currentUser.UserId is { } userId && entity.UserId == userId)
			throw new ConflictException(
				$"Cannot {verb} this grant — it is your own account's access to this system.");
	}

	private async Task EnsureAccessTypeIsActiveAsync(int accessTypeId, CancellationToken ct)
	{
		if (!await unitOfWork.Repository<UserAccessType>()
			.ExistsAsync(t => t.Id == accessTypeId && t.IsActive, ct))
			throw new ConflictException($"Access type {accessTypeId} does not exist or is inactive.");
	}
}
```

- [ ] **Step 6: Write the validators**

`UserAccessValidators.cs`:

```csharp
using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.UserAccesses;

public sealed class CreateUserAccessRequestValidator : AbstractValidator<CreateUserAccessRequest>
{
	public CreateUserAccessRequestValidator()
	{
		RuleFor(x => x.UserId).GreaterThan(0);
		RuleFor(x => x.UserAccessId).GreaterThan(0);
	}
}

public sealed class UpdateUserAccessRequestValidator : AbstractValidator<UpdateUserAccessRequest>
{
	public UpdateUserAccessRequestValidator()
	{
		RuleFor(x => x.UserAccessId).GreaterThan(0);
	}
}
```

- [ ] **Step 7: Run the tests to verify they pass**

Run: `dotnet test tests/CAS.SystemTemplate.Application.Tests --filter UserAccessServiceTests`
Expected: PASS, 4 tests.

- [ ] **Step 8: Commit**

```bash
git add tests src/CAS.SystemTemplate.Application/Features/UserAccesses
git commit -m "feat(api): add UserAccess service with self-lockout guards"
```

---

### Task 3: SystemMenus service

**Files:**
- Create: `src/CAS.SystemTemplate.Application/Features/SystemMenus/ISystemMenuService.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/SystemMenus/SystemMenuDtos.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/SystemMenus/SystemMenuValidators.cs`
- Create: `src/CAS.SystemTemplate.Application/Features/SystemMenus/SystemMenuService.cs`
- Test: `tests/CAS.SystemTemplate.Application.Tests/SystemMenuServiceTests.cs`

**Interfaces:**
- Consumes: `IUnitOfWork`, `IQueryExecutor`; `SystemMenu`, `UserAccessType`; `ApiResponses`, `DropDownDto`; `ConflictException`, `NotFoundException`.
- Produces: `ISystemMenuService` with `GetAllAsync`, `GetByIdAsync`, `GetDropDownAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`; records `SystemMenuDto(int Id, int UserAccessTypeId, string AccessType, string MenuName, string MenuPath, string? MenuIcon, int? ParentId, string? ParentName, bool? IsParent, bool? IsSubParent, int? OrderBy)`, `CreateSystemMenuRequest(int UserAccessTypeId, string MenuName, string MenuPath, string? MenuIcon, int? ParentId, bool? IsParent, bool? IsSubParent, int? OrderBy)`, `UpdateSystemMenuRequest(...)` with the same members.

- [ ] **Step 1: Write the DTOs**

`SystemMenuDtos.cs`:

```csharp
namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public sealed record SystemMenuDto(
	int Id,
	int UserAccessTypeId,
	string AccessType,
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentId,
	string? ParentName,
	bool? IsParent,
	bool? IsSubParent,
	int? OrderBy);

public sealed record CreateSystemMenuRequest(
	int UserAccessTypeId,
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentId,
	bool? IsParent,
	bool? IsSubParent,
	int? OrderBy);

public sealed record UpdateSystemMenuRequest(
	int UserAccessTypeId,
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentId,
	bool? IsParent,
	bool? IsSubParent,
	int? OrderBy);
```

- [ ] **Step 2: Write the failing guard tests**

`SystemMenuServiceTests.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Features.SystemMenus;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.SystemTemplate.Application.Tests;

public class SystemMenuServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly IGenericRepository<SystemMenu> _menus = Substitute.For<IGenericRepository<SystemMenu>>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();

	private SystemMenuService CreateSut()
	{
		_uow.Repository<SystemMenu>().Returns(_menus);
		_uow.Repository<UserAccessType>().Returns(_types);
		return new SystemMenuService(_uow, _executor);
	}

	[Fact]
	public async Task DeleteAsync_refuses_a_menu_that_still_has_children()
	{
		var sut = CreateSut();
		_menus.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { Id = 1, MenuName = "Admin", MenuPath = "/admin", UserAccessTypeId = 3 });
		_menus.ExistsAsync(Arg.Any<Expression<Func<SystemMenu, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.DeleteAsync(1);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("child", ex.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task UpdateAsync_refuses_a_menu_that_is_its_own_parent()
	{
		var sut = CreateSut();
		_menus.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { Id = 1, MenuName = "Admin", MenuPath = "/admin", UserAccessTypeId = 3 });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.UpdateAsync(1, new UpdateSystemMenuRequest(
			3, "Admin", "/admin", null, ParentId: 1, null, null, null));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("its own parent", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_a_parent_cycle()
	{
		var sut = CreateSut();
		// 1 -> parent 2, and the request tries to make 2's parent 1.
		_menus.GetByIdAsync(2, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { Id = 2, MenuName = "Reports", MenuPath = "/reports", UserAccessTypeId = 3 });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);
		_executor.ToListAsync(Arg.Any<IQueryable<SystemMenu>>(), Arg.Any<CancellationToken>())
			.Returns([
				new SystemMenu { Id = 1, ParentId = 2, MenuName = "A", MenuPath = "/a", UserAccessTypeId = 3 },
				new SystemMenu { Id = 2, ParentId = null, MenuName = "B", MenuPath = "/b", UserAccessTypeId = 3 }
			]);

		var act = () => sut.UpdateAsync(2, new UpdateSystemMenuRequest(
			3, "Reports", "/reports", null, ParentId: 1, null, null, null));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("cycle", ex.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task DeleteAsync_hard_deletes_a_leaf_menu()
	{
		var sut = CreateSut();
		var menu = new SystemMenu { Id = 9, MenuName = "Leaf", MenuPath = "/leaf", UserAccessTypeId = 3 };
		_menus.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(menu);
		_menus.ExistsAsync(Arg.Any<Expression<Func<SystemMenu, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);

		var response = await sut.DeleteAsync(9);

		Assert.True(response.IsSuccess);
		// system_menus has no is_active column, so delete must be hard.
		_menus.Received(1).Remove(menu);
		await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}
}
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `dotnet test tests/CAS.SystemTemplate.Application.Tests --filter SystemMenuServiceTests`
Expected: FAIL — `SystemMenuService` does not exist.

- [ ] **Step 4: Write the interface**

`ISystemMenuService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public interface ISystemMenuService
{
	Task<ApiResponse<List<SystemMenuDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<SystemMenuDto>> GetByIdAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default);
	Task<ApiResponse<SystemMenuDto>> CreateAsync(CreateSystemMenuRequest request, CancellationToken ct = default);
	Task<ApiResponse<SystemMenuDto>> UpdateAsync(int id, UpdateSystemMenuRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
```

- [ ] **Step 5: Write the service**

`SystemMenuService.cs`:

```csharp
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public sealed class SystemMenuService(IUnitOfWork unitOfWork, IQueryExecutor executor) : ISystemMenuService
{
	private IGenericRepository<SystemMenu> Repository => unitOfWork.Repository<SystemMenu>();

	private IQueryable<SystemMenuDto> ProjectedQuery()
	{
		var types = unitOfWork.Repository<UserAccessType>().Query();
		var parents = Repository.Query();

		return from menu in Repository.Query()
			   join type in types on menu.UserAccessTypeId equals type.Id
			   select new SystemMenuDto(
				   menu.Id,
				   menu.UserAccessTypeId,
				   type.AccessType,
				   menu.MenuName,
				   menu.MenuPath,
				   menu.MenuIcon,
				   menu.ParentId,
				   parents.Where(p => p.Id == menu.ParentId).Select(p => p.MenuName).FirstOrDefault(),
				   menu.IsParent,
				   menu.IsSubParent,
				   menu.OrderBy);
	}

	public async Task<ApiResponse<List<SystemMenuDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			ProjectedQuery().OrderBy(m => m.AccessType).ThenBy(m => m.OrderBy ?? int.MaxValue)
				.ThenBy(m => m.MenuName), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<SystemMenuDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(ProjectedQuery().Where(m => m.Id == id), ct)
			?? throw NotFoundException.For(nameof(SystemMenu), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query().OrderBy(m => m.MenuName).Select(m => new DropDownDto(m.Id, m.MenuName)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<SystemMenuDto>> CreateAsync(
		CreateSystemMenuRequest request, CancellationToken ct = default)
	{
		await EnsureAccessTypeExistsAsync(request.UserAccessTypeId, ct);

		if (request.ParentId is { } parentId)
			await EnsureParentExistsAsync(parentId, ct);

		var entity = new SystemMenu
		{
			UserAccessTypeId = request.UserAccessTypeId,
			MenuName = request.MenuName,
			MenuPath = request.MenuPath,
			MenuIcon = request.MenuIcon,
			ParentId = request.ParentId,
			IsParent = request.IsParent,
			IsSubParent = request.IsSubParent,
			OrderBy = request.OrderBy
		};

		// system_menus has no audit columns; nothing to stamp.
		await Repository.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(entity.Id, ct);
	}

	public async Task<ApiResponse<SystemMenuDto>> UpdateAsync(
		int id, UpdateSystemMenuRequest request, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(SystemMenu), id);

		await EnsureAccessTypeExistsAsync(request.UserAccessTypeId, ct);

		if (request.ParentId is { } parentId)
		{
			if (parentId == id)
				throw new ConflictException("A menu cannot be its own parent.");

			await EnsureParentExistsAsync(parentId, ct);
			await EnsureNoCycleAsync(id, parentId, ct);
		}

		entity.UserAccessTypeId = request.UserAccessTypeId;
		entity.MenuName = request.MenuName;
		entity.MenuPath = request.MenuPath;
		entity.MenuIcon = request.MenuIcon;
		entity.ParentId = request.ParentId;
		entity.IsParent = request.IsParent;
		entity.IsSubParent = request.IsSubParent;
		entity.OrderBy = request.OrderBy;

		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(id, ct);
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(SystemMenu), id);

		// UserAccessRepository re-promotes a menu whose parent is missing to top level,
		// so deleting a parent would silently restructure the sidebar rather than fail.
		if (await Repository.ExistsAsync(m => m.ParentId == id, ct))
			throw new ConflictException(
				$"'{entity.MenuName}' still has child menus. Delete or reassign them first.");

		// Hard delete: system_menus has no is_active column.
		Repository.Remove(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Menu deleted.");
	}

	private async Task EnsureAccessTypeExistsAsync(int accessTypeId, CancellationToken ct)
	{
		if (!await unitOfWork.Repository<UserAccessType>()
			.ExistsAsync(t => t.Id == accessTypeId && t.IsActive, ct))
			throw new ConflictException($"Access type {accessTypeId} does not exist or is inactive.");
	}

	private async Task EnsureParentExistsAsync(int parentId, CancellationToken ct)
	{
		if (!await Repository.ExistsAsync(m => m.Id == parentId, ct))
			throw new ConflictException($"Parent menu {parentId} does not exist.");
	}

	/// <summary>Walks up from the proposed parent; reaching the edited menu means a cycle.</summary>
	private async Task EnsureNoCycleAsync(int menuId, int proposedParentId, CancellationToken ct)
	{
		var all = await executor.ToListAsync(Repository.Query(), ct);
		var byId = all.ToDictionary(m => m.Id);

		var cursor = proposedParentId;
		var hops = 0;

		while (byId.TryGetValue(cursor, out var node))
		{
			if (cursor == menuId)
				throw new ConflictException("That parent would create a cycle in the menu tree.");

			if (node.ParentId is not { } next) return;

			cursor = next;

			// Defensive: pre-existing bad data could already contain a cycle.
			if (++hops > all.Count)
				throw new ConflictException("That parent would create a cycle in the menu tree.");
		}
	}
}
```

- [ ] **Step 6: Write the validators**

`SystemMenuValidators.cs` — `menu_name`, `menu_path`, `menu_icon` are each `NVARCHAR(50)`:

```csharp
using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public sealed class CreateSystemMenuRequestValidator : AbstractValidator<CreateSystemMenuRequest>
{
	public CreateSystemMenuRequestValidator()
	{
		RuleFor(x => x.UserAccessTypeId).GreaterThan(0);
		RuleFor(x => x.MenuName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuPath).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuIcon).MaximumLength(50);
		RuleFor(x => x.OrderBy).GreaterThanOrEqualTo(0).When(x => x.OrderBy.HasValue);
	}
}

public sealed class UpdateSystemMenuRequestValidator : AbstractValidator<UpdateSystemMenuRequest>
{
	public UpdateSystemMenuRequestValidator()
	{
		RuleFor(x => x.UserAccessTypeId).GreaterThan(0);
		RuleFor(x => x.MenuName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuPath).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuIcon).MaximumLength(50);
		RuleFor(x => x.OrderBy).GreaterThanOrEqualTo(0).When(x => x.OrderBy.HasValue);
	}
}
```

- [ ] **Step 7: Run the full test suite**

Run: `dotnet test tests/CAS.SystemTemplate.Application.Tests`
Expected: PASS, 12 tests across the three classes.

- [ ] **Step 8: Commit**

```bash
git add tests src/CAS.SystemTemplate.Application/Features/SystemMenus
git commit -m "feat(api): add SystemMenus service with orphan and cycle guards"
```

---

### Task 4: Controllers

**Files:**
- Create: `src/CAS.SystemTemplate.Web.Server/Controllers/UserAccessTypesController.cs`
- Create: `src/CAS.SystemTemplate.Web.Server/Controllers/UserAccessController.cs`
- Create: `src/CAS.SystemTemplate.Web.Server/Controllers/SystemMenusController.cs`

**Interfaces:**
- Consumes: `IUserAccessTypeService` (Task 1), `IUserAccessService` (Task 2), `ISystemMenuService` (Task 3); `ApiControllerBase` and `HasPermission` from `Web.Server`.
- Produces: the REST surface the client consumes — `api/user-access-types`, `api/user-access`, `api/system-menus`, each with `GET /`, `GET /dropdown`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}`; plus `GET api/user-access/available-users`.

- [ ] **Step 1: Write UserAccessTypesController**

```csharp
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.UserAccessTypes;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/user-access-types")]
public class UserAccessTypesController(IUserAccessTypeService service) : ApiControllerBase
{
	[HttpGet]
	[HasPermission("useraccesstype.view")]
	public async Task<ActionResult<ApiResponse<List<UserAccessTypeDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("useraccesstype.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("useraccesstype.view")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("useraccesstype.create")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> Create(
		[FromBody] CreateUserAccessTypeRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("useraccesstype.edit")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> Update(
		int id, [FromBody] UpdateUserAccessTypeRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("useraccesstype.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
```

- [ ] **Step 2: Write UserAccessController**

Note the extra `available-users` route and that there is no `dropdown` route on this resource.

```csharp
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.UserAccesses;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/user-access")]
public class UserAccessController(IUserAccessService service) : ApiControllerBase
{
	[HttpGet]
	[HasPermission("useraccess.view")]
	public async Task<ActionResult<ApiResponse<List<UserAccessDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("available-users")]
	[HasPermission("useraccess.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetAvailableUsers(CancellationToken ct) =>
		Ok(await service.GetAvailableUsersAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("useraccess.view")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("useraccess.create")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> Create(
		[FromBody] CreateUserAccessRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("useraccess.edit")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> Update(
		int id, [FromBody] UpdateUserAccessRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("useraccess.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
```

- [ ] **Step 3: Write SystemMenusController**

```csharp
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.SystemMenus;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/system-menus")]
public class SystemMenusController(ISystemMenuService service) : ApiControllerBase
{
	[HttpGet]
	[HasPermission("systemmenu.view")]
	public async Task<ActionResult<ApiResponse<List<SystemMenuDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("systemmenu.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("systemmenu.view")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("systemmenu.create")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> Create(
		[FromBody] CreateSystemMenuRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("systemmenu.edit")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> Update(
		int id, [FromBody] UpdateSystemMenuRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("systemmenu.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
```

- [ ] **Step 4: Build and verify the routes are registered**

```bash
dotnet build CAS.SystemTemplate.Web.sln /consoleloggerparameters:NoSummary
```

Expected: `Build succeeded. 0 Warning(s) 0 Error(s)`.

Then start the app with the `http` profile and confirm all three resources appear in the OpenAPI document:

```bash
cd src/CAS.SystemTemplate.Web.Server && dotnet run --launch-profile http
curl -s http://localhost:5183/swagger/v1/swagger.json | grep -o '"/api/[a-z-]*' | sort -u
```

Expected to include `/api/user-access`, `/api/user-access-types`, `/api/system-menus`.

- [ ] **Step 5: Commit**

```bash
git add src/CAS.SystemTemplate.Web.Server/Controllers
git commit -m "feat(api): expose system configuration controllers"
```

---

### Task 5: Client data layer

**Files:**
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/types.ts`
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/api.ts`
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/queries.ts`
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/schema.ts`

**Interfaces:**
- Consumes: `createCrudApi` from `@shared/api/crudFactory`, `createCrudQueries` from `@shared/api/queryFactory`, `request` from `@shared/api/httpClient`, `DropDownDto` from `@shared/types/api.types`.
- Produces: `systemMenuQueries`, `userAccessQueries`, `userAccessTypeQueries`, `useAvailableUsers`; the TS interfaces mirroring each server DTO; the three yup schemas and their `*Defaults`.

- [ ] **Step 1: Write types.ts**

Hand-written to match the server DTOs exactly, following the note in `features/categories/types.ts`.

```typescript
// Hand-written to match the server DTOs exactly. Once the API is reachable,
// `npm run gen:api-types` produces api.generated.ts from its OpenAPI document;
// treat any disagreement between the two as a bug in this file.

export interface SystemMenuDto {
  id: number;
  userAccessTypeId: number;
  accessType: string;
  menuName: string;
  menuPath: string;
  menuIcon?: string | null;
  parentId?: number | null;
  parentName?: string | null;
  isParent?: boolean | null;
  isSubParent?: boolean | null;
  orderBy?: number | null;
}

export interface CreateSystemMenuRequest {
  userAccessTypeId: number;
  menuName: string;
  menuPath: string;
  menuIcon?: string | null;
  parentId?: number | null;
  isParent?: boolean | null;
  isSubParent?: boolean | null;
  orderBy?: number | null;
}

export type UpdateSystemMenuRequest = CreateSystemMenuRequest;

export interface UserAccessDto {
  id: number;
  userId: number;
  userFullName: string;
  userEmail: string;
  userAccessId: number;
  accessType: string;
  isActive: boolean;
  createdDate: string;
}

export interface CreateUserAccessRequest {
  userId: number;
  userAccessId: number;
}

export interface UpdateUserAccessRequest {
  userAccessId: number;
  isActive: boolean;
}

export interface UserAccessTypeDto {
  id: number;
  accessType: string;
  isActive: boolean;
  menuCount: number;
  activeGrantCount: number;
}

export interface CreateUserAccessTypeRequest {
  accessType: string;
}

export interface UpdateUserAccessTypeRequest {
  accessType: string;
  isActive: boolean;
}
```

- [ ] **Step 2: Write api.ts**

The `user-access` resource spreads the factory to add `available-users`, as the factory's doc comment describes.

```typescript
import { createCrudApi } from "@shared/api/crudFactory";
import { request } from "@shared/api/httpClient";
import type { DropDownDto } from "@shared/types/api.types";
import type {
  CreateSystemMenuRequest,
  CreateUserAccessRequest,
  CreateUserAccessTypeRequest,
  SystemMenuDto,
  UpdateSystemMenuRequest,
  UpdateUserAccessRequest,
  UpdateUserAccessTypeRequest,
  UserAccessDto,
  UserAccessTypeDto,
} from "@features/system-configuration/types";

export const systemMenusApi = createCrudApi<
  SystemMenuDto,
  CreateSystemMenuRequest,
  UpdateSystemMenuRequest
>("system-menus");

export const userAccessTypesApi = createCrudApi<
  UserAccessTypeDto,
  CreateUserAccessTypeRequest,
  UpdateUserAccessTypeRequest
>("user-access-types");

export const userAccessApi = {
  ...createCrudApi<UserAccessDto, CreateUserAccessRequest, UpdateUserAccessRequest>("user-access"),
  getAvailableUsers: () =>
    request<DropDownDto[]>({ url: "/api/user-access/available-users", method: "GET" }),
};
```

- [ ] **Step 3: Write queries.ts**

```typescript
import { useQuery, type UseQueryResult } from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DropDownDto } from "@shared/types/api.types";
import {
  systemMenusApi,
  userAccessApi,
  userAccessTypesApi,
} from "@features/system-configuration/api";
import type {
  CreateSystemMenuRequest,
  CreateUserAccessRequest,
  CreateUserAccessTypeRequest,
  SystemMenuDto,
  UpdateSystemMenuRequest,
  UpdateUserAccessRequest,
  UpdateUserAccessTypeRequest,
  UserAccessDto,
  UserAccessTypeDto,
} from "@features/system-configuration/types";

export const systemMenuQueries = createCrudQueries<
  SystemMenuDto,
  CreateSystemMenuRequest,
  UpdateSystemMenuRequest
>("system-menus", systemMenusApi);

export const userAccessTypeQueries = createCrudQueries<
  UserAccessTypeDto,
  CreateUserAccessTypeRequest,
  UpdateUserAccessTypeRequest
>("user-access-types", userAccessTypesApi);

export const userAccessQueries = createCrudQueries<
  UserAccessDto,
  CreateUserAccessRequest,
  UpdateUserAccessRequest
>("user-access", userAccessApi);

/** Users with no active grant yet. Not part of the CRUD factory surface. */
export function useAvailableUsers(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: ["user-access", "available-users"],
    queryFn: () => userAccessApi.getAvailableUsers(),
  });
}
```

- [ ] **Step 4: Write schema.ts**

Mirrors the FluentValidation rules from Tasks 1-3. The 50-character limits match the `NVARCHAR(50)` columns.

```typescript
import * as yup from "yup";

/** Mirror the server validators. The server validates too — this is for
 *  immediate feedback, not trust. */
export const systemMenuSchema = yup.object({
  userAccessTypeId: yup.number().min(1, "Access type is required.").required(),
  menuName: yup.string().trim().required("Menu name is required.").max(50, "Menu name must be 50 characters or fewer."),
  menuPath: yup.string().trim().required("Menu path is required.").max(50, "Menu path must be 50 characters or fewer."),
  menuIcon: yup.string().trim().max(50, "Icon must be 50 characters or fewer.").nullable(),
  parentId: yup.number().nullable(),
  isParent: yup.boolean().nullable(),
  isSubParent: yup.boolean().nullable(),
  orderBy: yup.number().min(0, "Order must be zero or greater.").nullable(),
});

export type SystemMenuFormValues = yup.InferType<typeof systemMenuSchema>;

export const systemMenuDefaults: SystemMenuFormValues = {
  userAccessTypeId: 0,
  menuName: "",
  menuPath: "",
  menuIcon: "",
  parentId: null,
  isParent: false,
  isSubParent: false,
  orderBy: null,
};

export const userAccessSchema = yup.object({
  userId: yup.number().min(1, "User is required.").required(),
  userAccessId: yup.number().min(1, "Access type is required.").required(),
  isActive: yup.boolean().required(),
});

export type UserAccessFormValues = yup.InferType<typeof userAccessSchema>;

export const userAccessDefaults: UserAccessFormValues = {
  userId: 0,
  userAccessId: 0,
  isActive: true,
};

export const userAccessTypeSchema = yup.object({
  accessType: yup
    .string()
    .trim()
    .required("Name is required.")
    .max(50, "Name must be 50 characters or fewer."),
  isActive: yup.boolean().required(),
});

export type UserAccessTypeFormValues = yup.InferType<typeof userAccessTypeSchema>;

export const userAccessTypeDefaults: UserAccessTypeFormValues = {
  accessType: "",
  isActive: true,
};
```

- [ ] **Step 5: Typecheck**

```bash
cd src/cas.systemtemplate.web.client && npm run typecheck
```

Expected: no errors.

- [ ] **Step 6: Commit**

```bash
git add src/cas.systemtemplate.web.client/src/features/system-configuration
git commit -m "feat(client): add system configuration data layer"
```

---

### Task 6: Client columns and dialogs

**Files:**
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/components/columns.tsx`
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/components/SystemMenuFormDialog.tsx`
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/components/UserAccessFormDialog.tsx`
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/components/UserAccessTypeFormDialog.tsx`

**Interfaces:**
- Consumes: Task 5's queries, types and schemas; `FormDialog`, `TextField`, `SelectField`, `Can`, `Badge`, `Button` from `@shared/components`; `applyServerErrors` from `@shared/lib/applyServerErrors`; `ApiError` from `@shared/api/httpClient`.
- Produces: `systemMenuColumns(onEdit, onDelete)`, `userAccessColumns(onEdit, onDelete)`, `userAccessTypeColumns(onEdit, onDelete)`, and the three dialog components.

- [ ] **Step 1: Note the field components these dialogs use**

`@shared/components/common/fields` is a directory with a barrel exporting exactly four
components. Their real signatures, which the code below depends on:

- `TextField({ name, label, placeholder?, type? })`
- `TextAreaField({ name, label, rows? })`
- `NumberField({ name, label, step? })` — registers with `valueAsNumber`, so use this for
  every numeric field rather than `TextField type="number"`.
- `SelectField({ name, label, options, placeholder?, numeric? })` where
  `options: { value: number | string; label: string }[]`. **Set `numeric` whenever the form
  value is a number** — Radix Select works in strings. There is **no `disabled` prop**; a
  field that must not be edited is rendered as read-only text instead.

- [ ] **Step 2: Write columns.tsx**

```tsx
import type { ColumnDef } from "@tanstack/react-table";
import { IconPencil, IconTrash } from "@tabler/icons-react";
import { Badge } from "@shared/components/ui/badge";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import type {
  SystemMenuDto,
  UserAccessDto,
  UserAccessTypeDto,
} from "@features/system-configuration/types";

function actionsColumn<T>(
  editPermission: string,
  deletePermission: string,
  deleteLabel: string,
  onEdit: (row: T) => void,
  onDelete: (row: T) => void,
): ColumnDef<T, unknown> {
  return {
    id: "actions",
    header: "",
    cell: ({ row }) => (
      <div className="flex justify-end gap-1">
        <Can permission={editPermission}>
          <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
            <IconPencil className="h-4 w-4" />
          </Button>
        </Can>
        <Can permission={deletePermission}>
          <Button
            variant="ghost"
            size="icon"
            onClick={() => onDelete(row.original)}
            aria-label={deleteLabel}
          >
            <IconTrash className="h-4 w-4" />
          </Button>
        </Can>
      </div>
    ),
  };
}

const dash = <span className="text-muted-foreground">—</span>;

export function systemMenuColumns(
  onEdit: (menu: SystemMenuDto) => void,
  onDelete: (menu: SystemMenuDto) => void,
): ColumnDef<SystemMenuDto, unknown>[] {
  return [
    { accessorKey: "menuName", header: "Menu" },
    { accessorKey: "menuPath", header: "Path" },
    { accessorKey: "accessType", header: "Access type" },
    {
      accessorKey: "parentName",
      header: "Parent",
      cell: ({ row }) => row.original.parentName ?? dash,
    },
    {
      accessorKey: "orderBy",
      header: "Order",
      cell: ({ row }) => row.original.orderBy ?? dash,
    },
    actionsColumn("systemmenu.edit", "systemmenu.delete", "Delete", onEdit, onDelete),
  ];
}

export function userAccessColumns(
  onEdit: (grant: UserAccessDto) => void,
  onDelete: (grant: UserAccessDto) => void,
): ColumnDef<UserAccessDto, unknown>[] {
  return [
    { accessorKey: "userFullName", header: "User" },
    { accessorKey: "userEmail", header: "Email" },
    { accessorKey: "accessType", header: "Access type" },
    {
      accessorKey: "isActive",
      header: "Status",
      cell: ({ row }) => (
        <Badge variant={row.original.isActive ? "default" : "secondary"}>
          {row.original.isActive ? "Active" : "Inactive"}
        </Badge>
      ),
    },
    actionsColumn("useraccess.edit", "useraccess.delete", "Deactivate", onEdit, onDelete),
  ];
}

export function userAccessTypeColumns(
  onEdit: (type: UserAccessTypeDto) => void,
  onDelete: (type: UserAccessTypeDto) => void,
): ColumnDef<UserAccessTypeDto, unknown>[] {
  return [
    { accessorKey: "accessType", header: "Name" },
    { accessorKey: "menuCount", header: "Menus" },
    { accessorKey: "activeGrantCount", header: "Users" },
    {
      accessorKey: "isActive",
      header: "Status",
      cell: ({ row }) => (
        <Badge variant={row.original.isActive ? "default" : "secondary"}>
          {row.original.isActive ? "Active" : "Inactive"}
        </Badge>
      ),
    },
    actionsColumn("useraccesstype.edit", "useraccesstype.delete", "Deactivate", onEdit, onDelete),
  ];
}
```

- [ ] **Step 3: Write UserAccessTypeFormDialog.tsx**

```tsx
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { userAccessTypeQueries } from "@features/system-configuration/queries";
import {
  userAccessTypeDefaults,
  userAccessTypeSchema,
  type UserAccessTypeFormValues,
} from "@features/system-configuration/schema";
import type { UserAccessTypeDto } from "@features/system-configuration/types";

interface Props {
  open: boolean;
  accessType: UserAccessTypeDto | undefined;
  onClose: () => void;
}

export function UserAccessTypeFormDialog({ open, accessType, onClose }: Props) {
  const form = useForm<UserAccessTypeFormValues>({
    resolver: yupResolver(userAccessTypeSchema),
    defaultValues: userAccessTypeDefaults,
  });

  const create = userAccessTypeQueries.useCreate();
  const update = userAccessTypeQueries.useUpdate();

  useEffect(() => {
    form.reset(
      accessType
        ? { accessType: accessType.accessType, isActive: accessType.isActive }
        : userAccessTypeDefaults,
    );
  }, [accessType, open, form]);

  async function onSubmit(values: UserAccessTypeFormValues) {
    try {
      if (accessType) {
        await update.mutateAsync({ id: accessType.id, payload: values });
        toast.success("Access type updated.");
      } else {
        // isActive is update-only; the server sets it to true on create.
        const { isActive: _ignored, ...payload } = values;
        await create.mutateAsync(payload);
        toast.success("Access type created.");
      }
      onClose();
    } catch (error) {
      if (applyServerErrors(form, Object.keys(userAccessTypeSchema.fields), error)) return;
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  return (
    <FormDialog
      open={open}
      title={accessType ? "Edit access type" : "New access type"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="accessType" label="Name" placeholder="Administrator" />
    </FormDialog>
  );
}
```

- [ ] **Step 4: Write UserAccessFormDialog.tsx**

The user picker is disabled when editing — `user_id` identifies the grant and is never reassigned.

```tsx
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { SelectField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import {
  useAvailableUsers,
  userAccessQueries,
  userAccessTypeQueries,
} from "@features/system-configuration/queries";
import {
  userAccessDefaults,
  userAccessSchema,
  type UserAccessFormValues,
} from "@features/system-configuration/schema";
import type { UserAccessDto } from "@features/system-configuration/types";

interface Props {
  open: boolean;
  grant: UserAccessDto | undefined;
  onClose: () => void;
}

export function UserAccessFormDialog({ open, grant, onClose }: Props) {
  const form = useForm<UserAccessFormValues>({
    resolver: yupResolver(userAccessSchema),
    defaultValues: userAccessDefaults,
  });

  const { data: accessTypes } = userAccessTypeQueries.useDropDown();
  const { data: availableUsers } = useAvailableUsers();
  const create = userAccessQueries.useCreate();
  const update = userAccessQueries.useUpdate();

  useEffect(() => {
    form.reset(
      grant
        ? { userId: grant.userId, userAccessId: grant.userAccessId, isActive: grant.isActive }
        : userAccessDefaults,
    );
  }, [grant, open, form]);

  async function onSubmit(values: UserAccessFormValues) {
    try {
      if (grant) {
        await update.mutateAsync({
          id: grant.id,
          payload: { userAccessId: values.userAccessId, isActive: values.isActive },
        });
        toast.success("Access grant updated.");
      } else {
        await create.mutateAsync({ userId: values.userId, userAccessId: values.userAccessId });
        toast.success("Access granted.");
      }
      onClose();
    } catch (error) {
      if (applyServerErrors(form, Object.keys(userAccessSchema.fields), error)) return;
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  const userOptions = (availableUsers ?? []).map((user) => ({ value: user.id, label: user.name }));

  return (
    <FormDialog
      open={open}
      title={grant ? "Edit access grant" : "Grant system access"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      {grant ? (
        // SelectField has no disabled prop, and a grant's user is never reassigned —
        // the user is shown as read-only text and userId stays in the form state.
        <div className="space-y-1.5">
          <p className="text-sm font-medium">User</p>
          <p className="text-sm text-muted-foreground">
            {grant.userFullName} ({grant.userEmail})
          </p>
        </div>
      ) : (
        <SelectField name="userId" label="User" options={userOptions} numeric />
      )}
      <SelectField
        name="userAccessId"
        label="Access type"
        numeric
        options={(accessTypes ?? []).map((type) => ({ value: type.id, label: type.name }))}
      />
    </FormDialog>
  );
}
```

- [ ] **Step 5: Write SystemMenuFormDialog.tsx**

The parent list excludes the row being edited, mirroring the server's self-parent guard.

```tsx
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { FormDialog } from "@shared/components/common/FormDialog";
import { NumberField, SelectField, TextField } from "@shared/components/common/fields";
import { ApiError } from "@shared/api/httpClient";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import {
  systemMenuQueries,
  userAccessTypeQueries,
} from "@features/system-configuration/queries";
import {
  systemMenuDefaults,
  systemMenuSchema,
  type SystemMenuFormValues,
} from "@features/system-configuration/schema";
import type { SystemMenuDto } from "@features/system-configuration/types";

interface Props {
  open: boolean;
  menu: SystemMenuDto | undefined;
  onClose: () => void;
}

export function SystemMenuFormDialog({ open, menu, onClose }: Props) {
  const form = useForm<SystemMenuFormValues>({
    resolver: yupResolver(systemMenuSchema),
    defaultValues: systemMenuDefaults,
  });

  const { data: accessTypes } = userAccessTypeQueries.useDropDown();
  const { data: menus } = systemMenuQueries.useList();
  const create = systemMenuQueries.useCreate();
  const update = systemMenuQueries.useUpdate();

  useEffect(() => {
    form.reset(
      menu
        ? {
            userAccessTypeId: menu.userAccessTypeId,
            menuName: menu.menuName,
            menuPath: menu.menuPath,
            menuIcon: menu.menuIcon ?? "",
            parentId: menu.parentId ?? null,
            isParent: menu.isParent ?? false,
            isSubParent: menu.isSubParent ?? false,
            orderBy: menu.orderBy ?? null,
          }
        : systemMenuDefaults,
    );
  }, [menu, open, form]);

  async function onSubmit(values: SystemMenuFormValues) {
    try {
      const payload = { ...values, menuIcon: values.menuIcon || null };
      if (menu) {
        await update.mutateAsync({ id: menu.id, payload });
        toast.success("Menu updated.");
      } else {
        await create.mutateAsync(payload);
        toast.success("Menu created.");
      }
      onClose();
    } catch (error) {
      if (applyServerErrors(form, Object.keys(systemMenuSchema.fields), error)) return;
      toast.error(error instanceof ApiError ? error.message : "Something went wrong.");
    }
  }

  // A menu cannot be its own parent; the server enforces this too.
  const parentOptions = [
    { value: 0, label: "— None —" },
    ...(menus ?? [])
      .filter((candidate) => candidate.id !== menu?.id)
      .map((candidate) => ({ value: candidate.id, label: candidate.menuName })),
  ];

  return (
    <FormDialog
      open={open}
      title={menu ? "Edit menu" : "New menu"}
      form={form}
      onSubmit={onSubmit}
      onClose={onClose}
    >
      <TextField name="menuName" label="Menu name" placeholder="System Configuration" />
      <TextField name="menuPath" label="Path" placeholder="/system-configuration" />
      <TextField name="menuIcon" label="Icon" placeholder="IconSettings" />
      <SelectField
        name="userAccessTypeId"
        label="Access type"
        numeric
        options={(accessTypes ?? []).map((type) => ({ value: type.id, label: type.name }))}
      />
      <SelectField name="parentId" label="Parent menu" numeric options={parentOptions} />
      <NumberField name="orderBy" label="Order" />
    </FormDialog>
  );
}
```

- [ ] **Step 6: Typecheck and lint**

```bash
cd src/cas.systemtemplate.web.client && npm run typecheck && npm run lint
```

Expected: no errors, no warnings.

- [ ] **Step 7: Commit**

```bash
git add src/cas.systemtemplate.web.client/src/features/system-configuration/components
git commit -m "feat(client): add system configuration tables and dialogs"
```

---

### Task 7: The page, the route, and the seed row

**Files:**
- Create: `src/cas.systemtemplate.web.client/src/shared/components/ui/tabs.tsx` (via `npx shadcn@latest add tabs` — it does not exist yet)
- Create: `src/cas.systemtemplate.web.client/src/features/system-configuration/pages/SystemConfigurationPage.tsx`
- Modify: `src/cas.systemtemplate.web.client/src/app/routes/routes.config.tsx`
- Modify: `src/cas.systemtemplate.web.client/src/app/routes/router.tsx`
- Create: `db/seed/003_system_configuration_menu.sql`

**Interfaces:**
- Consumes: everything from Tasks 5 and 6; `PageHeader`, `DataTable`, `ConfirmDialog`, `Can` from `@shared/components/common`; `useDisclosure` from `@shared/hooks/useDisclosure`; `Tabs` from `@shared/components/ui/tabs`.
- Produces: the `/system-configuration` route and the `system_menus` rows that surface it in the sidebar.

- [ ] **Step 1: Add the Tabs component**

`src/shared/components/ui/` has no `tabs.tsx` today — only `table.tsx` — so this page's
tabs do not exist yet and must be added before the page will compile:

```bash
cd src/cas.systemtemplate.web.client && npx shadcn@latest add tabs
```

Confirm it landed, and that it was written to the `ui/` directory `components.json` points at:

```bash
ls src/shared/components/ui/tabs.tsx
```

If shadcn writes it elsewhere, move it to `src/shared/components/ui/tabs.tsx` so the import
in Step 2 resolves.

- [ ] **Step 2: Write SystemConfigurationPage.tsx**

The active tab lives in the URL so a reload returns to the same tab.

```tsx
import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@shared/components/ui/tabs";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import {
  systemMenuColumns,
  userAccessColumns,
  userAccessTypeColumns,
} from "@features/system-configuration/components/columns";
import { SystemMenuFormDialog } from "@features/system-configuration/components/SystemMenuFormDialog";
import { UserAccessFormDialog } from "@features/system-configuration/components/UserAccessFormDialog";
import { UserAccessTypeFormDialog } from "@features/system-configuration/components/UserAccessTypeFormDialog";
import {
  systemMenuQueries,
  userAccessQueries,
  userAccessTypeQueries,
} from "@features/system-configuration/queries";
import type {
  SystemMenuDto,
  UserAccessDto,
  UserAccessTypeDto,
} from "@features/system-configuration/types";

type PendingDelete =
  | { kind: "menu"; row: SystemMenuDto }
  | { kind: "grant"; row: UserAccessDto }
  | { kind: "type"; row: UserAccessTypeDto };

/** A static table: this page's lists are small, so paging and sorting stay client-side. */
const staticTableProps = {
  page: 1,
  sortDirection: "asc" as const,
  onSort: () => undefined,
  onPageChange: () => undefined,
};

export default function SystemConfigurationPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const tab = searchParams.get("tab") ?? "menus";

  const menus = systemMenuQueries.useList();
  const grants = userAccessQueries.useList();
  const types = userAccessTypeQueries.useList();

  const removeMenu = systemMenuQueries.useRemove();
  const removeGrant = userAccessQueries.useRemove();
  const removeType = userAccessTypeQueries.useRemove();

  const menuDialog = useDisclosure<SystemMenuDto>();
  const grantDialog = useDisclosure<UserAccessDto>();
  const typeDialog = useDisclosure<UserAccessTypeDto>();

  const [pending, setPending] = useState<PendingDelete | undefined>();

  const isDeleting = removeMenu.isPending || removeGrant.isPending || removeType.isPending;

  async function confirmDelete() {
    if (!pending) return;
    try {
      if (pending.kind === "menu") {
        await removeMenu.mutateAsync(pending.row.id);
        toast.success("Menu deleted.");
      } else if (pending.kind === "grant") {
        await removeGrant.mutateAsync(pending.row.id);
        toast.success("Access grant deactivated.");
      } else {
        await removeType.mutateAsync(pending.row.id);
        toast.success("Access type deactivated.");
      }
    } catch (error) {
      // The server's 409 message names the guard that refused, so show it verbatim.
      toast.error(error instanceof Error ? error.message : "Could not complete that.");
    } finally {
      setPending(undefined);
    }
  }

  const deleteCopy: Record<PendingDelete["kind"], { title: string; description: string; label: string }> = {
    menu: {
      title: "Delete menu?",
      description:
        "This removes the sidebar entry permanently. If it is this page's own menu, the page stays reachable at /system-configuration.",
      label: "Delete",
    },
    grant: {
      title: "Deactivate access grant?",
      description: "The user loses access to this system at their next login.",
      label: "Deactivate",
    },
    type: {
      title: "Deactivate access type?",
      description: "The type is hidden from pickers. Existing menus and grants keep pointing at it.",
      label: "Deactivate",
    },
  };

  return (
    <>
      <PageHeader
        title="System Configuration"
        description="Menus, user access, and access types for this system."
        action={
          tab === "menus" ? (
            <Can permission="systemmenu.create">
              <Button onClick={() => menuDialog.open()}>New menu</Button>
            </Can>
          ) : tab === "user-access" ? (
            <Can permission="useraccess.create">
              <Button onClick={() => grantDialog.open()}>Grant access</Button>
            </Can>
          ) : (
            <Can permission="useraccesstype.create">
              <Button onClick={() => typeDialog.open()}>New access type</Button>
            </Can>
          )
        }
      />

      <Tabs value={tab} onValueChange={(value) => setSearchParams({ tab: value })}>
        <TabsList>
          <TabsTrigger value="menus">Menus</TabsTrigger>
          <TabsTrigger value="user-access">User Access</TabsTrigger>
          <TabsTrigger value="access-types">Access Types</TabsTrigger>
        </TabsList>

        <TabsContent value="menus">
          <DataTable
            columns={systemMenuColumns(menuDialog.open, (row) => setPending({ kind: "menu", row }))}
            data={menus.data ?? []}
            isLoading={menus.isLoading}
            total={menus.data?.length ?? 0}
            pageSize={menus.data?.length || 1}
            sortColumn="menuName"
            search=""
            onSearchChange={() => undefined}
            {...staticTableProps}
          />
        </TabsContent>

        <TabsContent value="user-access">
          <DataTable
            columns={userAccessColumns(grantDialog.open, (row) => setPending({ kind: "grant", row }))}
            data={grants.data ?? []}
            isLoading={grants.isLoading}
            total={grants.data?.length ?? 0}
            pageSize={grants.data?.length || 1}
            sortColumn="userFullName"
            search=""
            onSearchChange={() => undefined}
            {...staticTableProps}
          />
        </TabsContent>

        <TabsContent value="access-types">
          <DataTable
            columns={userAccessTypeColumns(typeDialog.open, (row) => setPending({ kind: "type", row }))}
            data={types.data ?? []}
            isLoading={types.isLoading}
            total={types.data?.length ?? 0}
            pageSize={types.data?.length || 1}
            sortColumn="accessType"
            search=""
            onSearchChange={() => undefined}
            {...staticTableProps}
          />
        </TabsContent>
      </Tabs>

      <SystemMenuFormDialog open={menuDialog.isOpen} menu={menuDialog.data} onClose={menuDialog.close} />
      <UserAccessFormDialog open={grantDialog.isOpen} grant={grantDialog.data} onClose={grantDialog.close} />
      <UserAccessTypeFormDialog
        open={typeDialog.isOpen}
        accessType={typeDialog.data}
        onClose={typeDialog.close}
      />

      <ConfirmDialog
        open={pending !== undefined}
        title={pending ? deleteCopy[pending.kind].title : ""}
        description={pending ? deleteCopy[pending.kind].description : ""}
        confirmLabel={pending ? deleteCopy[pending.kind].label : ""}
        isPending={isDeleting}
        onConfirm={confirmDelete}
        onCancel={() => setPending(undefined)}
      />
    </>
  );
}
```

- [ ] **Step 3: Register the route**

In `routes.config.tsx`, add to both maps:

```typescript
export const ROUTES = {
  dashboard: "/",
  categories: "/categories",
  items: "/items",
  systemConfiguration: "/system-configuration",
} as const;
```

```typescript
export const ROUTE_TITLES: Record<string, string> = {
  "/": "Dashboard",
  "/categories": "Categories",
  "/items": "Items",
  "/system-configuration": "System Configuration",
};
```

In `router.tsx`, add the import beside the existing page imports:

```tsx
import SystemConfigurationPage from "@features/system-configuration/pages/SystemConfigurationPage";
```

Then add the route **above the `// generate-module inserts routes above this line` comment**,
wrapped in `PermissionGuard` exactly as the `categories` and `items` entries are:

```tsx
{
  element: <PermissionGuard permission="systemmenu.view" />,
  children: [{ path: ROUTES.systemConfiguration, element: <SystemConfigurationPage /> }],
},
```

`systemmenu.view` gates the route because Menus is the default tab. A user holding only
`useraccess.view` reaches the page by URL but sees an empty Menus tab — acceptable, since
the per-tab `Can` guards still apply and the server enforces every read.

Leave the marker comment in place; `generate-module.mjs` inserts at it.

- [ ] **Step 4: Write the seed script**

`db/seed/003_system_configuration_menu.sql`. Idempotent, matching the style of `001`/`002`.

```sql
-- CORE AGILE SYSTEM: System Configuration menu rows.
-- Idempotent. Safe to re-run. Depends on 001_template_tables.sql.
--
-- The sidebar is a projection of system_menus, so this row is what makes the
-- page reachable from the navigation. The route itself is always reachable at
-- /system-configuration even with no row here.

INSERT INTO system_menus (user_access_type_id, menu_name, menu_path, menu_icon, parent_id, is_parent, is_sub_parent, order_by)
SELECT t.id, 'System Configuration', '/system-configuration', 'IconSettings', NULL, 0, 0, 900
FROM user_access_types t
WHERE t.access_type = 'Administrator'
  AND NOT EXISTS (
      SELECT 1 FROM system_menus m
      WHERE m.menu_path = '/system-configuration' AND m.user_access_type_id = t.id);
```

- [ ] **Step 5: Typecheck, lint, and build**

```bash
cd src/cas.systemtemplate.web.client && npm run typecheck && npm run lint && npm run build
```

Expected: all three succeed.

- [ ] **Step 6: Commit**

```bash
git add src/cas.systemtemplate.web.client db/seed/003_system_configuration_menu.sql
git commit -m "feat(client): add the System Configuration page"
```

---

### Task 8: End-to-end verification

**Files:**
- Modify: `docs/RUNTIME-ACCEPTANCE.md` (append a System Configuration section)

**Interfaces:**
- Consumes: the whole feature.
- Produces: a verified running system and a written acceptance section.

- [ ] **Step 1: Apply the seed scripts to the local database**

All three are idempotent. `001` and `002` are only partly applied to `core.agile.system.template` — `audit_logs`, `system_settings`, `categories`, and `items` are absent.

```bash
sqlcmd -S .\SQLEXPRESS -d core.agile.system.template -i db/seed/001_template_tables.sql
sqlcmd -S .\SQLEXPRESS -d core.agile.system.template -i db/seed/002_reference_module.sql
sqlcmd -S .\SQLEXPRESS -d core.agile.system.template -i db/seed/003_system_configuration_menu.sql
```

Confirm the menu row landed:

```bash
sqlcmd -S .\SQLEXPRESS -d core.agile.system.template -Q "SELECT menu_name, menu_path FROM system_menus WHERE menu_path = '/system-configuration'"
```

- [ ] **Step 2: Run the full test suite**

```bash
dotnet test CAS.SystemTemplate.Web.sln
```

Expected: PASS, 12 tests.

- [ ] **Step 3: Start both processes**

```bash
dotnet run --project src/CAS.SystemTemplate.Web.Server --launch-profile https
```

```bash
cd src/cas.systemtemplate.web.client && npm run dev
```

Then open `http://localhost:5173/cas/systemtemplate/system-configuration`.

- [ ] **Step 4: Verify each guard returns 409 with a readable message**

With a bearer token that carries the relevant permissions, confirm each of these is refused and the toast shows the server's message:

1. Deactivating your own account's access type → "it is the access type of your own account"
2. Deleting your own access grant → "it is your own account's access to this system"
3. Granting a second active grant to an already-granted user → "already has an active access grant"
4. Deleting a menu that has children → "still has child menus"
5. Setting a menu's parent to itself → "cannot be its own parent"
6. Deleting an access type that still has menus → "still has N menu(s)"

Record any message that differs from the service source; the message text is the feature.

- [ ] **Step 5: Verify the happy paths**

Create, edit, and delete one row on each of the three tabs. Confirm the list refreshes without a manual reload (the query factory invalidates the whole key space on every mutation), and that switching tabs updates `?tab=` in the URL and survives a reload.

- [ ] **Step 6: Append the acceptance section**

Add a `## System Configuration` section to `docs/RUNTIME-ACCEPTANCE.md` listing the six guard checks from Step 4 as numbered tasks, in the same style as that file's existing tasks.

- [ ] **Step 7: Commit**

```bash
git add docs/RUNTIME-ACCEPTANCE.md
git commit -m "docs: add System Configuration runtime acceptance checks"
```

---

## Notes for the implementer

**The sidebar is data, not code.** `Sidebar.tsx` renders from `useMenus()`, fed by a join of `user_access` and `system_menus`. Do not edit `Sidebar.tsx` to add this page — Task 7's seed row is what surfaces it. A consequence the spec accepts deliberately: an administrator can delete this page's own menu row and remove it from the navigation. The route stays reachable by URL, and the delete confirmation says so.

**Permissions are not seeded.** Every endpoint here is behind `[HasPermission(...)]`, and those strings come from the identity server's `permissions` claim. Until `systemmenu.*`, `useraccess.*`, and `useraccesstype.*` are issued for the relevant role, these endpoints return 403 no matter what the database contains. This is expected, not a bug in the module — see the README's "Where permission strings come from".

**The three schema constraints are load-bearing.** `user_access.id` is assigned by hand because the column is not an identity; `user_access` and `system_menus` get no interceptor stamping because neither is `IAuditableEntity`; `system_menus` is hard-deleted because it has no `is_active`. If a step seems to contradict the `Categories` reference module, that is why.
