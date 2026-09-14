using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.SystemMenus;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/system-menus")]
public class SystemMenusController(ISystemMenuService service) : ApiControllerBase
{
	[HttpPost("table")]
	[HasPermission("systemmenu.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<SystemMenuDto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	[HttpGet]
	[HasPermission("systemmenu.view")]
	public async Task<ActionResult<ApiResponse<List<SystemMenuDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("systemmenu.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("systemmenu.view")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("systemmenu.create")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> Create(
		[FromBody] CreateSystemMenuRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("systemmenu.edit")]
	public async Task<ActionResult<ApiResponse<SystemMenuDto>>> Update(
		int id, [FromBody] UpdateSystemMenuRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("systemmenu.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
