namespace CAS.CoreTrack.Infrastructure.Identity;

/// <summary>An active roster row joined to its active team.</summary>
public sealed record RosterRow(int EmployeeId, int? TeamLeadId, int? DefaultTeamLeadId);

/// <summary>One access type code of an employee login (see each method for which grants count).</summary>
public sealed record EmployeeCodeRow(int EmployeeId, string AccessTypeCode);

public sealed record EmployeeRow(
	int EmployeeId, string FirstName, string LastName, string? Position,
	int? DepartmentId, string? DepartmentName, string? TeamName, bool IsActive);

/// <summary>
/// Narrow query seam under <see cref="EmployeeDirectory"/>: production wraps the DbContext, tests
/// supply rows (keyless views do not work with the EF InMemory provider).
/// </summary>
public interface IEmployeeDirectorySource
{
	Task<EmployeeRow?> GetEmployeeAsync(int employeeId, CancellationToken ct);

	/// <summary>The HRIS employee id behind a login (app.CombinedUserInformationView.UserReferenceId).</summary>
	Task<int?> EmployeeIdForUserAsync(int userId, CancellationToken ct);

	/// <summary>
	/// The CURRENT grants (active UserAccess rows of active types) of the employee's employee login,
	/// for display. Ignores the login's own active flag. NOT the overlay's answer to "is this employee
	/// senior": that is <see cref="SeniorStaffCodesAsync"/>, which also counts deactivated grants.
	/// </summary>
	Task<IReadOnlyList<string>> AccessTypeCodesAsync(int employeeId, CancellationToken ct);

	/// <summary>Every active roster row whose team is active.</summary>
	Task<IReadOnlyList<RosterRow>> ActiveRosterAsync(CancellationToken ct);

	Task<IReadOnlyList<int>> DepartmentEmployeeIdsAsync(int departmentId, CancellationToken ct);

	/// <summary>
	/// BR-ACC-003 overlay membership: (EmployeeId, AccessTypeCode) for every code of every employee who
	/// has EVER been granted any of <paramref name="seniorCodes"/>. Counts grants whatever
	/// <c>UserAccess.IsActive</c>, <c>UserAccessType.IsActive</c> and the login's own state say (security
	/// audit M1: offboarding must not expose a senior employee's records), and keys employees on the
	/// employee login's <c>user_reference_id</c>, not through the employee view (which drops rows).
	/// </summary>
	Task<IReadOnlyList<EmployeeCodeRow>> SeniorStaffCodesAsync(IReadOnlyCollection<string> seniorCodes, CancellationToken ct);
}
