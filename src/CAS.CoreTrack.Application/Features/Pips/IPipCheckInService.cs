using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// pip.WeeklyCheckInLogs (Plan 05, ruling R11). Every call checks the PIP's scope first (404 for a missing, deleted or
/// hidden PIP or check-in); the check-in rules (BR-PIP-003/005/008) run under <c>PipReader.CheckInPolicy</c>, and
/// every change that can move the PIP's status recomputes it in the same save (BR-PIP-004).
/// </summary>
public interface IPipCheckInService
{
	/// <summary>
	/// BR-PIP-003 / BR-PIP-005: Admin, OM, BPM or the PIP's creator, never the subject; signed PIP or not. The PIP
	/// returns to Pending. Returns the PIP's detail.
	/// </summary>
	Task<ApiResponse<PipDetailDto>> AddAsync(int id, CreatePipCheckInRequest request, CancellationToken ct = default);

	/// <summary>BR-PIP-005: Admin, OM, BPM or the PIP's creator, until the employee signs that check-in. Returns the PIP's detail.</summary>
	Task<ApiResponse<PipDetailDto>> UpdateAsync(int id, int checkInId, UpdatePipCheckInRequest request, CancellationToken ct = default);

	/// <summary>BR-PIP-005 / BR-PIP-004: the subject signs the check-in (signature only, version checked); status recomputed.</summary>
	Task<ApiResponse> AcknowledgeAsync(int id, int checkInId, AcknowledgePipCheckInRequest request, CancellationToken ct = default);

	/// <summary>BR-PIP-008 / BR-PIP-004: Admin, OM, BPM any; the PIP's creator unsigned only; soft delete; status recomputed.</summary>
	Task<ApiResponse> DeleteAsync(int id, int checkInId, CancellationToken ct = default);
}
