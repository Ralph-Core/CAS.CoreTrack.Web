using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// The Ops Portal's operations employees, as its pickers selected them. Kept as the old constants until
/// a setting replaces them.
/// </summary>
public static class OperationsEmployees
{
	/// <summary>Operations departments: group 2 and core service 2 (old <c>OpsDepartment</c>, EvrConstants.cs:45-49; DepartmentRepository.cs:15).</summary>
	public const int DepartmentGroupId = 2;
	public const int CoreServiceId = 2;

	/// <summary>Also offered as an operations employee's department (old EmployeeRepository.cs:17).</summary>
	public const int ExtraDepartmentId = 15;
}

/// <summary>
/// Departments, business units (HRIS teams) and employees for the Policies pickers only (PoliciesController);
/// the five record modules use the Team Roster pickers instead (IRosterPickerService, ADR 0011). Policies moves
/// to the roster in its own phase (ISS-001 Phase 5), after which this service goes. Lists come
/// from <c>app.OperationEmployeeView</c> (the old portal's source). Each list is limited to the employees
/// the caller's record scope reaches (ADR 0006), which also gives the old clamp of a Department Lead to
/// their own department (GlobalServices.cs:31-34).
/// </summary>
public sealed class ScorecardDropdownService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IEmployeeDirectory directory) : IScorecardDropdownService
{
	public async Task<ApiResponse<List<DropDownDto>>> GetDepartmentsAsync(CancellationToken ct = default)
	{
		var rows = await executor.ToListAsync(
			(await ReachableAsync(ct))
				.Where(e => e.DepartmentGroupId == OperationsEmployees.DepartmentGroupId
					&& e.CoreServiceId == OperationsEmployees.CoreServiceId && e.DepartmentId != null)
				.Select(e => new { Id = e.DepartmentId!.Value, Name = e.DepartmentName })
				.Distinct(), ct);

		return ApiResponses.Ok(Sorted(rows.Select(r => new DropDownDto(r.Id, r.Name ?? string.Empty))));
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetBusinessUnitsAsync(int departmentId, CancellationToken ct = default)
	{
		var rows = await executor.ToListAsync(
			(await ReachableAsync(ct))
				.Where(e => e.DepartmentId == departmentId && e.TeamId != null)
				.Select(e => new { Id = e.TeamId!.Value, Name = e.TeamName })
				.Distinct(), ct);

		return ApiResponses.Ok(Sorted(rows.Select(r => new DropDownDto(r.Id, r.Name ?? string.Empty))));
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetEmployeesAsync(int departmentId, int? businessUnitId, CancellationToken ct = default)
	{
		var me = await directory.CurrentEmployeeIdAsync(ct);
		var employees = (await ReachableAsync(ct)).Where(e => e.DepartmentId == departmentId);
		if (businessUnitId is { } teamId)
			employees = employees.Where(e => e.TeamId == teamId);
		// BR-ACC-004: never offer the caller as the subject.
		if (me is { } self)
			employees = employees.Where(e => e.EmployeeId != self);

		var rows = await executor.ToListAsync(
			employees.Select(e => new { e.EmployeeId, Name = e.FirstName + " " + e.LastName }).Distinct(), ct);

		return ApiResponses.Ok(Sorted(rows.Select(r => new DropDownDto(r.EmployeeId, r.Name))));
	}

	/// <summary>Active operations employees (old EmployeeRepository.cs:17) the caller's scope reaches.</summary>
	private Task<IQueryable<VwOperationEmployee>> ReachableAsync(CancellationToken ct) =>
		scope.ApplyAsync(
			unitOfWork.Repository<VwOperationEmployee>().Query()
				.Where(e => e.IsActive && (e.DepartmentId == OperationsEmployees.ExtraDepartmentId
					|| e.CoreServiceId == OperationsEmployees.CoreServiceId)),
			ScorecardReader.Policy, e => e.EmployeeId, ct);

	/// <summary>By name, ignoring case like the old pickers' SQL ORDER BY (DepartmentRepository.cs:21).</summary>
	private static List<DropDownDto> Sorted(IEnumerable<DropDownDto> items) =>
		items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i.Id).ToList();
}
