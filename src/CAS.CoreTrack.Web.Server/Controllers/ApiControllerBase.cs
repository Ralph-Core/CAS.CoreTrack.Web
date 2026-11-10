using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

[ApiController]
[Authorize]
public abstract class ApiControllerBase : ControllerBase;
