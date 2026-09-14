using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Authentication;

public sealed class UserAuthenticationService(IUnitOfWork unitOfWork, ICurrentUser currentUser)
	: IUserAuthenticationService
{
	private int UserId => currentUser.UserId
		?? throw new ForbiddenException("The token does not carry a user_id claim.");

	public async Task<ApiResponse<UserDto>> VerifyTokenAsync(CancellationToken ct = default)
	{
		var user = await unitOfWork.UserAccess.GetLoggedUserAsync(UserId, ct)
			?? throw new NotFoundException(
				$"User {UserId} has no active access record in this system.");

		// Attached here rather than in the repository: permissions are an authorization
		// concern that ICurrentUser already owns and caches for this request, and the
		// repository's job is the user record itself.
		return ApiResponses.Ok(user with { Permissions = await currentUser.GetPermissionsAsync(ct) });
	}

	public async Task<ApiResponse<List<UserSystemMenuDto>>> GetMenusAsync(CancellationToken ct = default) =>
		ApiResponses.Ok(await unitOfWork.UserAccess.GetUserMenusAsync(UserId, ct));

	public async Task<ApiResponse<List<string>>> GetMenuPathsAsync(CancellationToken ct = default) =>
		ApiResponses.Ok(await unitOfWork.UserAccess.GetUserMenuPathsAsync(UserId, ct));
}
