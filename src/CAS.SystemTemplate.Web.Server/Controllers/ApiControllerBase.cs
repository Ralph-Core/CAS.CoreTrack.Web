using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[ApiController]
[Authorize]
public abstract class ApiControllerBase : ControllerBase;
