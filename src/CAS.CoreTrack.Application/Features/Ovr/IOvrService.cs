using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// ovr.ViolationReports (Plan 07). Every record call goes through <c>IRecordScope</c> under
/// <c>ScopePolicies.EmployeeRecord</c> (ADR 0006; HR reaches no OVR, decision #2 = D2): a report outside the caller's
/// scope answers 404, a rule broken on a visible report 409.
/// </summary>
public interface IOvrService
{
	/// <summary>The scoped table with the dashboard's filters (search, department, business unit).</summary>
	Task<ApiResponse<DataTableResponse<OvrListItemDto>>> GetTableAsync(OvrTableRequest request, CancellationToken ct = default);

	/// <summary>The dashboard tiles (Total / Pending / Completed) over exactly the rows the table lists.</summary>
	Task<ApiResponse<OvrDashboardSummaryDto>> GetDashboardSummaryAsync(OvrDashboardSummaryRequest request, CancellationToken ct = default);

	/// <summary>Reports about the signed-in employee, every status, newest first ("My records", BR-ACC-002).</summary>
	Task<ApiResponse<List<OvrListItemDto>>> GetMineAsync(CancellationToken ct = default);

	/// <summary>One report with its ticks, signatures and the caller's flags.</summary>
	Task<ApiResponse<OvrDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>BR-OVR-001: the options of every cascade step for the given ticks.</summary>
	Task<ApiResponse<OvrCascadeDto>> GetCascadeAsync(OvrCascadeRequest request, CancellationToken ct = default);

	/// <summary>BR-OVR-002: the employee's position and department from HRIS (IEmployeeDirectory), for an employee in scope.</summary>
	Task<ApiResponse<OvrEmployeePlacementDto>> GetEmployeePlacementAsync(int employeeId, CancellationToken ct = default);

	/// <summary>The employee picker: operations employees in scope, optionally one department / team, never the caller.</summary>
	Task<ApiResponse<List<DropDownDto>>> GetEmployeesAsync(int? departmentId, int? businessUnitId, CancellationToken ct = default);

	/// <summary>BR-OVR-002: the Team Lead picker (active operations Team Leads and Managers), by name.</summary>
	Task<ApiResponse<List<DropDownDto>>> GetTeamLeadsAsync(CancellationToken ct = default);

	/// <summary>BR-OVR-001..005, BR-ACC-004: Pending; names copied; the supervisor signature optional.</summary>
	Task<ApiResponse<OvrDetailDto>> CreateAsync(CreateOvrRequest request, CancellationToken ct = default);

	/// <summary>BR-SIG-002: the form fields, until the employee signs; ticks replaced and names copied again.</summary>
	Task<ApiResponse<OvrDetailDto>> UpdateAsync(int id, UpdateOvrRequest request, CancellationToken ct = default);

	/// <summary>BR-OVR-007 / BR-SIG-007: soft delete; child rows kept and unreachable with it.</summary>
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);

	/// <summary>BR-OVR-004: the subject comments and signs, once; the status is recomputed.</summary>
	Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeOvrRequest request, CancellationToken ct = default);

	/// <summary>BR-OVR-004 / rulings R10, R12: the supervisor signature added while Pending; the status is recomputed.</summary>
	Task<ApiResponse> SupervisorSignAsync(int id, SupervisorSignOvrRequest request, CancellationToken ct = default);
}
