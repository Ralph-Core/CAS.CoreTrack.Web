using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Application.Features.Categories;
using Microsoft.AspNetCore.Mvc;

namespace CAS.SystemTemplate.Web.Server.Controllers;

[Route("api/categories")]
public class CategoriesController(ICategoryService service) : ApiControllerBase
{
	[HttpGet]
	public async Task<ActionResult<ApiResponse<List<CategoryDto>>>> GetAll(CancellationToken ct) =>
		Ok(await service.GetAllAsync(ct));

	[HttpGet("dropdown")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDropDown(CancellationToken ct) =>
		Ok(await service.GetDropDownAsync(ct));

	[HttpGet("{id:int}")]
	public async Task<ActionResult<ApiResponse<CategoryDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	[HttpPost]
	public async Task<ActionResult<ApiResponse<CategoryDto>>> Create(
		[FromBody] CreateCategoryRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	public async Task<ActionResult<ApiResponse<CategoryDto>>> Update(
		int id, [FromBody] UpdateCategoryRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
