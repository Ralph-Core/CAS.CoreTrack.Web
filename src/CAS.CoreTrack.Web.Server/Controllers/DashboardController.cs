using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

[Route("api/dashboard")]
public class DashboardController(IHomeService service) : ApiControllerBase
{
	[HttpGet("home")]
	[HasPermission("global.view")]
	public async Task<ActionResult<ApiResponse<HomeDto>>> GetHome(CancellationToken ct) =>
		Ok(await service.GetHomeAsync(ct));
}
