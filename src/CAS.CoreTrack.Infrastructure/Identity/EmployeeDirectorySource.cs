using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Infrastructure.Identity;

public sealed class EmployeeDirectorySource(CurrentApplicationDbContext db) : IEmployeeDirectorySource
{
	public Task<EmployeeRow?> GetEmployeeAsync(int employeeId, CancellationToken ct) =>
		db.VwEvrTraineeEmployees.AsNoTracking()
			.Where(e => e.EmployeeId == employeeId)
			.Select(e => new EmployeeRow(e.EmployeeId, e.FirstName, e.LastName, e.Position,
				e.DepartmentId, e.DepartmentName, e.TeamName, e.IsActive))
			.FirstOrDefaultAsync(ct);

	public async Task<int?> EmployeeIdForUserAsync(int userId, CancellationToken ct) =>
		// Only user_type = 1 logins carry an HRIS EmployeeId in user_reference_id; a client login's
		// reference id is a client_informations id from an overlapping id space.
		await (
			from user in db.VwCombinedUserInformations.AsNoTracking()
			where user.UserId == userId && user.IsActive && user.UserType == LoginUserTypes.Employee
			join employee in db.VwEvrTraineeEmployees.AsNoTracking()
				on user.UserReferenceId equals employee.EmployeeId
			select (int?)employee.EmployeeId).FirstOrDefaultAsync(ct);

	public async Task<IReadOnlyList<string>> AccessTypeCodesAsync(int employeeId, CancellationToken ct) =>
		await (
			from user in db.VwCombinedUserInformations.AsNoTracking()
			join employee in db.VwEvrTraineeEmployees.AsNoTracking()
				on user.UserReferenceId equals employee.EmployeeId
			join access in db.UserAccesses.AsNoTracking() on user.UserId equals access.UserId
			join type in db.UserAccessTypes.AsNoTracking() on access.UserAccessTypeId equals type.UserAccessTypeId
			where user.UserType == LoginUserTypes.Employee
				&& employee.EmployeeId == employeeId && access.IsActive && type.IsActive
			select type.AccessTypeCode).Distinct().ToListAsync(ct);

	public async Task<IReadOnlyList<RosterRow>> ActiveRosterAsync(CancellationToken ct) =>
		await (
			from roster in db.EmployeeRosters.AsNoTracking()
			join team in db.RosterTeams.AsNoTracking() on roster.TeamId equals team.TeamId
			where roster.IsActive && team.IsActive
			select new RosterRow(roster.EmployeeId, roster.TeamLeadId, team.DefaultTeamLeadId))
			.ToListAsync(ct);

	public async Task<IReadOnlyList<int>> DepartmentEmployeeIdsAsync(int departmentId, CancellationToken ct) =>
		await db.VwEvrTraineeEmployees.AsNoTracking()
			.Where(e => e.DepartmentId == departmentId)
			.Select(e => e.EmployeeId).ToListAsync(ct);

	public async Task<IReadOnlyList<EmployeeCodeRow>> SeniorStaffCodesAsync(
		IReadOnlyCollection<string> seniorCodes, CancellationToken ct)
	{
		// BR-ACC-003 overlay membership (security audit M1). Deliberately NOT the AccessTypeCodesAsync
		// filters:
		// - every grant ever held counts, whatever UserAccess.IsActive and UserAccessType.IsActive say,
		//   so offboarding (deactivate the login AND its grants, SECURITY-NOTES) or deactivating the
		//   STL type does not expose a senior employee's records to the levels below them;
		// - keyed on the login's user_reference_id (user_type 1 = employee), NOT through
		//   vw_evr_trainee_employees: that view drops anyone it cannot join, and a senior employee
		//   missing from it would silently stop being an overlay subject (fail open).
		var grants =
			from user in db.VwCombinedUserInformations.AsNoTracking()
			join access in db.UserAccesses.AsNoTracking() on user.UserId equals access.UserId
			join type in db.UserAccessTypes.AsNoTracking() on access.UserAccessTypeId equals type.UserAccessTypeId
			where user.UserType == LoginUserTypes.Employee
			select new { EmployeeId = user.UserReferenceId, type.AccessTypeCode };

		var codes = seniorCodes.ToList();
		var seniorIds = grants.Where(g => codes.Contains(g.AccessTypeCode)).Select(g => g.EmployeeId);

		var rows = await grants.Where(g => seniorIds.Contains(g.EmployeeId)).Distinct().ToListAsync(ct);
		return rows.Select(r => new EmployeeCodeRow(r.EmployeeId, r.AccessTypeCode)).ToList();
	}
}
