namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface ICurrentUser
{
	int? UserId { get; }
	string? Email { get; }

	/// <summary>
	/// Permissions granted to this user in THIS application's database, resolved on
	/// first use and cached for the request. Async because resolving them queries the
	/// database: the DbContext is registered with <c>EnableRetryOnFailure</c>, whose
	/// execution strategy must not be driven by a blocking wait.
	/// </summary>
	ValueTask<IReadOnlyCollection<string>> GetPermissionsAsync(CancellationToken ct = default);

	ValueTask<bool> HasPermissionAsync(string permission, CancellationToken ct = default);
}
