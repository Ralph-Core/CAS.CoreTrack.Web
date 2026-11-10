using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

[Route("api/health")]
public class HealthController(IDateTimeProvider clock) : ApiControllerBase
{
	[HttpGet]
	[AllowAnonymous]
	public ActionResult<ApiResponse<object>> Get() =>
		Ok(ApiResponses.Ok<object>(new { status = "ok", serverTime = clock.Now }));
}
