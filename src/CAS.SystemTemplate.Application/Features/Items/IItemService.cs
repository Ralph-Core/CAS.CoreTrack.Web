using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.Items;

public interface IItemService
{
	Task<ApiResponse<DataTableResponse<ItemDto>>> GetTableAsync(
		DataTableRequest request, int? categoryId, CancellationToken ct = default);
	Task<ApiResponse<ItemDto>> GetByIdAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<ItemDto>> CreateAsync(CreateItemRequest request, CancellationToken ct = default);
	Task<ApiResponse<ItemDto>> UpdateAsync(int id, UpdateItemRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
