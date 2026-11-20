using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.SavedSignatures;

public interface ISavedSignatureService
{
	/// <summary>The caller's active signatures, newest first.</summary>
	Task<ApiResponse<List<SavedSignatureDto>>> GetMineAsync(CancellationToken ct = default);

	/// <summary>BR-SIG-003: 409 when the caller already has 3 active.</summary>
	Task<ApiResponse<SavedSignatureDto>> CreateAsync(CreateSavedSignatureRequest request, CancellationToken ct = default);

	/// <summary>BR-SIG-007: soft delete; another employee's id is a 404, as a missing one.</summary>
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
