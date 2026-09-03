using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Authentication;

public interface IUserAuthenticationService
{
	Task<ApiResponse<UserDto>> VerifyTokenAsync(CancellationToken ct = default);
	Task<ApiResponse<List<UserSystemMenuDto>>> GetMenusAsync(CancellationToken ct = default);
	Task<ApiResponse<List<string>>> GetMenuPathsAsync(CancellationToken ct = default);
}
