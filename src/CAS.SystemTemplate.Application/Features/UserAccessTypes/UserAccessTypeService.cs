using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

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
		DefaultSortColumn = "AccessType",
		SortableColumns = ["AccessType", "IsActive"],
		SearchableColumns = ["AccessType"]
	};

	/// <summary>
	/// Ordered at the source when asked, before projecting: ordering the projection makes
	/// EF rebuild the DTO — the correlated counts included — inside the ORDER BY, which it
	/// cannot translate.
	/// </summary>
	private IQueryable<UserAccessTypeDto> ProjectedQuery(bool ordered = false)
	{
		var menus = unitOfWork.Repository<SystemMenu>().Query();
		var grants = unitOfWork.Repository<UserAccess>().Query();

		var types = ordered ? Repository.Query().OrderBy(t => t.AccessType) : Repository.Query();

		return types.Select(t => new UserAccessTypeDto(
			t.Id,
			t.AccessType,
			t.IsActive,
			menus.Count(m => m.UserAccessTypeId == t.Id),
			grants.Count(g => g.UserAccessId == t.Id && g.IsActive)));
	}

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
