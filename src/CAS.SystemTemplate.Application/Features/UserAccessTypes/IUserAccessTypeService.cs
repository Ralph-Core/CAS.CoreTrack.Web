using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

public interface IUserAccessTypeService
{
	Task<ApiResponse<DataTableResponse<UserAccessTypeDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default);
	Task<ApiResponse<List<UserAccessTypeDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<UserAccessTypeDto>> GetByIdAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default);
	Task<ApiResponse<UserAccessTypeDto>> CreateAsync(CreateUserAccessTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse<UserAccessTypeDto>> UpdateAsync(int id, UpdateUserAccessTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
