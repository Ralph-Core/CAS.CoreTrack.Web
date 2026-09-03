using CAS.SystemTemplate.Application.Features.Authentication;

namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IUserAccessRepository
{
	Task<UserDto?> GetLoggedUserAsync(int userId, CancellationToken ct = default);
	Task<List<UserSystemMenuDto>> GetUserMenusAsync(int userId, CancellationToken ct = default);
	Task<List<string>> GetUserMenuPathsAsync(int userId, CancellationToken ct = default);
}
