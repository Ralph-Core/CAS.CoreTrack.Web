using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.UserAccessTypes;
using CAS.CoreTrack.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

[Route("api/user-access-types")]
public class UserAccessTypesController(IUserAccessTypeService service) : ApiControllerBase
{
	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<UserAccessTypeDto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	[HttpGet]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<List<UserAccessTypeDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("systemsettings.create")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> Create(
		[FromBody] CreateUserAccessTypeRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("systemsettings.edit")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> Update(
		int id, [FromBody] UpdateUserAccessTypeRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("systemsettings.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
