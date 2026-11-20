using CAS.CoreTrack.Application.Common.Access;

namespace CAS.CoreTrack.Application.Common.Interfaces;

public interface ICurrentUser
{
	int? UserId { get; }
	string? Email { get; }

	/// <summary>
	/// The caller's effective access types as <c>AccessTypeCode</c>s (never display names; D1),
	/// from THIS application's app tables (ADR 0005), resolved on first use and kept for the
	/// request only. Permissions, menus and record scope all derive from this one set.
	/// An employee login with no active access is an Agent (App_Schema.sql 2.4); any other
	/// login with none gets no codes.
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
