using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>
/// cch.Sessions (Plan 04). Every record call goes through <c>IRecordScope</c> under <c>ScopePolicies.EmployeeRecord</c>
/// (ADR 0006; HR reaches no coaching log, decision #2 = D2): a log outside the caller's scope answers 404, a rule broken
/// on a visible log 409.
/// </summary>
public interface ICoachingService
{
	/// <summary>Scoped table with the old dashboard's filters (search, department, business unit).</summary>
	Task<ApiResponse<DataTableResponse<CoachingListItemDto>>> GetTableAsync(CoachingTableRequest request, CancellationToken ct = default);

	/// <summary>The dashboard tiles: counts over exactly the rows the table lists for the same filters.</summary>
	Task<ApiResponse<CoachingDashboardSummaryDto>> GetDashboardSummaryAsync(CoachingDashboardSummaryRequest request, CancellationToken ct = default);

	/// <summary>Logs about the signed-in employee, every status, newest first ("My records", BR-ACC-002).</summary>
	Task<ApiResponse<List<CoachingListItemDto>>> GetMineAsync(CancellationToken ct = default);

	/// <summary>One log with its checklist, attachments and signatures.</summary>
	Task<ApiResponse<CoachingDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// BR-CCH-005 / ruling R7: the checklists a new log offers. <paramref name="employeeId"/> (needs coaching.create,
	/// else 403; then the create scope; wins over <paramref name="departmentId"/>) resolves the employee's placement
	/// department as create does (ruling R9); otherwise the given department's items.
	/// </summary>
	Task<ApiResponse<CoachingFormDto>> GetFormAsync(int? departmentId, int? employeeId = null, CancellationToken ct = default);

	/// <summary>
	/// BR-CCH-001…003/006, BR-SIG-001, BR-ACC-004: Pending, supervisor-signed, department saved, coaching date = now;
	/// up to 5 supporting PDFs stored first and purged again if the save fails.
	/// </summary>
	Task<ApiResponse<CoachingDetailDto>> CreateAsync(CreateCoachingRequest request, IReadOnlyList<FileUpload> files, CancellationToken ct = default);

	/// <summary>BR-SIG-002 / BR-CCH-004: until the employee signs; ticks per ruling R8; PDFs added or removed (cap 5 live).</summary>
	Task<ApiResponse<CoachingDetailDto>> UpdateAsync(int id, UpdateCoachingRequest request, IReadOnlyList<FileUpload> files, CancellationToken ct = default);

	/// <summary>BR-CCH-007 / BR-SIG-007: soft delete; attachments kept.</summary>
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);

	/// <summary>BR-CCH-004: the coached employee's response, commitment and signature; Completed and locked.</summary>
	Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeCoachingRequest request, CancellationToken ct = default);
}
