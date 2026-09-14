using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.Categories;
using CAS.SystemTemplate.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/categories")]
public class CategoriesController(ICategoryService service) : ApiControllerBase
{
	[HttpPost("table")]
	[HasPermission("category.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<CategoryDto>>>> GetTable(
		[FromBody] DataTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	[HttpGet]
	[HasPermission("category.view")]
	public async Task<ActionResult<ApiResponse<List<CategoryDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	[HasPermission("category.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	[HasPermission("category.view")]
	public async Task<ActionResult<ApiResponse<CategoryDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	[HasPermission("category.create")]
	public async Task<ActionResult<ApiResponse<CategoryDto>>> Create(
		[FromBody] CreateCategoryRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[HasPermission("category.edit")]
	public async Task<ActionResult<ApiResponse<CategoryDto>>> Update(
		int id, [FromBody] UpdateCategoryRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("category.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
