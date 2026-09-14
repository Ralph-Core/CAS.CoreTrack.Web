using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.UserAccesses;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/user-access")]
public class UserAccessController(IUserAccessService service) : ApiControllerBase
{
	[HttpPost("table")]
	[HasPermission("useraccess.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<UserAccessDto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	[HttpGet]
	[HasPermission("useraccess.view")]
	public async Task<ActionResult<ApiResponse<List<UserAccessDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("available-users")]
	[HasPermission("useraccess.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetAvailableUsers(CancellationToken ct) =>
		Ok(await service.GetAvailableUsersAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("useraccess.view")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("useraccess.create")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> Create(
		[FromBody] CreateUserAccessRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("useraccess.edit")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> Update(
		int id, [FromBody] UpdateUserAccessRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("useraccess.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
