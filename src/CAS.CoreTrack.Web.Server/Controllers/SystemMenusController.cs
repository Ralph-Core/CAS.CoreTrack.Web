using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.SystemMenus;
using CAS.CoreTrack.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

[Route("api/system-menus")]
public class SystemMenusController(ISystemMenuService service) : ApiControllerBase
{
	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<SystemMenuDto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	[HttpGet]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<List<SystemMenuDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("systemsettings.view")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("systemsettings.create")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> Create(
		[FromBody] CreateSystemMenuRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("systemsettings.edit")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> Update(
		int id, [FromBody] UpdateSystemMenuRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("systemsettings.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
