using CAS.CoreTrack.Infrastructure.Identity;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// Runs the production queries against SQLite with the real model. The app schema is an attached
/// database, and the views are plain tables created here with only the columns the source reads.
/// </summary>
public sealed class EmployeeDirectorySourceTests : IDisposable
{
	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly CurrentApplicationDbContext _db;
	private readonly EmployeeDirectorySource _source;

	public EmployeeDirectorySourceTests()
	{
		_connection.Open();
		Exec("""
			ATTACH DATABASE ':memory:' AS app;
			CREATE TABLE app.CombinedUserInformationView (user_id INTEGER, user_email TEXT, user_type INTEGER,
				is_active INTEGER, is_lock_out INTEGER, login_attemps INTEGER, user_reference_id INTEGER,
				first_name TEXT, last_name TEXT, DepartmentId INTEGER);
			CREATE TABLE app.TraineeEmployeeView (employee_id INTEGER, first_name TEXT, last_name TEXT,
				position TEXT, department_id INTEGER, department_name TEXT, team_name TEXT, is_active INTEGER);
			CREATE TABLE app.UserAccessTypes (UserAccessTypeId INTEGER PRIMARY KEY, AccessTypeCode TEXT,
				AccessTypeName TEXT, DisplayOrder INTEGER, IsActive INTEGER);
			CREATE TABLE app.UserAccess (UserAccessId INTEGER PRIMARY KEY, UserId INTEGER,
				UserAccessTypeId INTEGER, IsActive INTEGER);
			CREATE TABLE app.RosterTeams (TeamId INTEGER PRIMARY KEY, TeamName TEXT, DepartmentId INTEGER,
				DefaultTeamLeadId INTEGER, IsActive INTEGER);
			CREATE TABLE app.EmployeeRosters (EmployeeRosterId INTEGER PRIMARY KEY, EmployeeId INTEGER,
				EmployeeName TEXT, TeamId INTEGER, TeamLeadId INTEGER, IsActive INTEGER);
			""");

		_db = new CurrentApplicationDbContext(
			new DbContextOptionsBuilder<CurrentApplicationDbContext>().UseSqlite(_connection).Options);
		_source = new EmployeeDirectorySource(_db);
	}

	private void Exec(string sql)
	{
		using var cmd = _connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.ExecuteNonQuery();
	}

	private void Login(int userId, int type, int referenceId, bool active = true) =>
		Exec($"INSERT INTO app.CombinedUserInformationView VALUES ({userId}, 'u{userId}@x', {type}, {(active ? 1 : 0)}, 0, 0, {referenceId}, 'F', 'L', 1)");

	private void Employee(int id, int dept = 1, bool active = true) =>
		Exec($"INSERT INTO app.TraineeEmployeeView VALUES ({id}, 'F{id}', 'L{id}', 'Agent', {dept}, 'Dept{dept}', 'Team', {(active ? 1 : 0)})");

	private void Grant(int userId, int typeId, string code, bool accessActive = true, bool typeActive = true)
	{
		Exec($"INSERT OR IGNORE INTO app.UserAccessTypes VALUES ({typeId}, '{code}', '{code}', 1, {(typeActive ? 1 : 0)})");
		Exec($"INSERT INTO app.UserAccess (UserId, UserAccessTypeId, IsActive) VALUES ({userId}, {typeId}, {(accessActive ? 1 : 0)})");
	}

	public void Dispose()
	{
		_db.Dispose();
		_connection.Dispose();
	}

	[Fact]
	public async Task EmployeeLogin_ResolvesToItsEmployee()
	{
		Employee(7);
		Login(100, LoginUserTypes.Employee, 7);
		Assert.Equal(7, await _source.EmployeeIdForUserAsync(100, default));
	}

	[Fact]
	public async Task ClientLogin_WithReferenceIdEqualToAnEmployeeId_ResolvesToNoEmployee()
	{
		Employee(7);
		Login(200, LoginUserTypes.Client, 7);
		Assert.Null(await _source.EmployeeIdForUserAsync(200, default));
	}

	[Fact]
	public async Task ClientLogin_GrantsAreNotCreditedToTheEmployeeWithTheSameId()
	{
		Employee(7);
		Login(100, LoginUserTypes.Employee, 7);
		Login(200, LoginUserTypes.Client, 7);
		Grant(100, 1, "AGENT");
		Grant(200, 2, "ADMIN");
		Assert.Equal(["AGENT"], await _source.AccessTypeCodesAsync(7, default));
	}

