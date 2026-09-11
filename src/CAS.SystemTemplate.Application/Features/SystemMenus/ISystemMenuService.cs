using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public interface ISystemMenuService
{
	Task<ApiResponse<List<SystemMenuDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<SystemMenuDto>> GetByIdAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default);
	Task<ApiResponse<SystemMenuDto>> CreateAsync(CreateSystemMenuRequest request, CancellationToken ct = default);
	Task<ApiResponse<SystemMenuDto>> UpdateAsync(int id, UpdateSystemMenuRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
