using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Infrastructure.Records;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using static CAS.CoreTrack.Application.Common.Access.AccessTypeCodes;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// ADR 0006 (lists filter before paging): <see cref="IRecordScope.ApplyAsync{T}"/> must translate to SQL. These run the filter
/// on SQLite (a relational provider, which throws on anything it cannot translate, unlike
/// LINQ-to-objects or the InMemory provider) over a small scoped entity whose subject column has
/// a module-style name.
/// </summary>
public sealed class RecordScopeRelationalTests : IDisposable
{
	private sealed class ScopedRow
	{
		public int RowId { get; set; }
		public int EmployeeId { get; set; }
		public int? DepartmentId { get; set; }
	}

	private sealed class ScopeDb(DbContextOptions<ScopeDb> options) : DbContext(options)
	{
		public DbSet<ScopedRow> Rows => Set<ScopedRow>();

		protected override void OnModelCreating(ModelBuilder b) =>
			b.Entity<ScopedRow>(e => { e.ToTable("Rows"); e.HasKey(x => x.RowId); });
	}

	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly ScopeDb _db;

	public RecordScopeRelationalTests()
	{
		_connection.Open();
		_db = new ScopeDb(new DbContextOptionsBuilder<ScopeDb>().UseSqlite(_connection).Options);
		_db.Database.EnsureCreated();
		// Stored departments for the BR-PEV-011 tests: 19 is the SFR3 department; row 8 has none.
		for (var id = 1; id <= 8; id++)
			_db.Rows.Add(new ScopedRow { EmployeeId = id, DepartmentId = id == 8 ? null : id is 2 or 3 or 5 or 6 ? 19 : 20 });
		_db.SaveChanges();
		_db.ChangeTracker.Clear();
	}

	public void Dispose()
	{
		_db.Dispose();
		_connection.Dispose();
	}

