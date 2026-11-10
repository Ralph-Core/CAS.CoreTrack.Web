using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.UserAccesses;

public interface IUserAccessService
{
	Task<ApiResponse<DataTableResponse<UserAccessDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default);
	Task<ApiResponse<List<UserAccessDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<UserAccessDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>Users from vw_combined_user_informations who hold no active grant yet.</summary>
	Task<ApiResponse<List<DropDownDto>>> GetAvailableUsersAsync(CancellationToken ct = default);

	Task<ApiResponse<UserAccessDto>> CreateAsync(CreateUserAccessRequest request, CancellationToken ct = default);
	Task<ApiResponse<UserAccessDto>> UpdateAsync(int id, UpdateUserAccessRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
