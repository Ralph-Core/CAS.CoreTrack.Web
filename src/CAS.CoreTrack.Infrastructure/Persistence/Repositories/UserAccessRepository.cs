using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Authentication;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Infrastructure.Persistence.Repositories;

/// <summary>
/// Kept as a typed repository (CONVENTIONS: "A new entity gets no repository class") because the
/// menu tree is a three-table join plus an in-memory nesting pass, and verify_token joins a dbo
/// view to the app tables - neither is a single generic-repository query.
/// </summary>
public sealed class UserAccessRepository(CurrentApplicationDbContext db) : IUserAccessRepository
{
	public async Task<UserDto?> GetLoggedUserAsync(
		int userId, IReadOnlyCollection<string> accessTypeCodes, CancellationToken ct = default)
	{
		var user = await db.VwCombinedUserInformations.AsNoTracking()
			.Where(u => u.UserId == userId)
			.Select(u => new UserDto
			{
				UserId = u.UserId,
				ReferenceId = u.UserReferenceId,
				FirstName = u.FirstName,
				LastName = u.LastName,
				Email = u.UserEmail,
				DepartmentId = u.DepartmentId
			}).FirstOrDefaultAsync(ct);

		if (user is null || accessTypeCodes.Count == 0) return user;

		var primary = await ActiveTypes(accessTypeCodes)
			.OrderBy(t => t.DisplayOrder ?? int.MaxValue).ThenBy(t => t.AccessTypeCode)
			.Select(t => new { t.UserAccessTypeId, t.AccessTypeName })
			.FirstOrDefaultAsync(ct);

		return primary is null
			? user
			: user with { UserAccessId = primary.UserAccessTypeId, AccessType = primary.AccessTypeName };
	}

	public async Task<List<UserSystemMenuDto>> GetUserMenusAsync(IReadOnlyCollection<string> accessTypeCodes,
		IReadOnlyCollection<string>? withinAccessTypeCodes = null, CancellationToken ct = default)
	{
		if (accessTypeCodes.Count == 0) return [];

		var flat = await GrantedMenus(accessTypeCodes, withinAccessTypeCodes)
			.OrderBy(m => m.DisplayOrder ?? int.MaxValue).ThenBy(m => m.MenuName)
			.Select(m => new UserSystemMenuDto
			{
				MenuId = m.MenuId,
				MenuName = m.MenuName,
				Path = m.MenuPath,
				Icon = m.MenuIcon,
				ParentId = m.ParentMenuId,
				IsParent = m.IsParent,
				IsSubParent = m.IsSubParent
			}).ToListAsync(ct);

		// Nest children under parents; a menu whose parent is not in the caller's set stays
		// top-level so a misconfigured menu row is still reachable rather than silently invisible.
		var byId = flat.ToDictionary(m => m.MenuId);

		foreach (var menu in flat.Where(m => m.ParentId is not null))
			if (byId.TryGetValue(menu.ParentId!.Value, out var parent))
				parent.SubMenus.Add(menu);

		return flat
			.Where(m => m.ParentId is null || !byId.ContainsKey(m.ParentId.Value))
			.ToList();
	}

	public async Task<List<string>> GetUserMenuPathsAsync(IReadOnlyCollection<string> accessTypeCodes,
		IReadOnlyCollection<string>? withinAccessTypeCodes = null, CancellationToken ct = default)
	{
		if (accessTypeCodes.Count == 0) return [];

		return await GrantedMenus(accessTypeCodes, withinAccessTypeCodes)
			.Select(m => m.MenuPath).Distinct().ToListAsync(ct);
	}

	private IQueryable<UserAccessType> ActiveTypes(IReadOnlyCollection<string> accessTypeCodes) =>
		db.UserAccessTypes.AsNoTracking().Where(t => t.IsActive && accessTypeCodes.Contains(t.AccessTypeCode));

	/// <summary>
	/// App_Schema.sql DESIGN NOTES item 2: active SystemMenus granted through an active
	/// UserAccessTypeMenus row to one of the caller's active types. Written as MenuId IN
	/// (granted ids), which yields each menu once however many types grant it - the same rows
	/// as the note's SELECT DISTINCT, without making SQL compare every menu column.
	/// The UserAccess step of the note's query is done once, by ICurrentUser.
	/// </summary>
	/// <remarks>With <paramref name="withinAccessTypeCodes"/> (an Admin role preview's real types), a
	/// menu must also be granted to one of those: a preview never shows a menu its Admin lacks.</remarks>
	private IQueryable<SystemMenu> GrantedMenus(IReadOnlyCollection<string> accessTypeCodes,
		IReadOnlyCollection<string>? withinAccessTypeCodes)
	{
		var grantedMenuIds = GrantedMenuIds(accessTypeCodes);
		var menus = db.SystemMenus.AsNoTracking().Where(m => m.IsActive && grantedMenuIds.Contains(m.MenuId));

		if (withinAccessTypeCodes is null) return menus;

		var ceilingMenuIds = GrantedMenuIds(withinAccessTypeCodes);
		return menus.Where(m => ceilingMenuIds.Contains(m.MenuId));
	}

	private IQueryable<int> GrantedMenuIds(IReadOnlyCollection<string> accessTypeCodes) =>
		from type in ActiveTypes(accessTypeCodes)
		join grant in db.UserAccessTypeMenus.AsNoTracking()
			on type.UserAccessTypeId equals grant.UserAccessTypeId
		where grant.IsActive
		select grant.MenuId;
}
