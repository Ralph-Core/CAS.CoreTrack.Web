using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public sealed class SystemMenuService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable) : ISystemMenuService
{
	private IGenericRepository<SystemMenu> Repository => unitOfWork.Repository<SystemMenu>();

	/// <summary>
	/// Server-owned. These names reach Dynamic LINQ, so they never come from the client.
	/// Named against SystemMenuDto, not the entity, because the table is built from the
	/// projection below. ParentName is deliberately absent: it is a correlated subquery
	/// rather than a column, so sorting or searching it is not worth the translation risk.
	/// </summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "MenuName",
		SortableColumns = ["MenuName", "MenuPath", "AccessType", "OrderBy"],
		SearchableColumns = ["MenuName", "MenuPath", "AccessType"]
	};

	public async Task<ApiResponse<DataTableResponse<SystemMenuDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default)
	{
		var result = await dataTable.BuildProjectedAsync(ProjectedQuery(), request, TableOptions, ct);

		return ApiResponses.Ok(result);
	}

	/// <summary>
	/// Ordered at the source, before projecting. Ordering the projection instead makes EF
	/// rebuild the whole DTO — including the correlated parent-name subquery — inside the
	/// ORDER BY, which it cannot translate; the query then throws at materialisation
	/// rather than at compile time.
	/// </summary>
	private IQueryable<SystemMenuDto> ProjectedQuery(bool ordered = false)
	{
		var types = unitOfWork.Repository<UserAccessType>().Query();
		var parents = Repository.Query();

		var rows = from menu in Repository.Query()
				   join type in types on menu.UserAccessTypeId equals type.Id
				   select new { menu, type };

		if (ordered)
			rows = rows
				.OrderBy(r => r.type.AccessType)
				.ThenBy(r => r.menu.OrderBy ?? int.MaxValue)
				.ThenBy(r => r.menu.MenuName);

		return rows.Select(r => new SystemMenuDto(
			r.menu.Id,
			r.menu.UserAccessTypeId,
			r.type.AccessType,
			r.menu.MenuName,
			r.menu.MenuPath,
			r.menu.MenuIcon,
			r.menu.ParentId,
			parents.Where(p => p.Id == r.menu.ParentId).Select(p => p.MenuName).FirstOrDefault(),
			r.menu.IsParent,
			r.menu.IsSubParent,
			r.menu.OrderBy));
	}

	public async Task<ApiResponse<List<SystemMenuDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(ProjectedQuery(ordered: true), ct);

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

			// EnsureNoCycleAsync walks the full menu tree it already loads, so it also
			// confirms the proposed parent exists — a second, separate existence check
			// would just repeat that walk against stale/unrelated mock expectations.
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

	/// <summary>Walks up from the proposed parent; reaching the edited menu means a cycle.
	/// Also serves as the parent-exists check, since it already loads the full tree.</summary>
	private async Task EnsureNoCycleAsync(int menuId, int proposedParentId, CancellationToken ct)
	{
		var all = await executor.ToListAsync(Repository.Query(), ct);
		var byId = all.ToDictionary(m => m.Id);

		if (!byId.ContainsKey(proposedParentId))
			throw new ConflictException($"Parent menu {proposedParentId} does not exist.");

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
