namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>
/// An HRIS employee as the access rules need them. BusinessUnit is the employee's team. DepartmentId and
/// DepartmentName are null for an employee HRIS gives no department (the directory view LEFT JOINs
/// Departments); such an employee reaches nobody through Department reach.
/// </summary>
/// <param name="AccessTypeCodes">
/// The SUBJECT's current grants (active UserAccess rows of active types; login state ignored), for
/// display only. Never decide the CALLER's access from this: use <c>ICurrentUser</c>, which is the one
/// place that resolves the caller's effective types (ADR 0005, previews included). Never decide
/// whether the subject is senior from this either: the BR-ACC-003 overlay uses
/// <see cref="IEmployeeDirectory.SeniorStaffCodesAsync"/>, which also counts deactivated grants and
/// grants of a deactivated type (security audit M1), so the two can differ for an offboarded or
/// demoted senior employee.
/// </param>
public sealed record EmployeeInfo(
	int EmployeeId,
	string FirstName,
	string LastName,
	string? Position,
	int? DepartmentId,
	string? DepartmentName,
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
	/// <see cref="EmployeeInfo.AccessTypeCodes"/> describe the subject only (see there). Identify the
	/// caller through <see cref="CurrentEmployeeIdAsync"/> and their access through <c>ICurrentUser</c>.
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

	/// <summary>
	/// BR-ACC-010 (ADR 0011): the employee has an active Team Roster row on an active team. Answered from
	/// the same memoised active-roster read as <see cref="TeamMemberIdsAsync"/>, so it adds no query.
	/// </summary>
	Task<bool> IsRosteredAsync(int employeeId, CancellationToken ct = default);

	/// <summary>Everyone in the department, inactive employees included.</summary>
	Task<IReadOnlySet<int>> DepartmentEmployeeIdsAsync(int departmentId, CancellationToken ct = default);

	/// <summary>
	/// THE answer to "is this employee senior staff" (BR-ACC-003): every employee who has EVER been
	/// granted a senior-staff code (OM, BPM, STL), with ALL their codes, so the record scope can rank
	/// them by their best senior code. Counts grants whatever the grant, the access type and the login
	/// say (security audit M1), keyed on the employee login, not on the employee view.
	/// </summary>
	Task<IReadOnlyDictionary<int, IReadOnlyList<string>>> SeniorStaffCodesAsync(CancellationToken ct = default);
}
