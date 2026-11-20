using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.CoreTrack.Infrastructure.Identity;

/// <summary>
/// Reads identity from the bearer token and access from THIS application's app tables
/// (ADR 0005). The JWT is issued by the super application and proves identity only; what that
/// identity may do here is this application's business, so a grant or a revocation takes effect
/// on the next request rather than waiting for a token to be reissued.
///
/// Nothing here outlives the request: the scoped instance memoises the effective access types
/// and the permissions for one request, and there is no IMemoryCache, no static and no claim.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor accessor, IServiceProvider services)
	: ICurrentUser
{
	// Resolved on demand rather than injected, to break constructor cycles:
	// CurrentApplicationDbContext is built with AuditableEntityInterceptor, and EmployeeDirectory
	// is built with ICurrentUser, and both of those depend on this class. Taking either as a
	// constructor parameter closes the loop, and the container recurses until the request hangs
	// with no log line and no database activity.
	private CurrentApplicationDbContext Db => services.GetRequiredService<CurrentApplicationDbContext>();
	private IEmployeeDirectory Directory => services.GetRequiredService<IEmployeeDirectory>();

	private IReadOnlyCollection<string>? _accessTypeCodes;
	private IReadOnlyCollection<string>? _permissions;

	public int? UserId =>
		int.TryParse(accessor.HttpContext?.User.FindFirst("user_id")?.Value, out var id) ? id : null;

	public string? Email => accessor.HttpContext?.User.FindFirst("email")?.Value;

	public async ValueTask<IReadOnlyCollection<string>> GetAccessTypeCodesAsync(CancellationToken ct = default) =>
		_accessTypeCodes ??= await ResolveEffectiveAccessTypeCodesAsync(ct);

	/// <summary>
	/// THE effective-access seam (ADR 0005): the only place that decides which access types this
	/// request acts as. Permissions (below), the menu tree and verify_token all derive from its
	/// result, and record scope (ADR 0006) is meant to as well, so narrowing it here (e.g. an
	/// Admin previewing another role) narrows all of them together.
	/// </summary>
	private async Task<IReadOnlyCollection<string>> ResolveEffectiveAccessTypeCodesAsync(CancellationToken ct)
	{
		if (UserId is not { } userId) return [];

		var db = Db;

		// Async all the way down: the DbContext enables retry-on-failure, and blocking on
		// that execution strategy from a request thread deadlocks.
		var codes = await (
			from access in db.UserAccesses.AsNoTracking()
			where access.UserId == userId && access.IsActive
			join type in db.UserAccessTypes.AsNoTracking()
				on access.UserAccessTypeId equals type.UserAccessTypeId
			where type.IsActive
			orderby type.DisplayOrder ?? int.MaxValue, type.AccessTypeCode
			select type.AccessTypeCode)
			.ToListAsync(ct);

		if (codes.Count > 0) return codes.Distinct().ToList();

		// App_Schema.sql 2.4: "A user with no row is treated as Agent". Only an employee login
		// can be an Agent (it has an HRIS employee to own records); a client or unknown login
		// with no active access gets nothing.
		return await Directory.CurrentEmployeeIdAsync(ct) is not null ? [AccessTypeCodes.Agent] : [];
	}

	public async ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(CancellationToken ct = default)
	{
		if (_permissions is not null) return _permissions;

		var codes = await GetAccessTypeCodesAsync(ct);
		if (codes.Count == 0) return _permissions = [];

		var db = Db;

		return _permissions = await (
			from type in db.UserAccessTypes.AsNoTracking()
			where codes.Contains(type.AccessTypeCode) && type.IsActive
			join grant in db.UserAccessTypePermissions.AsNoTracking()
				on type.UserAccessTypeId equals grant.UserAccessTypeId
			where grant.IsActive
			join permission in db.Permissions.AsNoTracking()
				on grant.PermissionId equals permission.PermissionId
			where permission.IsActive
			select permission.PermissionCode)
			.Distinct()
			.ToListAsync(ct);
	}

	public async ValueTask<bool> HasPermissionAsync(string permission, CancellationToken ct = default)
	{
		var permissions = await GetPermissionsAsync(ct);
		return permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
	}
}