	[Fact]
	public async Task BR_ACC_003_InactiveLogin_GivesNoEmployeeId_ButKeepsItsCodes()
	{
		Employee(7);
		Login(100, LoginUserTypes.Employee, 7, active: false);
		Grant(100, 1, "OPERATIONS_MANAGER");
		Assert.Null(await _source.EmployeeIdForUserAsync(100, default));
		Assert.Equal(["OPERATIONS_MANAGER"], await _source.AccessTypeCodesAsync(7, default));
	}

	[Fact]
	public async Task InactiveUserAccessOrInactiveAccessType_AreExcluded()
	{
		Employee(7);
		Login(100, LoginUserTypes.Employee, 7);
		Grant(100, 1, "ADMIN", accessActive: false);
		Grant(100, 2, "HR_PERSONNEL", typeActive: false);
		Grant(100, 3, "TEAM_LEAD");
		Assert.Equal(["TEAM_LEAD"], await _source.AccessTypeCodesAsync(7, default));
	}

	[Fact]
	public async Task ActiveRoster_ExcludesInactiveRowsAndInactiveTeams()
	{
		Exec("INSERT INTO app.RosterTeams VALUES (1, 'A', 1, 50, 1), (2, 'B', 1, 60, 0)");
		Exec("""
			INSERT INTO app.EmployeeRosters VALUES
			 (1, 10, 'a', 1, NULL, 1),
			 (2, 11, 'b', 1, 70,   1),
			 (3, 12, 'c', 1, NULL, 0),
			 (4, 13, 'd', 2, NULL, 1)
			""");
		var rows = (await _source.ActiveRosterAsync(default)).OrderBy(r => r.EmployeeId).ToList();
		Assert.Equal([new RosterRow(10, null, 50), new RosterRow(11, 70, 50)], rows);
	}

	[Fact]
	public async Task ActiveRoster_FeedsIsRostered_ActiveRowOnActiveTeamOnly()
	{
		// BR-ACC-010: IsRostered is answered from these rows, so an inactive row or inactive team must be absent.
		Exec("INSERT INTO app.RosterTeams VALUES (1, 'A', 1, 50, 1), (2, 'B', 1, 60, 0)");
		Exec("INSERT INTO app.EmployeeRosters VALUES (1, 10, 'a', 1, NULL, 1), (2, 12, 'c', 1, NULL, 0), (3, 13, 'd', 2, NULL, 1)");
		var directory = new EmployeeDirectory(_source, NSubstitute.Substitute.For<CAS.CoreTrack.Application.Common.Interfaces.ICurrentUser>());
		Assert.True(await directory.IsRosteredAsync(10));
		Assert.False(await directory.IsRosteredAsync(12)); // inactive row
		Assert.False(await directory.IsRosteredAsync(13)); // inactive team
		Assert.False(await directory.IsRosteredAsync(14)); // no row
	}

	[Fact]
	public async Task DepartmentEmployeeIds_IncludeInactiveEmployees_AndOnlyThatDepartment()
	{
		Employee(1);
		Employee(2, active: false);
		Employee(3, dept: 2);
		Assert.Equal([1, 2], (await _source.DepartmentEmployeeIdsAsync(1, default)).OrderBy(x => x));
	}

	[Fact]
	public async Task BR_ACC_003_SeniorStaffCodes_ReturnEveryCodeOfSeniorEmployeesOnly()
	{
		Employee(5); Login(105, LoginUserTypes.Employee, 5);
		Employee(6); Login(106, LoginUserTypes.Employee, 6, active: false);
		Employee(7); Login(107, LoginUserTypes.Employee, 7);
		Employee(8); Login(108, LoginUserTypes.Employee, 8);
		Login(200, LoginUserTypes.Client, 7);
		Grant(105, 1, "ADMIN");
		Grant(105, 2, "OPERATIONS_MANAGER");
		Grant(106, 3, "SENIOR_TEAM_LEAD");           // inactive login keeps its codes (BR-ACC-003)
		Grant(107, 4, "TEAM_LEAD");
		Grant(200, 5, "BUSINESS_PROCESS_MANAGER");   // client login: not credited to employee 7
		Grant(108, 5, "BUSINESS_PROCESS_MANAGER", accessActive: false); // offboarded: still senior (M1)

		var rows = await _source.SeniorStaffCodesAsync(Senior, default);

		Assert.Equal(
			[new EmployeeCodeRow(5, "ADMIN"), new EmployeeCodeRow(5, "OPERATIONS_MANAGER"), new EmployeeCodeRow(6, "SENIOR_TEAM_LEAD"),
			 new EmployeeCodeRow(8, "BUSINESS_PROCESS_MANAGER")],
			rows.OrderBy(r => r.EmployeeId).ThenBy(r => r.AccessTypeCode));
	}

