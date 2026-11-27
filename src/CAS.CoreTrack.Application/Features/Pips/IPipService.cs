using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// pip.Sessions (Plan 05). Every record call goes through <c>IRecordScope</c> under <c>ScopePolicies.EmployeeRecord</c>
/// (ADR 0006; HR reaches no PIP, decision #2 = D2): a PIP outside the caller's scope answers 404, a rule broken on a
/// visible PIP 409. The check-ins are <see cref="IPipCheckInService"/>'s.
/// </summary>
public interface IPipService
{
	/// <summary>Ruling R15: the scoped table with the old dashboard's filters (search, department, business unit).</summary>
	Task<ApiResponse<DataTableResponse<PipListItemDto>>> GetTableAsync(PipTableRequest request, CancellationToken ct = default);

	/// <summary>Ruling R15: the dashboard tiles (Total / Pending / Completed) over exactly the rows the table lists.</summary>
	Task<ApiResponse<PipDashboardSummaryDto>> GetDashboardSummaryAsync(PipDashboardSummaryRequest request, CancellationToken ct = default);

	/// <summary>PIPs about the signed-in employee, every status, newest first ("My records", BR-ACC-002).</summary>
	Task<ApiResponse<List<PipListItemDto>>> GetMineAsync(CancellationToken ct = default);

	/// <summary>One PIP with its issues, signatures, live check-ins and the caller's flags (ruling R15).</summary>
	Task<ApiResponse<PipDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>BR-PIP-002 / BR-PIP-003 / ruling R8: the default issue count and the active review objectives.</summary>
	Task<ApiResponse<PipFormDto>> GetFormAsync(CancellationToken ct = default);

	/// <summary>
	/// Ruling R7: the L1 / L2 Manager picker, as the old <c>managers_dropdown</c>: active operations employees whose
	/// position names a Team Lead or a Manager (EmployeeRepository.cs:42-55), by name.
	/// </summary>
	Task<ApiResponse<List<DropDownDto>>> GetManagersAsync(CancellationToken ct = default);

	/// <summary>
	/// BR-PIP-001/002/007, BR-SIG-001, BR-ACC-004: Pending, supervisor-signed, review length computed, department and
	/// position titles copied from HRIS.
	/// </summary>
	Task<ApiResponse<PipDetailDto>> CreateAsync(CreatePipRequest request, CancellationToken ct = default);

	/// <summary>BR-SIG-002 / ruling R9: until the employee signs the PIP; issues replaced, review length recomputed.</summary>
	Task<ApiResponse<PipDetailDto>> UpdateAsync(int id, UpdatePipRequest request, CancellationToken ct = default);

	/// <summary>BR-PIP-008 / BR-SIG-007: soft delete; check-ins kept and unreachable with it.</summary>
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);

	/// <summary>Ruling R10 / BR-PIP-004: the subject signs the PIP (signature only); the status is recomputed.</summary>
	Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgePipRequest request, CancellationToken ct = default);
}
