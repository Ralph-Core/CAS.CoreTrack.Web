using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

namespace CAS.CoreTrack.Application.Features.SystemMenus;

/// <summary>
/// app.SystemMenus holds each menu once; app.UserAccessTypeMenus grants it to access types
/// (ADR 0005; App_Schema.sql DESIGN NOTES item 2). Create and update take the full set of
/// granted types and make the map match it.
/// </summary>
public sealed class SystemMenuService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable,
	ICurrentUser currentUser,
	IDateTimeProvider clock) : ISystemMenuService
{
	private IGenericRepository<SystemMenu> Repository => unitOfWork.Repository<SystemMenu>();
	private IGenericRepository<UserAccessTypeMenu> Grants => unitOfWork.Repository<UserAccessTypeMenu>();
	private IGenericRepository<UserAccessType> Types => unitOfWork.Repository<UserAccessType>();

	/// <summary>
	/// Server-owned. These names reach Dynamic LINQ, so they never come from the client.
	/// Named against SystemMenuDto, not the entity, because the table is built from the
	/// projection below. ParentMenuName is deliberately absent: it is a correlated subquery
	/// rather than a column, so sorting or searching it is not worth the translation risk.
	/// The granted access types are a list, filled after paging, so they are absent too.
	/// </summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "MenuName",
		SortableColumns = ["MenuName", "MenuPath", "DisplayOrder", "IsActive"],
		SearchableColumns = ["MenuName", "MenuPath"]
	};

	public async Task<ApiResponse<DataTableResponse<SystemMenuDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default)
	{
		var result = await dataTable.BuildProjectedAsync(ProjectedQuery(), request, TableOptions, ct);
		result.Data = await WithAccessTypesAsync(result.Data, ct);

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
		var parents = Repository.Query();
		var menus = ordered
			? Repository.Query().OrderBy(m => m.DisplayOrder ?? int.MaxValue).ThenBy(m => m.MenuName)
			: Repository.Query();

		return menus.Select(m => new SystemMenuDto
		{
			Id = m.MenuId,
			MenuName = m.MenuName,
			MenuPath = m.MenuPath,
			MenuIcon = m.MenuIcon,
			ParentMenuId = m.ParentMenuId,
			ParentMenuName = parents.Where(p => p.MenuId == m.ParentMenuId).Select(p => p.MenuName).FirstOrDefault(),
			IsParent = m.IsParent,
			IsSubParent = m.IsSubParent,
			DisplayOrder = m.DisplayOrder,
			IsActive = m.IsActive
		});
	}

	private sealed record MenuGrant(int MenuId, int UserAccessTypeId, string AccessTypeName);

	/// <summary>One query for the whole page: the active grants of active types per menu.</summary>
	private async Task<List<SystemMenuDto>> WithAccessTypesAsync(IReadOnlyList<SystemMenuDto> menus, CancellationToken ct)
	{
		if (menus.Count == 0) return [];

		var menuIds = menus.Select(m => m.Id).ToList();
		var grants = await executor.ToListAsync(
			from grant in Grants.Query()
			join type in Types.Query() on grant.UserAccessTypeId equals type.UserAccessTypeId
			where menuIds.Contains(grant.MenuId) && grant.IsActive && type.IsActive
			orderby type.DisplayOrder ?? int.MaxValue, type.AccessTypeName
			select new MenuGrant(grant.MenuId, type.UserAccessTypeId, type.AccessTypeName), ct);

		var byMenu = grants.ToLookup(g => g.MenuId);

		return menus.Select(m => m with
		{
			UserAccessTypeIds = byMenu[m.Id].Select(g => g.UserAccessTypeId).ToList(),
			AccessTypeNames = byMenu[m.Id].Select(g => g.AccessTypeName).ToList()
		}).ToList();
	}

	public async Task<ApiResponse<List<SystemMenuDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(ProjectedQuery(ordered: true), ct);

		return ApiResponses.Ok(await WithAccessTypesAsync(data, ct));
	}

	public async Task<ApiResponse<SystemMenuDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(ProjectedQuery().Where(m => m.Id == id), ct)
			?? throw NotFoundException.For(nameof(SystemMenu), id);

		return ApiResponses.Ok((await WithAccessTypesAsync([data], ct))[0]);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query()
				.Where(m => m.IsActive)
				.OrderBy(m => m.MenuName)
				.Select(m => new DropDownDto(m.MenuId, m.MenuName)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<SystemMenuDto>> CreateAsync(
		CreateSystemMenuRequest request, CancellationToken ct = default)
	{
		// Audit M2: System Configuration writes need a REAL Admin, whatever the permission grants say.
		await currentUser.EnsureRealAdminAsync(ct);

		var typeIds = await EnsureAccessTypesActiveAsync(request.UserAccessTypeIds, ct);

		if (request.ParentMenuId is { } parentId)
			await EnsureParentIsActiveAsync(parentId, ct);

		var entity = new SystemMenu
		{
			MenuName = request.MenuName,
			MenuPath = request.MenuPath,
			MenuIcon = request.MenuIcon,
			ParentMenuId = request.ParentMenuId,
			IsParent = request.IsParent,
			IsSubParent = request.IsSubParent,
			DisplayOrder = request.DisplayOrder,
			IsActive = true
		};

		// Added with the menu, so EF fills MenuId on the grant rows in the same save.
		foreach (var typeId in typeIds)
			entity.UserAccessTypeMenus.Add(NewGrant(typeId));

		await Repository.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(entity.MenuId, ct);
	}

	public async Task<ApiResponse<SystemMenuDto>> UpdateAsync(
		int id, UpdateSystemMenuRequest request, CancellationToken ct = default)
	{
		// Audit M2: System Configuration writes need a REAL Admin, whatever the permission grants say.
		await currentUser.EnsureRealAdminAsync(ct);

		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(SystemMenu), id);

		if (request.ParentMenuId == id)
			throw new ConflictException("A menu cannot be its own parent.");

		var typeIds = await EnsureAccessTypesActiveAsync(request.UserAccessTypeIds, ct);

		// EnsureNoCycleAsync walks the full menu tree it already loads, so it also
		// confirms the proposed parent exists and is active.
		if (request.ParentMenuId is { } parentId)
			await EnsureNoCycleAsync(id, parentId, ct);

		if (entity.IsActive && !request.IsActive)
			await EnsureNoActiveChildrenAsync(entity, ct);

		entity.MenuName = request.MenuName;
		entity.MenuPath = request.MenuPath;
		entity.MenuIcon = request.MenuIcon;
		entity.ParentMenuId = request.ParentMenuId;
		entity.IsParent = request.IsParent;
		entity.IsSubParent = request.IsSubParent;
		entity.DisplayOrder = request.DisplayOrder;
		entity.IsActive = request.IsActive;

		Repository.Update(entity);
		await ReplaceAccessTypesAsync(id, typeIds, ct);

		// One save: the menu and its grant set change together or not at all.
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(id, ct);
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		// Audit M2: System Configuration writes need a REAL Admin, whatever the permission grants say.
		await currentUser.EnsureRealAdminAsync(ct);

		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(SystemMenu), id);

		// UserAccessRepository promotes a menu whose parent is not shown to top level, so
		// removing a parent would silently restructure the sidebar rather than fail.
		await EnsureNoActiveChildrenAsync(entity, ct);

		// Soft delete (ADR 0002): app.SystemMenus has IsActive, and an inactive menu is in no
		// one's menu tree. Its grant rows stay, so reactivating it restores the same access.
		entity.IsActive = false;
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Menu deactivated.");
	}

	/// <summary>
	/// Makes the active grants of ACTIVE types match <paramref name="typeIds"/>. Grants of an
	/// inactive type are not shown and not touched, so reactivating that type restores them.
	/// UQ_UserAccessTypeMenus_Type_Menu is not filtered, so a previously removed grant is
	/// reactivated rather than inserted again.
	/// </summary>
	private async Task ReplaceAccessTypesAsync(int menuId, IReadOnlyCollection<int> typeIds, CancellationToken ct)
	{
		var existing = await executor.ToListAsync(
			from grant in Grants.Query()
			join type in Types.Query() on grant.UserAccessTypeId equals type.UserAccessTypeId
			where grant.MenuId == menuId && type.IsActive
			select grant, ct);

		foreach (var grant in existing)
		{
			var wanted = typeIds.Contains(grant.UserAccessTypeId);
			if (grant.IsActive == wanted) continue;

			grant.IsActive = wanted;
			Grants.Update(grant);
		}

		foreach (var typeId in typeIds.Except(existing.Select(g => g.UserAccessTypeId)))
			await Grants.AddAsync(NewGrant(typeId, menuId), ct);
	}

	/// <summary>
	/// app.UserAccessTypeMenus has CreatedBy/CreatedAt but no UpdatedBy/UpdatedAt, so it is not
	/// an IAuditableRecord: CreatedAt is stamped here (design D6, ADR 0009). CreatedBy is stamped by
	/// the interceptor with the caller's EmployeeId, like every other "who" column (ADR 0010).
	/// </summary>
	private UserAccessTypeMenu NewGrant(int typeId, int menuId = 0) => new()
	{
		UserAccessTypeId = typeId,
		MenuId = menuId,
		IsActive = true,
		CreatedAt = clock.Now
	};

	/// <summary>Missing or inactive referenced rows answer 409; one check per id names the culprit.</summary>
	private async Task<IReadOnlyCollection<int>> EnsureAccessTypesActiveAsync(
		IReadOnlyList<int> requested, CancellationToken ct)
	{
		var typeIds = requested.Distinct().ToList();

		foreach (var typeId in typeIds)
			if (!await Types.ExistsAsync(t => t.UserAccessTypeId == typeId && t.IsActive, ct))
				throw new ConflictException($"Access type {typeId} does not exist or is inactive.");

		return typeIds;
	}

	private async Task EnsureParentIsActiveAsync(int parentId, CancellationToken ct)
	{
		if (!await Repository.ExistsAsync(m => m.MenuId == parentId && m.IsActive, ct))
			throw new ConflictException($"Parent menu {parentId} does not exist or is inactive.");
	}

	private async Task EnsureNoActiveChildrenAsync(SystemMenu entity, CancellationToken ct)
	{
		var id = entity.MenuId;
		if (await Repository.ExistsAsync(m => m.ParentMenuId == id && m.IsActive, ct))
			throw new ConflictException(
				$"'{entity.MenuName}' still has child menus. Delete or reassign them first.");
	}

	/// <summary>Walks up from the proposed parent; reaching the edited menu means a cycle.
	/// Also serves as the parent check, since it already loads the full tree.</summary>
	private async Task EnsureNoCycleAsync(int menuId, int proposedParentId, CancellationToken ct)
	{
		var all = await executor.ToListAsync(Repository.Query(), ct);
		var byId = all.ToDictionary(m => m.MenuId);

		if (!byId.TryGetValue(proposedParentId, out var parent) || !parent.IsActive)
			throw new ConflictException($"Parent menu {proposedParentId} does not exist or is inactive.");

		var cursor = proposedParentId;
		var hops = 0;

		while (byId.TryGetValue(cursor, out var node))
		{
			if (cursor == menuId)
				throw new ConflictException("That parent would create a cycle in the menu tree.");

			if (node.ParentMenuId is not { } next) return;

			cursor = next;

			// Defensive: pre-existing bad data could already contain a cycle.
			if (++hops > all.Count)
				throw new ConflictException("That parent would create a cycle in the menu tree.");
		}
	}
}
