using CAS.CoreTrack.Application.Features.Authentication;

namespace CAS.CoreTrack.Application.Common.Interfaces;

public interface IUserAccessRepository
{
	Task<UserDto?> GetLoggedUserAsync(int userId, CancellationToken ct = default);
	Task<List<UserSystemMenuDto>> GetUserMenusAsync(int userId, CancellationToken ct = default);
	Task<List<string>> GetUserMenuPathsAsync(int userId, CancellationToken ct = default);
}
