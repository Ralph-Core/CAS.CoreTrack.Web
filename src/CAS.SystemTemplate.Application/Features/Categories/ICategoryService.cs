using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Categories;

public interface ICategoryService
{
	Task<ApiResponse<DataTableResponse<CategoryDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default);
	Task<ApiResponse<List<CategoryDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<CategoryDto>> GetByIdAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default);
	Task<ApiResponse<CategoryDto>> CreateAsync(CreateCategoryRequest request, CancellationToken ct = default);
	Task<ApiResponse<CategoryDto>> UpdateAsync(int id, UpdateCategoryRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
