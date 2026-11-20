using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.UserAccesses;
using CAS.CoreTrack.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

[Route("api/user-access")]
public class UserAccessController(IUserAccessService service) : ApiControllerBase
{
	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<UserAccessDto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	[HttpGet]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<List<UserAccessDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("available-users")]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetAvailableUsers(CancellationToken ct) =>
		Ok(await service.GetAvailableUsersAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("systemsettings.create")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> Create(
		[FromBody] CreateUserAccessRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("systemsettings.edit")]
	public async Task<ActionResult<ApiResponse<UserAccessDto>>> Update(
		int id, [FromBody] UpdateUserAccessRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("systemsettings.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
