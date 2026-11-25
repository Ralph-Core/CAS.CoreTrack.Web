using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// scr.Scorecards. Every call goes through <c>IRecordScope</c> under <c>ScopePolicies.EmployeeRecord</c>
/// (ADR 0006): a record outside the caller's scope answers 404, a rule broken on a visible record 409.
/// </summary>
public interface IScorecardService
{
	/// <summary>Scoped table with the old dashboard's filters (search, department, business unit).</summary>
	Task<ApiResponse<DataTableResponse<ScorecardListItemDto>>> GetTableAsync(ScorecardTableRequest request, CancellationToken ct = default);

	/// <summary>The dashboard tiles: counts over exactly the rows the table lists for the same filters.</summary>
	Task<ApiResponse<ScorecardDashboardSummaryDto>> GetDashboardSummaryAsync(ScorecardDashboardSummaryRequest request, CancellationToken ct = default);

	/// <summary>Scorecards about the signed-in employee, every status, newest first ("My records").</summary>
	Task<ApiResponse<List<ScorecardListItemDto>>> GetMineAsync(CancellationToken ct = default);

	/// <summary>The stored record and its stored Summary Report (BR-SCR-005).</summary>
	Task<ApiResponse<ScorecardDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>The live Summary Report for the entry form (not saved). Same scope as create.</summary>
	Task<ApiResponse<ScorecardSummaryReportDto>> GetSummaryReportAsync(ScorecardSummaryReportRequest request, CancellationToken ct = default);

	/// <summary>BR-SCR-001, BR-SIG-001, BR-ACC-004: Pending, supervisor-signed, snapshot written.</summary>
	Task<ApiResponse<ScorecardDetailDto>> CreateAsync(CreateScorecardRequest request, CancellationToken ct = default);

	/// <summary>BR-SIG-002: until the employee signs; the snapshot is rewritten (BR-SCR-005).</summary>
	Task<ApiResponse<ScorecardDetailDto>> UpdateAsync(int id, UpdateScorecardRequest request, CancellationToken ct = default);

	/// <summary>BR-SIG-002 / BR-SIG-007: soft delete.</summary>
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);

	/// <summary>BR-SCR-004: the subject signs; Completed; then the signed email, best-effort.</summary>
	Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeScorecardRequest request, CancellationToken ct = default);
}
