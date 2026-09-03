using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/authentication")]
public class AuthenticationController(IUserAuthenticationService service) : ApiControllerBase
{
	[HttpGet("verify_token")]
	public async Task<ActionResult<ApiResponse<UserDto>>> VerifyToken(CancellationToken ct) =>
		Ok(await service.VerifyTokenAsync(ct));

	[HttpGet("user_menus")]
	public async Task<ActionResult<ApiResponse<List<UserSystemMenuDto>>>> UserMenus(CancellationToken ct) =>
		Ok(await service.GetMenusAsync(ct));

	[HttpGet("user_menu_paths")]
	public async Task<ActionResult<ApiResponse<List<string>>>> UserMenuPaths(CancellationToken ct) =>
		Ok(await service.GetMenuPathsAsync(ct));
}
