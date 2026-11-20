using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Authentication;

/// <summary>
/// Everything here derives from ICurrentUser's effective access types (ADR 0005), so the menus,
/// the codes and the permissions the client receives can never disagree with each other.
/// </summary>
public sealed class UserAuthenticationService(IUnitOfWork unitOfWork, ICurrentUser currentUser)
	: IUserAuthenticationService
{
	private int UserId => currentUser.UserId
		?? throw new ForbiddenException("The token does not carry a user_id claim.");

	public async Task<ApiResponse<UserDto>> VerifyTokenAsync(CancellationToken ct = default)
	{
		var userId = UserId;
		var codes = await currentUser.GetAccessTypeCodesAsync(ct);

		// An employee login always has at least the Agent fallback, so "no codes" means a
		// non-employee login with no active access in this system.
		if (codes.Count == 0)
			throw new NotFoundException($"User {userId} has no active access in this system.");

		var user = await unitOfWork.UserAccess.GetLoggedUserAsync(userId, codes, ct)
			?? throw new NotFoundException($"User {userId} was not found.");

		// Attached here rather than in the repository: access is an authorization concern that
		// ICurrentUser already owns and memoises for this request. During an Admin preview the
		// codes and permissions are already the narrowed ones; the user's identity is unchanged.
		var preview = await currentUser.GetPreviewAsync(ct);
		return ApiResponses.Ok(user with
		{
			AccessTypes = codes,
			Permissions = await currentUser.GetPermissionsAsync(ct),
			Preview = preview.Code,
			CanPreview = preview.CanPreview
		});
	}

	public async Task<ApiResponse<UserMenusDto>> GetMenusAsync(CancellationToken ct = default)
	{
		_ = UserId;
		var codes = await currentUser.GetAccessTypeCodesAsync(ct);
		var preview = await currentUser.GetPreviewAsync(ct);
		// During an Admin role preview: the preview type's menus within the Admin's own (never add).
		var ceiling = await currentUser.GetPreviewCeilingAsync(ct);

		return ApiResponses.Ok(new UserMenusDto(codes, await unitOfWork.UserAccess.GetUserMenusAsync(codes, ceiling, ct),
			preview.Code, preview.CanPreview));
	}

	public async Task<ApiResponse<List<string>>> GetMenuPathsAsync(CancellationToken ct = default)
	{
		_ = UserId;
		var codes = await currentUser.GetAccessTypeCodesAsync(ct);
		var ceiling = await currentUser.GetPreviewCeilingAsync(ct);

		return ApiResponses.Ok(await unitOfWork.UserAccess.GetUserMenuPathsAsync(codes, ceiling, ct));
	}
}
