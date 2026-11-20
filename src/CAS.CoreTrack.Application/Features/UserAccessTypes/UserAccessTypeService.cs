using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

namespace CAS.CoreTrack.Application.Features.UserAccessTypes;

/// <summary>app.UserAccessTypes (ADR 0005).</summary>
public sealed class UserAccessTypeService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IDataTableBuilder dataTable) : IUserAccessTypeService
{
	private IGenericRepository<UserAccessType> Repository => unitOfWork.Repository<UserAccessType>();

	/// <summary>
	/// Server-owned. These names reach Dynamic LINQ, so they never come from the client.
	/// Named against UserAccessTypeDto, because the table is built from the projection
	/// below. The two counts are correlated subqueries rather than columns, so they stay
	/// out of both lists.
	/// </summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "AccessTypeName",
		SortableColumns = ["AccessTypeName", "AccessTypeCode", "DisplayOrder", "IsActive"],
		SearchableColumns = ["AccessTypeName", "AccessTypeCode"]
	};

	/// <summary>
	/// Ordered at the source when asked, before projecting: ordering the projection makes
	/// EF rebuild the DTO — the correlated counts included — inside the ORDER BY, which it
	/// cannot translate.
	/// </summary>
	private IQueryable<UserAccessTypeDto> ProjectedQuery(bool ordered = false)
	{
		var menuGrants = ActiveMenuGrants();
		var grants = unitOfWork.Repository<UserAccess>().Query();

		var types = ordered
			? Repository.Query().OrderBy(t => t.DisplayOrder ?? int.MaxValue).ThenBy(t => t.AccessTypeName)
			: Repository.Query();

		return types.Select(t => new UserAccessTypeDto
		{
			Id = t.UserAccessTypeId,
			AccessTypeCode = t.AccessTypeCode,
			AccessTypeName = t.AccessTypeName,
			DisplayOrder = t.DisplayOrder,
			IsActive = t.IsActive,
			MenuCount = menuGrants.Count(m => m.UserAccessTypeId == t.UserAccessTypeId),
			ActiveGrantCount = grants.Count(g => g.UserAccessTypeId == t.UserAccessTypeId && g.IsActive)
		});
	}

	/// <summary>Active grant rows of active menus: the menus a type actually shows.</summary>
	private IQueryable<UserAccessTypeMenu> ActiveMenuGrants() =>
		from grant in unitOfWork.Repository<UserAccessTypeMenu>().Query()
		join menu in unitOfWork.Repository<SystemMenu>().Query() on grant.MenuId equals menu.MenuId
		where grant.IsActive && menu.IsActive
		select grant;

	public async Task<ApiResponse<DataTableResponse<UserAccessTypeDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default)
	{
		var result = await dataTable.BuildProjectedAsync(ProjectedQuery(), request, TableOptions, ct);

		return ApiResponses.Ok(result);
	}

	public async Task<ApiResponse<List<UserAccessTypeDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(ProjectedQuery(ordered: true), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessTypeDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(ProjectedQuery().Where(t => t.Id == id), ct)
			?? throw NotFoundException.For(nameof(UserAccessType), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query()
				.Where(t => t.IsActive)
				.OrderBy(t => t.DisplayOrder ?? int.MaxValue).ThenBy(t => t.AccessTypeName)
				.Select(t => new DropDownDto(t.UserAccessTypeId, t.AccessTypeName)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessTypeDto>> CreateAsync(
		CreateUserAccessTypeRequest request, CancellationToken ct = default)
	{
		// Audit M2: System Configuration writes need a REAL Admin, whatever the permission grants say.
		await currentUser.EnsureRealAdminAsync(ct);

		// Scoped to active rows so a deactivated name can be reused.
		await EnsureNameIsFreeAsync(request.AccessTypeName, exceptId: null, ct);

		// Codes are compared by rules and queries (D1), so one spelling is stored.
		var code = request.AccessTypeCode.Trim().ToUpperInvariant();

		if (await Repository.ExistsAsync(t => t.AccessTypeCode.ToUpper() == code && t.IsActive, ct))
			throw new ConflictException($"An access type with code '{code}' already exists.");

		// UQ_UserAccessTypes_AccessTypeCode is not filtered (App_Schema.sql 2.1), so a code held
		// by a deactivated type cannot be reused either; refuse it here rather than as a SQL error.
		if (await Repository.ExistsAsync(t => t.AccessTypeCode.ToUpper() == code, ct))
			throw new ConflictException(
				$"Code '{code}' belongs to a deactivated access type and cannot be reused.");

		var entity = new UserAccessType
		{
			AccessTypeCode = code,
			AccessTypeName = request.AccessTypeName,
			DisplayOrder = request.DisplayOrder,
			IsActive = true
		};

		await Repository.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		// A new type has no menus and no grants yet, so the counts need no query.
		return ApiResponses.Ok(
			new UserAccessTypeDto
			{
				Id = entity.UserAccessTypeId,
				AccessTypeCode = entity.AccessTypeCode,
				AccessTypeName = entity.AccessTypeName,
				DisplayOrder = entity.DisplayOrder,
				IsActive = entity.IsActive
			},
			"Access type created.");
	}

	public async Task<ApiResponse<UserAccessTypeDto>> UpdateAsync(
		int id, UpdateUserAccessTypeRequest request, CancellationToken ct = default)
	{
		// Audit M2: System Configuration writes need a REAL Admin, whatever the permission grants say.
		await currentUser.EnsureRealAdminAsync(ct);

		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccessType), id);

		await EnsureNameIsFreeAsync(request.AccessTypeName, exceptId: id, ct);

		// Deactivating the type the caller's own grant points at would remove their
		// access on the next request, so it is refused rather than warned about.
		if (entity.IsActive && !request.IsActive)
			await EnsureNotCallersOwnTypeAsync(id, "deactivate", ct);

		// AccessTypeCode is deliberately not assigned: it is read-only after create (ADR 0005).
		entity.AccessTypeName = request.AccessTypeName;
		entity.DisplayOrder = request.DisplayOrder;
		entity.IsActive = request.IsActive;

		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(id, ct);
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		// Audit M2: System Configuration writes need a REAL Admin, whatever the permission grants say.
		await currentUser.EnsureRealAdminAsync(ct);

		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccessType), id);

		await EnsureNotCallersOwnTypeAsync(id, "delete", ct);

		var grantCount = await executor.CountAsync(
			unitOfWork.Repository<UserAccess>().Query().Where(g => g.UserAccessTypeId == id && g.IsActive), ct);
		if (grantCount > 0)
			throw new ConflictException(
				$"'{entity.AccessTypeName}' still has {grantCount} active user grant(s). Remove them first.");

		var menuCount = await executor.CountAsync(
			ActiveMenuGrants().Where(m => m.UserAccessTypeId == id), ct);
		if (menuCount > 0)
			throw new ConflictException(
				$"'{entity.AccessTypeName}' still sees {menuCount} menu(s). Remove it from those menus first.");

		// Soft delete (ADR 0002): app.UserAccessTypes has IsActive.
		entity.IsActive = false;
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Access type deactivated.");
	}

	private async Task EnsureNameIsFreeAsync(string name, int? exceptId, CancellationToken ct)
	{
		if (await Repository.ExistsAsync(
			t => t.AccessTypeName == name && t.IsActive && t.UserAccessTypeId != exceptId, ct))
			throw new ConflictException($"An access type named '{name}' already exists.");
	}

	private async Task EnsureNotCallersOwnTypeAsync(int accessTypeId, string verb, CancellationToken ct)
	{
		var userId = currentUser.UserId;
		if (userId is null) return;

		if (await unitOfWork.Repository<UserAccess>()
			.ExistsAsync(g => g.UserId == userId && g.UserAccessTypeId == accessTypeId && g.IsActive, ct))
			throw new ConflictException(
				$"Cannot {verb} this access type — it is the access type of your own account.");
	}
}
