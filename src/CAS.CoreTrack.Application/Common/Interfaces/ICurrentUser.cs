using CAS.CoreTrack.Application.Common.Access;

namespace CAS.CoreTrack.Application.Common.Interfaces;

public interface ICurrentUser
{
	/// <summary>
	/// The LOGIN id from the token (<c>login_credentials.id</c>). Use it only where the column is a
	/// login id by design: <c>app.UserAccess.UserId</c> (the key a grant is attached to). Every
	/// "who did it" column and every "own record" check uses <see cref="GetEmployeeIdAsync"/>
	/// (ADR 0010).
	/// </summary>
	int? UserId { get; }
	string? Email { get; }

	/// <summary>
	/// True when the request carries an authenticated principal, whatever its claims. Tells
	/// "nobody signed in" (a background job: no request, or an anonymous one) apart from "signed in
	/// with no usable <c>user_id</c>", which must never be allowed to write (ADR 0010).
	/// </summary>
	bool IsAuthenticated { get; }

	/// <summary>
	/// The caller's HRIS EmployeeId: the actor stamped into every <c>CreatedBy</c> / <c>UpdatedBy</c>
	/// and the id "own" (BR-SIG-002) compares (ADR 0010). Null when nobody is signed in, or when the
	/// login is not an active employee login found in the employee directory - such a login can read
	/// what its permissions allow but cannot change CoreTrack data. Resolved once per request.
	/// </summary>
	ValueTask<int?> GetEmployeeIdAsync(CancellationToken ct = default);

	/// <summary>
	/// The caller's effective access types as <c>AccessTypeCode</c>s (never display names; D1),
	/// from THIS application's app tables (ADR 0005), resolved on first use and kept for the
	/// request only. Permissions, menus and record scope all derive from this one set.
	/// An employee login whose canonical email (the super app's user record, not the token claim)
	/// is on the live app.HrAccessEmails list also holds HR_PERSONNEL (BR-PEV-011).
	/// An employee login with neither an active access row nor a listed email is an Agent
	/// (App_Schema.sql 2.4); any other login with none gets no codes.
	/// </summary>
	ValueTask<IReadOnlyCollection<string>> GetAccessTypeCodesAsync(CancellationToken ct = default);

	/// <summary>
	/// Permission codes granted to the effective access types of
	/// <see cref="GetAccessTypeCodesAsync"/>, resolved on first use and kept for the request
	/// only. Async because resolving them queries the database: the DbContext is registered with
	/// <c>EnableRetryOnFailure</c>, whose execution strategy must not be driven by a blocking wait.
	/// </summary>
	ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(CancellationToken ct = default);

	ValueTask<bool> HasPermissionAsync(string permission, CancellationToken ct = default);

	/// <summary>
	/// The Admin role preview honoured for this request, if any, and whether the caller's REAL
	/// access types allow one. When a preview is honoured, <see cref="GetAccessTypeCodesAsync"/>
	/// already returns the preview type only and <see cref="GetPermissionsAsync"/> the preview
	/// type's grants intersected with the real ones; this only reports it (payload, write block).
	/// </summary>
	ValueTask<AccessPreview> GetPreviewAsync(CancellationToken ct = default);

	/// <summary>
	/// The ceiling an Admin role preview may never exceed: during an honoured preview, the caller's
	/// REAL access type codes; null when no preview is honoured. For NARROWING ONLY: intersect what
	/// the effective codes yield with what these yield (menus do). Never grant, scope or authorise
	/// from it; access decisions use <see cref="GetAccessTypeCodesAsync"/> and <see cref="GetPermissionsAsync"/>.
	/// </summary>
	ValueTask<IReadOnlyCollection<string>?> GetPreviewCeilingAsync(CancellationToken ct = default);

	/// <summary>
	/// True when the caller's REAL access types (before any Admin role preview) include ADMIN.
	/// For NARROWING ONLY: an extra gate a write must ALSO pass on top of its <c>[HasPermission]</c>
	/// (System Configuration writes, security audit M2). Never grant, scope or authorise more from it;
	/// access decisions use <see cref="GetAccessTypeCodesAsync"/> and <see cref="GetPermissionsAsync"/>.
	/// </summary>
	ValueTask<bool> IsRealAdminAsync(CancellationToken ct = default);
}
