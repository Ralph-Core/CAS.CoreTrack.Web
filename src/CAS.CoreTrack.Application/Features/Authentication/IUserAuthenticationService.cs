using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Authentication;

public interface IUserAuthenticationService
{
	Task<ApiResponse<UserDto>> VerifyTokenAsync(CancellationToken ct = default);
	Task<ApiResponse<UserMenusDto>> GetMenusAsync(CancellationToken ct = default);
	Task<ApiResponse<List<string>>> GetMenuPathsAsync(CancellationToken ct = default);
}
