using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.UserAccesses;

public interface IUserAccessService
{
	Task<ApiResponse<DataTableResponse<UserAccessDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default);
	Task<ApiResponse<List<UserAccessDto>>> GetAllAsync(CancellationToken ct = default);
	Task<ApiResponse<UserAccessDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>Active logins from app.CombinedUserInformationView (a user may hold several types).</summary>
	Task<ApiResponse<List<DropDownDto>>> GetAvailableUsersAsync(CancellationToken ct = default);

	Task<ApiResponse<UserAccessDto>> CreateAsync(CreateUserAccessRequest request, CancellationToken ct = default);
	Task<ApiResponse<UserAccessDto>> UpdateAsync(int id, UpdateUserAccessRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
