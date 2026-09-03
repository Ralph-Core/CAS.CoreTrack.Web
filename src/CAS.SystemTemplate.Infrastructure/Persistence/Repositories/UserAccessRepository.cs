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
