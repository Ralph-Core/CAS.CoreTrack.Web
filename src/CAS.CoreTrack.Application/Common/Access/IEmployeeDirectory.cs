namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>
/// An HRIS employee as the access rules need them. BusinessUnit is the employee's team.
/// AccessTypeCodes are the active grants of the employee login and ignore login state on purpose
/// (BR-ACC-003: a deactivated senior employee stays senior).
/// </summary>
public sealed record EmployeeInfo(
	int EmployeeId,
	string FirstName,
	string LastName,
	string? Position,
	int DepartmentId,
	string DepartmentName,
	string? BusinessUnit,
	bool IsActive,
	IReadOnlyList<string> AccessTypeCodes);

/// <summary>
/// Who an employee is and who reports to whom (HRIS views plus the Team Roster). Results are
/// memoised per request. The record scope (ADR 0006) is built on these answers.
/// </summary>
public interface IEmployeeDirectory
{
	/// <remarks>
	/// <see cref="EmployeeInfo.AccessTypeCodes"/> ignore login state on purpose (BR-ACC-003: a deactivated
	/// senior employee stays senior). Identify the caller through <see cref="CurrentEmployeeIdAsync"/> first.
	/// </remarks>
	Task<EmployeeInfo?> GetAsync(int employeeId, CancellationToken ct = default);

	/// <summary>The signed-in user's HRIS employee id, or null when there is none.</summary>
	Task<int?> CurrentEmployeeIdAsync(CancellationToken ct = default);

	/// <summary>
	/// Own team of a lead (active roster rows, effective lead = TeamLeadId ?? team DefaultTeamLeadId,
	/// the lead excluded); with <paramref name="includeSubTeams"/> also the team of each member,
	/// one level down.
	/// </summary>
	Task<IReadOnlySet<int>> TeamMemberIdsAsync(int leadEmployeeId, bool includeSubTeams, CancellationToken ct = default);

	/// <summary>Everyone in the department, inactive employees included.</summary>
	Task<IReadOnlySet<int>> DepartmentEmployeeIdsAsync(int departmentId, CancellationToken ct = default);

	/// <summary>True when the employee holds OPERATIONS_MANAGER, BUSINESS_PROCESS_MANAGER or SENIOR_TEAM_LEAD.</summary>
	Task<bool> IsSeniorStaffAsync(int employeeId, CancellationToken ct = default);

	/// <summary>
	/// Every employee who holds at least one senior-staff code (OM, BPM, STL), with ALL their
	/// codes, so the record scope can rank them by their best senior code (BR-ACC-003). Same grant rules
	/// as <see cref="EmployeeInfo.AccessTypeCodes"/>: login state is ignored on purpose.
	/// </summary>
	Task<IReadOnlyDictionary<int, IReadOnlyList<string>>> SeniorStaffCodesAsync(CancellationToken ct = default);
}
