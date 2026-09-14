using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.UserAccessTypes;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/user-access-types")]
public class UserAccessTypesController(IUserAccessTypeService service) : ApiControllerBase
{
	[HttpPost("table")]
	[HasPermission("useraccesstype.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<UserAccessTypeDto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	[HttpGet]
	[HasPermission("useraccesstype.view")]
	public async Task<ActionResult<ApiResponse<List<UserAccessTypeDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("useraccesstype.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("useraccesstype.view")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("useraccesstype.create")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> Create(
		[FromBody] CreateUserAccessTypeRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("useraccesstype.edit")]
	public async Task<ActionResult<ApiResponse<UserAccessTypeDto>>> Update(
		int id, [FromBody] UpdateUserAccessTypeRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("useraccesstype.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
