using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Infrastructure.Identity;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Access;

public class EmployeeDirectoryTests
{
	private sealed class FakeSource : IEmployeeDirectorySource
	{
		public List<RosterRow> Roster = [];
		public Dictionary<int, EmployeeRow> Employees = [];
		public Dictionary<int, string[]> Codes = [];
		public int? UserEmployee;
		public int RosterCalls, EmployeeCalls, DepartmentCalls, CodeCalls;

		public Task<EmployeeRow?> GetEmployeeAsync(int id, CancellationToken ct)
		{ EmployeeCalls++; return Task.FromResult(Employees.GetValueOrDefault(id)); }
		public Task<int?> EmployeeIdForUserAsync(int userId, CancellationToken ct) => Task.FromResult(UserEmployee);
		public Task<IReadOnlyList<string>> AccessTypeCodesAsync(int id, CancellationToken ct)
		{ CodeCalls++; return Task.FromResult<IReadOnlyList<string>>(Codes.GetValueOrDefault(id) ?? []); }
		public Task<IReadOnlyList<RosterRow>> ActiveRosterAsync(CancellationToken ct)
		{ RosterCalls++; return Task.FromResult<IReadOnlyList<RosterRow>>(Roster); }
		public Task<IReadOnlyList<int>> DepartmentEmployeeIdsAsync(int dept, CancellationToken ct)
		{
			DepartmentCalls++;
			return Task.FromResult<IReadOnlyList<int>>(
				Employees.Values.Where(e => e.DepartmentId == dept).Select(e => e.EmployeeId).ToList());
		}
		public int SeniorCalls;
		public Task<IReadOnlyList<EmployeeCodeRow>> SeniorStaffCodesAsync(IReadOnlyCollection<string> senior, CancellationToken ct)
		{
			SeniorCalls++;
			return Task.FromResult<IReadOnlyList<EmployeeCodeRow>>(Codes
				.Where(kv => kv.Value.Any(senior.Contains))
				.SelectMany(kv => kv.Value.Select(c => new EmployeeCodeRow(kv.Key, c))).ToList());
		}
	}

	private static EmployeeRow Emp(int id, int dept = 1, bool active = true) =>
		new(id, "F" + id, "L" + id, "Agent", dept, "Dept" + dept, "Team", active);

	private static (EmployeeDirectory Dir, FakeSource Src) Make(int? userId = null)
	{
		var src = new FakeSource();
		var user = Substitute.For<ICurrentUser>();
		user.UserId.Returns(userId);
		return (new EmployeeDirectory(src, user), src);
	}

	[Fact]
	public async Task IsRostered_is_true_only_for_an_active_row_on_an_active_team()
	{
		var (dir, src) = Make();
		// The source returns active rows on active teams only (EmployeeDirectorySourceTests), so an
		// inactive row and an inactive team both reach the directory as "no row returned".
		src.Roster = [new(10, null, 1)];
		Assert.True(await dir.IsRosteredAsync(10));
		Assert.False(await dir.IsRosteredAsync(11)); // row inactive: not returned
		Assert.False(await dir.IsRosteredAsync(12)); // team inactive: not returned
		Assert.False(await dir.IsRosteredAsync(13)); // no row at all
		Assert.Equal(1, src.RosterCalls); // answered from the one memoised roster read
	}

	[Fact]
	public async Task BR_ACC_001_LeadWithTwoTeams_DefaultLeadAndOverrideBothCount()
	{
		var (dir, src) = Make();
		src.Roster =
		[
			new(10, null, 1),  // team A, default lead 1
			new(11, null, 1),
			new(20, 1, 2),     // team B (default lead 2) but overridden to lead 1
			new(21, null, 2),  // not lead 1
			new(1, null, 1)    // lead on own roster: excluded
		];
		var ids = await dir.TeamMemberIdsAsync(1, false);
		Assert.Equal([10, 11, 20], ids.OrderBy(x => x));
	}

	[Fact]
	public async Task BR_ACC_001_OverrideAwayFromDefaultLead_RemovesFromDefaultLeadsTeam()
	{
		var (dir, src) = Make();
		src.Roster = [new(20, 1, 2)];
		Assert.Empty(await dir.TeamMemberIdsAsync(2, false));
	}

	[Fact]
	public async Task BR_ACC_001_SubTeam_IncludesOneLevelDownOnly()
	{
		var (dir, src) = Make();
		src.Roster = [new(2, null, 1), new(3, null, 2), new(4, null, 3)];
		Assert.Equal([2], (await dir.TeamMemberIdsAsync(1, false)).OrderBy(x => x));
		Assert.Equal([2, 3], (await dir.TeamMemberIdsAsync(1, true)).OrderBy(x => x));
	}

