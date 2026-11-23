using CAS.CoreTrack.Application.Features.Authentication;

namespace CAS.CoreTrack.Application.Common.Interfaces;

/// <summary>
/// The signed-in user's record and menu tree. Every method takes the caller's EFFECTIVE access
/// type codes (<see cref="ICurrentUser.GetAccessTypeCodesAsync"/>) rather than a user id, so the
/// menus always match the permissions and nothing here re-derives who the caller acts as.
/// </summary>
public interface IUserAccessRepository
{
	/// <summary>The login from app.CombinedUserInformationView with its highest-ranked active type
	/// among <paramref name="accessTypeCodes"/>; null when the login is not in the view.</summary>
	Task<UserDto?> GetLoggedUserAsync(int userId, IReadOnlyCollection<string> accessTypeCodes, CancellationToken ct = default);

	/// <summary>The menu tree granted to <paramref name="accessTypeCodes"/>. When
	/// <paramref name="withinAccessTypeCodes"/> is not null (an Admin role preview's ceiling,
	/// <see cref="ICurrentUser.GetPreviewCeilingAsync"/>), only menus ALSO granted to one of those types.</summary>
	Task<List<UserSystemMenuDto>> GetUserMenusAsync(IReadOnlyCollection<string> accessTypeCodes,
		IReadOnlyCollection<string>? withinAccessTypeCodes = null, CancellationToken ct = default);

	/// <summary>The paths of <see cref="GetUserMenusAsync"/>'s menus, with the same narrowing.</summary>
	Task<List<string>> GetUserMenuPathsAsync(IReadOnlyCollection<string> accessTypeCodes,
		IReadOnlyCollection<string>? withinAccessTypeCodes = null, CancellationToken ct = default);
}
