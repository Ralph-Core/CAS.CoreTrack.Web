using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Scorecards;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// pev.Evaluations. Every record call goes through <c>IRecordScope</c> under
/// <c>ScopePolicies.PerformanceEvaluation</c> (ADR 0006, BR-PEV-011): a record outside the caller's scope answers
/// 404, a rule broken on a visible record 409 ("Your access is view-only." when it is seen only through HR).
/// </summary>
public interface IPerformanceEvaluationService
{
	/// <summary>Scoped table with the old dashboard's filters (search, department, business unit).</summary>
	Task<ApiResponse<DataTableResponse<EvaluationListItemDto>>> GetTableAsync(EvaluationTableRequest request, CancellationToken ct = default);

	/// <summary>The dashboard tiles: counts over exactly the rows the table lists for the same filters.</summary>
	Task<ApiResponse<EvaluationDashboardSummaryDto>> GetDashboardSummaryAsync(EvaluationDashboardSummaryRequest request, CancellationToken ct = default);

	/// <summary>Evaluations about the signed-in employee, every status, newest first ("My records").</summary>
	Task<ApiResponse<List<EvaluationListItemDto>>> GetMineAsync(CancellationToken ct = default);

	/// <summary>The saved evaluation and its stored Summary Report (BR-PEV-008, BR-PEV-010).</summary>
	Task<ApiResponse<EvaluationDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// BR-PEV-009: the form create would score against. <paramref name="employeeId"/> (needs performanceevaluation.create,
	/// else 403 (SEC L1); then the create scope; wins over
	/// <paramref name="departmentId"/>) resolves the employee's placement department as create does; otherwise the
	/// given department's form, or the default one.
	/// </summary>
	Task<ApiResponse<EvaluationTemplateDto>> GetTemplateAsync(int? departmentId, int? employeeId = null, CancellationToken ct = default);

	/// <summary>The live Summary Report for the entry form (not saved). Same scope as create.</summary>
	Task<ApiResponse<ScorecardSummaryReportDto>> GetSummaryReportAsync(EvaluationSummaryReportRequest request, CancellationToken ct = default);

	/// <summary>BR-PEV-006/008, BR-SIG-001, BR-ACC-004: scored, Pending, supervisor-signed, snapshot written.</summary>
	Task<ApiResponse<EvaluationDetailDto>> CreateAsync(CreateEvaluationRequest request, CancellationToken ct = default);

	/// <summary>BR-SIG-002: until the employee signs; re-scored on the SAVED weights (BR-PEV-008), snapshot rewritten.</summary>
	Task<ApiResponse<EvaluationDetailDto>> UpdateAsync(int id, UpdateEvaluationRequest request, CancellationToken ct = default);

	/// <summary>BR-SIG-002 / BR-SIG-007: soft delete.</summary>
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// BR-PEV-005: the subject's signature alone; Completed. Then, after the commit and best-effort, every
	/// <see cref="IEvaluationCompletedHandler"/> and the signed email (BR-PEV-007).
	/// </summary>
	Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeEvaluationRequest request, CancellationToken ct = default);
}
