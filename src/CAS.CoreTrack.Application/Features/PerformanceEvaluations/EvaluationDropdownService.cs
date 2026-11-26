using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// The entry form's and the table filters' pickers (departments, then business units, then employees), as the
/// Scorecard's. Every list is limited to employees the caller's record scope reaches.
/// </summary>
public interface IEvaluationDropdownService
{
	/// <summary>Departments to filter or create in. HR sees the SFR3 departments (BR-PEV-011).</summary>
	Task<ApiResponse<List<DropDownDto>>> GetDepartmentsAsync(CancellationToken ct = default);

	Task<ApiResponse<List<DropDownDto>>> GetBusinessUnitsAsync(int departmentId, CancellationToken ct = default);

	/// <summary>Employees an evaluation may be written about: never the caller (BR-ACC-004), never through HR's view-only reach.</summary>
	Task<ApiResponse<List<DropDownDto>>> GetEmployeesAsync(int departmentId, int? businessUnitId, CancellationToken ct = default);
}

/// <summary>
/// The pickers over <c>app.OperationEmployeeView</c> (the old portal's source), with the Scorecard's operations
/// filter (<see cref="OperationsEmployees"/>).
/// <list type="bullet">
/// <item>Departments and business units, which also drive the table filters, use
/// <see cref="ScopePolicies.PerformanceEvaluation"/> with the employee's CURRENT department as the record
/// department (the one a new evaluation stores), so HR's filters offer the SFR3 departments.</item>
/// <item>Employees are the create picker: <see cref="ScopePolicies.EmployeeRecord"/>, which is the PEV matrix
/// without HR's view-only reach, so a Team Lead who also holds HR is never offered someone they cannot evaluate.</item>
/// </list>
/// </summary>
public sealed class EvaluationDropdownService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IEmployeeDirectory directory) : IEvaluationDropdownService
{
	public async Task<ApiResponse<List<DropDownDto>>> GetDepartmentsAsync(CancellationToken ct = default)
	{
		var rows = await executor.ToListAsync(
			(await VisibleAsync(ct))
				.Where(e => e.DepartmentGroupId == OperationsEmployees.DepartmentGroupId
					&& e.CoreServiceId == OperationsEmployees.CoreServiceId && e.DepartmentId != null)
				.Select(e => new { Id = e.DepartmentId!.Value, Name = e.DepartmentName })
				.Distinct(), ct);

		return ApiResponses.Ok(Sorted(rows.Select(r => new DropDownDto(r.Id, r.Name ?? string.Empty))));
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetBusinessUnitsAsync(int departmentId, CancellationToken ct = default)
	{
		var rows = await executor.ToListAsync(
			(await VisibleAsync(ct))
				.Where(e => e.DepartmentId == departmentId && e.TeamId != null)
				.Select(e => new { Id = e.TeamId!.Value, Name = e.TeamName })
				.Distinct(), ct);

		return ApiResponses.Ok(Sorted(rows.Select(r => new DropDownDto(r.Id, r.Name ?? string.Empty))));
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetEmployeesAsync(int departmentId, int? businessUnitId, CancellationToken ct = default)
	{
		var me = await directory.CurrentEmployeeIdAsync(ct);
		var employees = (await scope.ApplyAsync(Operations(), ScopePolicies.EmployeeRecord, e => e.EmployeeId, ct))
			.Where(e => e.DepartmentId == departmentId);
		if (businessUnitId is { } teamId)
			employees = employees.Where(e => e.TeamId == teamId);
		// BR-ACC-004: never offer the caller as the subject.
		if (me is { } self)
			employees = employees.Where(e => e.EmployeeId != self);

		var rows = await executor.ToListAsync(
			employees.Select(e => new { e.EmployeeId, Name = e.FirstName + " " + e.LastName }).Distinct(), ct);

		return ApiResponses.Ok(Sorted(rows.Select(r => new DropDownDto(r.EmployeeId, r.Name))));
	}

	/// <summary>Active operations employees (old EmployeeRepository.cs:17).</summary>
	private IQueryable<VwOperationEmployee> Operations() =>
		unitOfWork.Repository<VwOperationEmployee>().Query()
			.Where(e => e.IsActive && (e.DepartmentId == OperationsEmployees.ExtraDepartmentId
				|| e.CoreServiceId == OperationsEmployees.CoreServiceId));

	/// <summary>Operations employees whose evaluations the caller could see (BR-PEV-011: HR by SFR3 department).</summary>
	private Task<IQueryable<VwOperationEmployee>> VisibleAsync(CancellationToken ct) =>
		scope.ApplyAsync(Operations(), ScopePolicies.PerformanceEvaluation, e => e.EmployeeId, e => e.DepartmentId, ct);

	/// <summary>By name, ignoring case like the old pickers' SQL ORDER BY (DepartmentRepository.cs:21).</summary>
	private static List<DropDownDto> Sorted(IEnumerable<DropDownDto> items) =>
		items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Id).ToList();
}