	private static readonly string[] Senior = ["OPERATIONS_MANAGER", "BUSINESS_PROCESS_MANAGER", "SENIOR_TEAM_LEAD"];

	[Fact]
	public async Task BR_ACC_003_Overlay_OffboardedSenior_DeactivatedLoginAndGrant_StaysAnOverlaySubject()
	{
		// SECURITY-NOTES offboarding: deactivate the login AND the grants. The overlay must survive it (audit M1).
		Employee(9); Login(109, LoginUserTypes.Employee, 9, active: false);
		Grant(109, 2, "OPERATIONS_MANAGER", accessActive: false);

		var rows = await _source.SeniorStaffCodesAsync(Senior, default);

		Assert.Equal([new EmployeeCodeRow(9, "OPERATIONS_MANAGER")], rows);
	}

	[Fact]
	public async Task BR_ACC_003_Overlay_DeactivatingTheSeniorTypeDoesNotUnOverlayItsHolders()
	{
		Employee(9); Login(109, LoginUserTypes.Employee, 9);
		Grant(109, 3, "SENIOR_TEAM_LEAD", typeActive: false);

		var rows = await _source.SeniorStaffCodesAsync(Senior, default);

		Assert.Equal([new EmployeeCodeRow(9, "SENIOR_TEAM_LEAD")], rows);
	}

	[Fact]
	public async Task BR_ACC_003_Overlay_IsKeyedOnTheLogin_NotOnTheDirectoryView()
	{
		// No TraineeEmployeeView row (e.g. no department): the overlay must not fail open.
		Login(109, LoginUserTypes.Employee, 9);
		Grant(109, 2, "OPERATIONS_MANAGER");

		var rows = await _source.SeniorStaffCodesAsync(Senior, default);

		Assert.Equal([new EmployeeCodeRow(9, "OPERATIONS_MANAGER")], rows);
	}

	[Fact]
	public async Task BR_ACC_003_Overlay_ClientLoginGrantIsNeverCreditedToAnEmployee()
	{
		Employee(9); Login(109, LoginUserTypes.Employee, 9);
		Login(209, LoginUserTypes.Client, 9);
		Grant(209, 2, "OPERATIONS_MANAGER", accessActive: false);

		Assert.Empty(await _source.SeniorStaffCodesAsync(Senior, default));
	}

	[Fact]
	public async Task C1_EmployeeWithoutADepartment_StaysInTheDirectory()
	{
		// TraineeEmployeeView must LEFT JOIN Departments (re-apply on the dev server): no department means NULL columns, not a missing row.
		Exec("INSERT INTO app.TraineeEmployeeView VALUES (9, 'F9', 'L9', 'Agent', NULL, NULL, NULL, 1)");
		Login(109, LoginUserTypes.Employee, 9);

		var row = await _source.GetEmployeeAsync(9, default);

		Assert.NotNull(row);
		Assert.False(row!.DepartmentId.HasValue);
		Assert.Null(row.DepartmentName);
		// Self-reach and the Agent fallback need the employee id: it still resolves.
		Assert.Equal(9, await _source.EmployeeIdForUserAsync(109, default));
	}

	[Fact]
	public async Task GetEmployee_ReturnsRow_AndNullWhenMissing()
	{
		Employee(5, dept: 3);
		var row = await _source.GetEmployeeAsync(5, default);
		Assert.Equal("Dept3", row!.DepartmentName);
		Assert.Equal("Team", row.TeamName);
		Assert.Null(await _source.GetEmployeeAsync(6, default));
	}
}
