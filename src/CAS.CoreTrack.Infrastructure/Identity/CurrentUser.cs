using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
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
public sealed class CurrentUser(IHttpContextAccessor accessor, IServiceProvider services, PreviewContext previewContext)
	: ICurrentUser
{
	// Resolved on demand rather than injected, to break constructor cycles:
	// CurrentApplicationDbContext is built with AuditableEntityInterceptor, and EmployeeDirectory
	// is built with ICurrentUser, and both of those depend on this class. Taking either as a
	// constructor parameter closes the loop, and the container recurses until the request hangs
	// with no log line and no database activity.
	private CurrentApplicationDbContext Db => services.GetRequiredService<CurrentApplicationDbContext>();
	private IEmployeeDirectory Directory => services.GetRequiredService<IEmployeeDirectory>();

	/// <summary>One request's access: the real types, the honoured preview (or null) and the
	/// effective types everything else sees. Real types leave this class only as the
	/// narrowing-only preview ceiling (GetPreviewCeilingAsync).</summary>
	private sealed record ResolvedAccess(
		IReadOnlyCollection<string> Real, string? Preview, IReadOnlyCollection<string> Effective);

	private ResolvedAccess? _access;
	private IReadOnlyCollection<string>? _permissions;

	public int? UserId =>
		int.TryParse(accessor.HttpContext?.User.FindFirst("user_id")?.Value, out var id) ? id : null;

	public string? Email => accessor.HttpContext?.User.FindFirst("email")?.Value;

	public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

	// The directory memoises the current employee for the request, so this is one query at most.
	public async ValueTask<int?> GetEmployeeIdAsync(CancellationToken ct = default) =>
		UserId is null ? null : await Directory.CurrentEmployeeIdAsync(ct);

	public async ValueTask<IReadOnlyCollection<string>> GetAccessTypeCodesAsync(CancellationToken ct = default) =>
		(await AccessAsync(ct)).Effective;

	public async ValueTask<AccessPreview> GetPreviewAsync(CancellationToken ct = default)
	{
		var access = await AccessAsync(ct);
		return new AccessPreview(access.Preview,
			access.Real.Contains(AccessTypeCodes.Admin, StringComparer.OrdinalIgnoreCase));
	}

	public async ValueTask<IReadOnlyCollection<string>?> GetPreviewCeilingAsync(CancellationToken ct = default)
	{
		var access = await AccessAsync(ct);
		return access.Preview is null ? null : access.Real;
	}

	public async ValueTask<bool> IsRealAdminAsync(CancellationToken ct = default) =>
		(await GetPreviewAsync(ct)).CanPreview;

	/// <summary>
	/// THE effective-access seam (ADR 0005): the only place that decides which access types this
	/// request acts as. Permissions (below), the menu tree, verify_token and record scope (ADR 0006)
	/// all derive from <see cref="ResolvedAccess.Effective"/>.
	/// <para>Order matters and is what prevents recursion: the REAL types are computed first, with
	/// no knowledge of any preview; <see cref="PreviewContext"/> is then handed those real types
	/// (it never calls back into this class) and answers with the preview to honour, if any. An
	/// honoured preview REPLACES the effective types with the one preview type, so it narrows the
	/// menus and the record scope; permissions are narrowed separately below.</para>
	/// </summary>
	private async ValueTask<ResolvedAccess> AccessAsync(CancellationToken ct)
	{
		if (_access is not null) return _access;

		var real = await ResolveRealAccessTypeCodesAsync(ct);
		var preview = previewContext.Resolve(real);
		return _access = new ResolvedAccess(real, preview, preview is null ? real : [preview]);
	}

	/// <summary>The caller's own access types from app.UserAccess plus HR_PERSONNEL when their email is
	/// on the HR access list (or else the Agent fallback), ignoring any preview. Only
	/// <see cref="AccessAsync"/> calls this.</summary>
	private async Task<IReadOnlyCollection<string>> ResolveRealAccessTypeCodesAsync(CancellationToken ct)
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

		// BR-PEV-011: an employee login whose email is on the live HR access list holds HR_PERSONNEL besides
		// the UserAccess types (its grants, menus and record scope follow from the code like any other type's).
		if (await IsOnHrAccessListAsync(db, userId, ct)) codes.Add(AccessTypeCodes.HrPersonnel);

		if (codes.Count > 0) return codes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

		// App_Schema.sql 2.4: "A user with no row is treated as Agent". Applies only when the
		// UserAccess rows AND the HR list give nothing, so a list-only user is HR only. Only an employee login
		// can be an Agent (it has an HRIS employee to own records); a client or unknown login
		// with no active access gets nothing.
		return await Directory.CurrentEmployeeIdAsync(ct) is not null ? [AccessTypeCodes.Agent] : [];
	}

	/// <summary>
	/// BR-PEV-011: the login's CANONICAL email (the super app's user record, as verify_token reads it;
	/// never the token's email claim) is on a live (<c>IsDeleted = 0</c>) app.HrAccessEmails row of scope
	/// SFR3_PEV, HR_PERSONNEL is an active type (ADR 0005: codes come from active types only), and the
	/// login is an employee login (a client login never holds HR). One query (<see cref="HrAccessListMatch"/>).
	/// The employee check only runs on a match and uses the directory's per-request memo (the record scope
	/// and the audit stamp read the same answer).
	/// </summary>
	private async Task<bool> IsOnHrAccessListAsync(CurrentApplicationDbContext db, int userId, CancellationToken ct)
	{
		var listed = await HrAccessListMatch(db, userId).AnyAsync(ct);

		return listed && await Directory.CurrentEmployeeIdAsync(ct) is not null;
	}

	/// <summary>
	/// The collation both sides of the HR-list email match are compared in (SEC H1). app.HrAccessEmails.Email is
	/// <c>Latin1_General_CI_AS</c>, while the login view's <c>user_email</c> keeps the super application column's
	/// collation; comparing the two as they are fails with SQL Server error 468 (collation conflict). One explicit,
	/// case-insensitive collation on BOTH sides removes the conflict and is what makes the match case-insensitive.
	/// </summary>
	internal const string HrEmailCollation = "Latin1_General_CI_AS";

	/// <summary>
	/// The HR-list match as one query: rows when the login's canonical email, trimmed, equals a live SFR3_PEV list
	/// email, trimmed, under <see cref="HrEmailCollation"/> on both sides (case-insensitive), and HR_PERSONNEL is an
	/// active type. A blank email never matches. Internal for the test that pins the SQL Server text.
	/// </summary>
	internal static IQueryable<int> HrAccessListMatch(CurrentApplicationDbContext db, int userId) =>
		from type in db.UserAccessTypes.AsNoTracking()
		where type.AccessTypeCode == AccessTypeCodes.HrPersonnel && type.IsActive
		where db.VwCombinedUserInformations.Any(u => u.UserId == userId && u.UserEmail.Trim() != ""
			&& db.HrAccessEmails.Any(h => !h.IsDeleted && h.Scope == HrAccessScopes.Sfr3Pev
				&& EF.Functions.Collate(h.Email.Trim(), HrEmailCollation)
					== EF.Functions.Collate(u.UserEmail.Trim(), HrEmailCollation)))
		select type.UserAccessTypeId;

	public async ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(CancellationToken ct = default)
	{
		if (_permissions is not null) return _permissions;

		var access = await AccessAsync(ct);
		var granted = await GrantsOfAsync(access.Effective, ct);
		if (access.Preview is null) return _permissions = granted;

		// Narrow, never widen: during a preview the caller holds a permission only if the preview
		// type grants it AND their real types do. Computed explicitly even though ADMIN holds every
		// permission today, so a grant that exists only on AGENT or HR_PERSONNEL never leaks to a
		// caller whose real access lacks it.
		var real = await GrantsOfAsync(access.Real, ct);
		return _permissions = granted.Intersect(real, StringComparer.OrdinalIgnoreCase).ToList();
	}

	/// <summary>Active permission codes granted to the given active access types.</summary>
	private async Task<IReadOnlyCollection<string>> GrantsOfAsync(IReadOnlyCollection<string> codes, CancellationToken ct)
	{
		if (codes.Count == 0) return [];

		var db = Db;

		return await (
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