	[Fact]
	public async Task BR_ACC_001_Cycle_DoesNotLoopOrIncludeTheLead()
	{
		var (dir, src) = Make();
		src.Roster = [new(2, null, 1), new(1, null, 2)];
		Assert.Equal([2], (await dir.TeamMemberIdsAsync(1, true)).OrderBy(x => x));
	}

	[Fact]
	public async Task BR_ACC_001_RowWithoutAnyLead_BelongsToNobody()
	{
		var (dir, src) = Make();
		src.Roster = [new(2, null, null)];
		Assert.Empty(await dir.TeamMemberIdsAsync(1, true));
	}

	[Theory]
	[InlineData(AccessTypeCodes.OperationsManager, true)]
	[InlineData(AccessTypeCodes.BusinessProcessManager, true)]
	[InlineData(AccessTypeCodes.SeniorTeamLead, true)]
	[InlineData(AccessTypeCodes.Admin, false)]
	[InlineData(AccessTypeCodes.HrPersonnel, false)]
	[InlineData(AccessTypeCodes.DepartmentLead, false)]
	[InlineData(AccessTypeCodes.TeamLead, false)]
	[InlineData(AccessTypeCodes.Agent, false)]
	public async Task BR_ACC_003_OverlaySubjects_PerCode(string code, bool expected)
	{
		var (dir, src) = Make();
		src.Codes[5] = [code];
		Assert.Equal(expected, (await dir.SeniorStaffCodesAsync()).ContainsKey(5));
	}

	[Fact]
	public void A2_TheDirectoryHasNoSecondSeniorityAnswer()
	{
		// The overlay map (SeniorStaffCodesAsync) is the only answer to "is this employee senior";
		// EmployeeInfo.AccessTypeCodes are current grants for display and must not decide it.
		Assert.Null(typeof(IEmployeeDirectory).GetMethod("IsSeniorStaffAsync"));
	}

	[Fact]
	public async Task GetAsync_ReturnsNameDepartmentBusinessUnitAndCodes()
	{
		var (dir, src) = Make();
		src.Employees[7] = Emp(7, dept: 4);
		src.Codes[7] = [AccessTypeCodes.TeamLead];
		var info = await dir.GetAsync(7);
		Assert.NotNull(info);
		Assert.Equal("Dept4", info!.DepartmentName);
		Assert.Equal("Team", info.BusinessUnit);
		Assert.Equal([AccessTypeCodes.TeamLead], info.AccessTypeCodes);
		Assert.Null(await dir.GetAsync(8));
	}

	[Fact]
	public async Task CurrentEmployeeId_MapsFromSignedInUser_AndIsNullWhenAnonymous()
	{
		var (dir, src) = Make(userId: 42);
		src.UserEmployee = 7;
		Assert.Equal(7, await dir.CurrentEmployeeIdAsync());
		var (anon, _) = Make();
		Assert.Null(await anon.CurrentEmployeeIdAsync());
	}

	[Fact]
	public async Task Results_AreQueriedOncePerArgument()
	{
		var (dir, src) = Make();
		src.Roster = [new(2, null, 1), new(3, null, 4)];
		src.Employees[1] = Emp(1);
		src.Codes[1] = [AccessTypeCodes.Agent];

		await dir.TeamMemberIdsAsync(1, false);
		await dir.TeamMemberIdsAsync(1, false);
		await dir.TeamMemberIdsAsync(1, true);
		await dir.TeamMemberIdsAsync(4, true);
		Assert.Equal(1, src.RosterCalls);

		await dir.GetAsync(1);
		await dir.GetAsync(1);
		Assert.Equal(1, src.EmployeeCalls);
		Assert.Equal(1, src.CodeCalls);

		await dir.DepartmentEmployeeIdsAsync(1);
		await dir.DepartmentEmployeeIdsAsync(1);
		Assert.Equal(1, src.DepartmentCalls);
	}

	[Fact]
	public async Task BR_ACC_003_SeniorStaffCodes_GroupAllCodesOfSeniorEmployees_AndAreQueriedOnce()
	{
		var (dir, src) = Make();
		src.Codes[5] = [AccessTypeCodes.Admin, AccessTypeCodes.OperationsManager];
		src.Codes[6] = [AccessTypeCodes.SeniorTeamLead];
		src.Codes[7] = [AccessTypeCodes.TeamLead];

		var map = await dir.SeniorStaffCodesAsync();
		await dir.SeniorStaffCodesAsync();

		Assert.Equal([5, 6], map.Keys.OrderBy(x => x));
		Assert.Equal([AccessTypeCodes.Admin, AccessTypeCodes.OperationsManager], map[5].Order());
		Assert.Equal(1, src.SeniorCalls);
	}
}
