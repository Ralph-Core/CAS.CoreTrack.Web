using CAS.CoreTrack.Application.Features.Authentication;

namespace CAS.CoreTrack.Application.Common.Interfaces;

/// <summary>
/// The signed-in user's record and menu tree. Every method takes the caller's EFFECTIVE access
/// type codes (<see cref="ICurrentUser.GetAccessTypeCodesAsync"/>) rather than a user id, so the
/// menus always match the permissions and nothing here re-derives who the caller acts as.
/// </summary>
public interface IUserAccessRepository
{
	/// <summary>The login from vw_combined_user_informations with its highest-ranked active type
	/// among <paramref name="accessTypeCodes"/>; null when the login is not in the view.</summary>
	Task<UserDto?> GetLoggedUserAsync(int userId, IReadOnlyCollection<string> accessTypeCodes, CancellationToken ct = default);

	Task<List<UserSystemMenuDto>> GetUserMenusAsync(IReadOnlyCollection<string> accessTypeCodes, CancellationToken ct = default);

	Task<List<string>> GetUserMenuPathsAsync(IReadOnlyCollection<string> accessTypeCodes, CancellationToken ct = default);
}
