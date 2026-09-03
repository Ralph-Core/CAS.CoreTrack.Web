using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/health")]
public class HealthController(IDateTimeProvider clock) : ApiControllerBase
{
	[HttpGet]
	[AllowAnonymous]
	public ActionResult<ApiResponse<object>> Get() =>
		Ok(ApiResponses.Ok<object>(new { status = "ok", serverTime = clock.Now }));

	/// <summary>Deliberately throws, so the error envelope can be verified end to end.</summary>
	[HttpGet("boom")]
	[AllowAnonymous]
	public ActionResult Boom() => throw new NotImplementedException("verification only");
}
