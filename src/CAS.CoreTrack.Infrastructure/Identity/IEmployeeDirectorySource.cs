namespace CAS.CoreTrack.Infrastructure.Identity;

/// <summary>An active roster row joined to its active team.</summary>
public sealed record RosterRow(int EmployeeId, int? TeamLeadId, int? DefaultTeamLeadId);

/// <summary>One active access type code of an employee login.</summary>
public sealed record EmployeeCodeRow(int EmployeeId, string AccessTypeCode);

public sealed record EmployeeRow(
	int EmployeeId, string FirstName, string LastName, string? Position,
	int DepartmentId, string DepartmentName, string? TeamName, bool IsActive);

/// <summary>
/// Narrow query seam under <see cref="EmployeeDirectory"/>: production wraps the DbContext, tests
/// supply rows (keyless views do not work with the EF InMemory provider).
/// </summary>
public interface IEmployeeDirectorySource
{
	Task<EmployeeRow?> GetEmployeeAsync(int employeeId, CancellationToken ct);

	/// <summary>The HRIS employee id behind a login (vw_combined_user_informations.UserReferenceId).</summary>
	Task<int?> EmployeeIdForUserAsync(int userId, CancellationToken ct);

	/// <summary>
	/// Active UserAccess grants of the employee's employee login. Deliberately ignores the login's
	/// own active flag: a deactivated senior employee must still count as senior (BR-ACC-003).
	/// Callers identify the caller through <see cref="EmployeeIdForUserAsync"/>, which does check it.
	/// </summary>
	Task<IReadOnlyList<string>> AccessTypeCodesAsync(int employeeId, CancellationToken ct);

	/// <summary>Every active roster row whose team is active.</summary>
	Task<IReadOnlyList<RosterRow>> ActiveRosterAsync(CancellationToken ct);

	Task<IReadOnlyList<int>> DepartmentEmployeeIdsAsync(int departmentId, CancellationToken ct);

	/// <summary>
	/// (EmployeeId, AccessTypeCode) for every code of every employee who holds any of
	/// <paramref name="seniorCodes"/>, under the same grant rules as <see cref="AccessTypeCodesAsync"/>.
	/// </summary>
	Task<IReadOnlyList<EmployeeCodeRow>> SeniorStaffCodesAsync(IReadOnlyCollection<string> seniorCodes, CancellationToken ct);
}
