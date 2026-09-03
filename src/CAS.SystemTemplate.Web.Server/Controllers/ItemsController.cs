using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.Items;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/items")]
public class ItemsController(IItemService service) : ApiControllerBase
{
	[HttpPost("table")]
	[HasPermission("item.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<ItemDto>>>> GetTable(
		[FromBody] DataTableRequest request, [FromQuery] int? categoryId, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, categoryId, ct));

	[HttpGet("{id:int}")]
	[HasPermission("item.view")]
	public async Task<ActionResult<ApiResponse<ItemDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("item.create")]
	public async Task<ActionResult<ApiResponse<ItemDto>>> Create(
		[FromBody] CreateItemRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("item.edit")]
	public async Task<ActionResult<ApiResponse<ItemDto>>> Update(
		int id, [FromBody] UpdateItemRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("item.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
