using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.SystemTemplate.Infrastructure.Identity;

/// <summary>
/// Reads identity from the bearer token and permissions from THIS application's
/// database. The JWT is issued by the super application and proves identity only; what
/// that identity may do here is this application's business, so a grant takes effect on
/// the next request rather than waiting for a token to be reissued.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor accessor, IServiceProvider services)
	: ICurrentUser
{
	// Resolved on demand rather than injected, to break a constructor cycle:
	// CurrentApplicationDbContext is built with AuditableEntityInterceptor, which itself
	// depends on ICurrentUser. Taking the DbContext as a constructor parameter closes
	// that loop, and the container recurses until the request hangs — with no log line
	// and no database activity, because it never gets as far as either.
	private CurrentApplicationDbContext Db => services.GetRequiredService<CurrentApplicationDbContext>();

	// Cached for the scope so a request that checks several permissions — the filter,
	// then a service — queries once.
	private IReadOnlyCollection<string>? _permissions;

	public int? UserId =>
		int.TryParse(accessor.HttpContext?.User.FindFirst("user_id")?.Value, out var id) ? id : null;

	public string? Email => accessor.HttpContext?.User.FindFirst("email")?.Value;

	public async ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(
		CancellationToken ct = default)
	{
		if (_permissions is not null) return _permissions;

		var userId = UserId;
		if (userId is null) return _permissions = [];

		var db = Db;

		// Async all the way down: the DbContext enables retry-on-failure, and blocking on
		// that execution strategy from a request thread deadlocks.
		return _permissions = await (
			from access in db.UserAccesses.AsNoTracking()
			where access.UserId == userId && access.IsActive
			join grant in db.UserAccessTypePermissions.AsNoTracking()
				on access.UserAccessId equals grant.UserAccessTypeId
			where grant.IsActive
			join permission in db.Permissions.AsNoTracking()
				on grant.PermissionId equals permission.Id
			where permission.IsActive
			select permission.Name)
			.Distinct()
			.ToListAsync(ct);
	}

	public async ValueTask<bool> HasPermissionAsync(string permission, CancellationToken ct = default)
	{
		var permissions = await GetPermissionsAsync(ct);
		return permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
	}
}