	// Caller employee 1, team {2, 6, 7, 8}, department 10 = {1..4, 6, 7, 8}; 6 OM, 7 BPM, 8 STL.
	private static RecordScope Scope(string[] codes, int? employeeId = 1)
	{
		var directory = Substitute.For<IEmployeeDirectory>();
		directory.CurrentEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(employeeId);
		directory.GetAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
			new EmployeeInfo(call.Arg<int>(), "F", "L", null, call.Arg<int>() == 5 ? 20 : 10, "D", null, true, []));
		directory.TeamMemberIdsAsync(1, Arg.Any<bool>(), Arg.Any<CancellationToken>())
			.Returns(new HashSet<int> { 2, 6, 7, 8 });
		directory.DepartmentEmployeeIdsAsync(10, Arg.Any<CancellationToken>())
			.Returns(new HashSet<int> { 1, 2, 3, 4, 6, 7, 8 });
		directory.SeniorStaffCodesAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<int, IReadOnlyList<string>>
		{
			[6] = [OperationsManager], [7] = [BusinessProcessManager], [8] = [SeniorTeamLead]
		});
		var user = Substitute.For<ICurrentUser>();
		user.UserId.Returns(1001);
		user.GetAccessTypeCodesAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyCollection<string>)codes);
		var sets = Substitute.For<IRecordDepartmentSets>();
		sets.GetAsync(RecordDepartmentSet.Sfr3Metrics, Arg.Any<CancellationToken>()).Returns(new HashSet<int> { 19 });
		return new RecordScope(user, directory, sets);
	}

	private async Task<(List<int> Ids, string Sql)> Run(RecordScope scope)
	{
		var query = await scope.ApplyAsync(_db.Rows.AsNoTracking(), ScopePolicies.EmployeeRecord, r => r.EmployeeId);
		var sql = query.ToQueryString();
		var ids = await query.Select(r => r.EmployeeId).OrderBy(x => x).ToListAsync();
		return (ids, sql);
	}

	[Fact]
	public async Task BR_ACC_001_TeamReach_TranslatesToAnInFilter()
	{
		var (ids, sql) = await Run(Scope([TeamLead]));
		Assert.Equal([1, 2], ids); // self + team member; 6, 7, 8 hidden by the overlay
		Assert.Contains("WHERE", sql);
	}

	[Fact]
	public async Task BR_ACC_003_AllReach_TranslatesToANotInFilter()
	{
		var (ids, sql) = await Run(Scope([OperationsManager]));
		Assert.Equal([1, 2, 3, 4, 5, 8], ids); // OM and BPM peers excluded
		Assert.Contains("NOT", sql);
	}

	[Fact]
	public async Task BR_ACC_001_DepartmentReach_Translates()
	{
		var (ids, _) = await Run(Scope([DepartmentLead]));
		Assert.Equal([1, 2, 3, 4, 8], ids);
	}

	[Fact]
	public async Task BR_ACC_001_NoReach_TranslatesAndReturnsNothing()
	{
		var (ids, _) = await Run(Scope([TeamLead], employeeId: null));
		Assert.Empty(ids);
	}

	[Fact]
	public async Task BR_ACC_001_AdminReach_GetsTheQueryUnfiltered()
	{
		var (ids, sql) = await Run(Scope([Admin]));
		Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], ids);
		Assert.DoesNotContain("WHERE", sql);
	}

	[Fact]
	public async Task BR_PEV_011_EmployeeRecord_HrPlusTeamLead_IsTeamLeadAlone()
	{
		// Decision #2 = D2 (BR-PEV-011): HR reaches nothing in EmployeeRecord, so this is TL alone.
		var (ids, sql) = await Run(Scope([HrPersonnel, TeamLead]));
		Assert.Equal((await Run(Scope([TeamLead]))).Ids, ids);
		Assert.Equal([1, 2], ids);
		Assert.Contains("WHERE", sql);
	}

	[Fact]
	public async Task BR_ACC_003_MultiType_OmPlusDepartmentLead_TranslatesToANotInFilter()
	{
		var (ids, sql) = await Run(Scope([OperationsManager, DepartmentLead]));
		Assert.Equal([1, 2, 3, 4, 5, 8], ids); // neither type outranks the OM (6) or BPM (7) peers
		Assert.Contains("NOT", sql);
	}

	// ---- BR-PEV-011: HR narrowed to SFR3 departments, on the stored department column ------------

	private async Task<(List<int> Ids, string Sql)> RunPev(RecordScope scope)
	{
		var query = await scope.ApplyAsync(_db.Rows.AsNoTracking(), ScopePolicies.PerformanceEvaluation,
			r => r.EmployeeId, r => r.DepartmentId);
		var sql = query.ToQueryString();
		var ids = await query.Select(r => r.EmployeeId).OrderBy(x => x).ToListAsync();
		return (ids, sql);
	}

	[Fact]
	public async Task BR_PEV_011_HrOnly_TranslatesToTheStoredDepartmentFilter_PlusSelf()
	{
		var (ids, sql) = await RunPev(Scope([HrPersonnel]));
		Assert.Equal([1, 2, 3, 5, 6], ids); // department 19 rows (the OM included), plus self (row 1, department 20)
		Assert.Contains("DepartmentId", sql);
	}

	[Fact]
	public async Task BR_PEV_011_DepartmentLeadPlusHr_TranslatesToTheUnion()
	{
		var (ids, _) = await RunPev(Scope([DepartmentLead, HrPersonnel]));
		// DL: 1, 2, 3, 4, 8 (department 10, OM and BPM hidden); HR: 2, 3, 5, 6 (stored 19). BPM 7 (stored 20): neither.
		Assert.Equal([1, 2, 3, 4, 5, 6, 8], ids);
	}

	[Fact]
	public async Task BR_PEV_011_AdminPlusHr_StaysUnfiltered()
	{
		var (ids, sql) = await RunPev(Scope([Admin, HrPersonnel]));
		Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], ids);
		Assert.DoesNotContain("WHERE", sql);
	}
}
