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
}
