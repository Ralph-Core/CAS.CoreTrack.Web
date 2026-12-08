using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Infrastructure.Records;
using NSubstitute;
using static CAS.CoreTrack.Application.Common.Access.AccessTypeCodes;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// ScopePolicies.PerformanceEvaluation through RecordScope (BR-PEV-011): HR Personnel reaches only
/// evaluations whose STORED department is in the SFR3-metrics set, read-only; every other type is
/// exactly ScopePolicies.EmployeeRecord. NSubstitute fakes for ICurrentUser, IEmployeeDirectory and the
/// department sets (the SFR3 set itself is the Summary Report's, tested in SummaryReportBuilderTests).
/// </summary>
public class PerformanceEvaluationScopeTests
{
	// ---- The organisation ------------------------------------------------------------------------
	// Caller: employee 1, current department 10. Team of 1: 2 (dept 10) and 8 (an STL, dept 19).
	// 3: agent, dept 19 · 4: agent, dept 20 · 6: OM, dept 19. SFR3 set = { 19 }.
	private const int Self = 1, Team = 2, Sfr3Agent = 3, OtherAgent = 4, Om = 6, TeamStl = 8;
	private const int Sfr3Department = 19, OtherDepartment = 20, CallerDepartment = 10;
	private const int OtherEmployeeId = 9999;
	private const string ViewOnly = "Your access is view-only.";

	private static readonly ScopePolicy Pev = ScopePolicies.PerformanceEvaluation;
	private static readonly RecordRef Ref = new("Evaluation", 42);

	private sealed record Org(RecordScope Scope, IRecordDepartmentSets Sets);

	private static Org Make(string[] codes, int[]? sfr3 = null)
	{
		var departments = new Dictionary<int, int>
		{
			[Self] = CallerDepartment, [Team] = CallerDepartment, [Sfr3Agent] = Sfr3Department,
			[OtherAgent] = OtherDepartment, [Om] = Sfr3Department, [TeamStl] = Sfr3Department
		};
		var senior = new Dictionary<int, IReadOnlyList<string>> { [Om] = [OperationsManager], [TeamStl] = [SeniorTeamLead] };

		var directory = Substitute.For<IEmployeeDirectory>();
		directory.CurrentEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(Self);
		directory.IsRosteredAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true); // BR-ACC-010: no unrostered people here
		directory.GetAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
			departments.TryGetValue(call.Arg<int>(), out var dept)
				? new EmployeeInfo(call.Arg<int>(), "F", "L", null, dept, "D", null, true, [])
				: null);
		directory.TeamMemberIdsAsync(Self, Arg.Any<bool>(), Arg.Any<CancellationToken>())
			.Returns(new HashSet<int> { Team, TeamStl });
		directory.DepartmentEmployeeIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
			(IReadOnlySet<int>)departments.Where(d => d.Value == call.Arg<int>()).Select(d => d.Key).ToHashSet());
		directory.SeniorStaffCodesAsync(Arg.Any<CancellationToken>()).Returns(senior);

		var user = Substitute.For<ICurrentUser>();
		user.GetAccessTypeCodesAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyCollection<string>)codes);

		var sets = Substitute.For<IRecordDepartmentSets>();
		sets.GetAsync(RecordDepartmentSet.Sfr3Metrics, Arg.Any<CancellationToken>())
			.Returns((IReadOnlySet<int>)(sfr3 ?? [Sfr3Department]).ToHashSet());

		return new Org(new RecordScope(user, directory, sets), sets);
	}

	/// <summary>An evaluation about <paramref name="subject"/> stored under <paramref name="department"/>, created by the caller unless it is about the caller.</summary>
	private static ScopedRecord Evaluation(int subject, int? department, bool signed = false) =>
		new(subject, subject == Self ? OtherEmployeeId : Self, department, signed);

	private const char Allowed = 'A', NotFound = 'N', Conflict = 'C';

	private static async Task<char> Outcome(Func<Task> act)
	{
		try { await act(); return Allowed; }
		catch (NotFoundException) { return NotFound; }
		catch (ConflictException) { return Conflict; }
	}

	private static async Task<List<(int, int?)>> ListAsync(RecordScope scope, ScopePolicy policy, params ScopedRecord[] rows) =>
		(await scope.ApplyAsync(rows.AsQueryable(), policy, r => r.SubjectEmployeeId, r => r.DepartmentId))
			.AsEnumerable().Select(r => (r.SubjectEmployeeId, r.DepartmentId)).ToList();

	// ---- HR only ---------------------------------------------------------------------------------

	[Fact]
	public async Task BR_PEV_011_Hr_ListsOnlyEvaluationsStoredUnderAnSfr3Department()
	{
		var scope = Make([HrPersonnel]).Scope;

		var listed = await ListAsync(scope, Pev,
			Evaluation(Sfr3Agent, Sfr3Department),
			Evaluation(OtherAgent, OtherDepartment),
			Evaluation(Team, CallerDepartment),
			Evaluation(Om, Sfr3Department),           // senior staff: HR passes the overlay (BR-ACC-003)
			Evaluation(Sfr3Agent, null),              // no stored department: in no set
			Evaluation(OtherAgent, Sfr3Department),   // stored 19, though the employee is now in 20
			Evaluation(Self, OtherDepartment));       // the HR user's own evaluation (BR-ACC-002)

		Assert.Equal(
			[(Sfr3Agent, Sfr3Department), (Om, Sfr3Department), (OtherAgent, Sfr3Department), (Self, OtherDepartment)],
			listed);
	}

	[Fact]
	public async Task BR_PEV_011_Hr_NonSfr3Evaluation_IsExactlyTheMissingRecord404()
	{
		var scope = Make([HrPersonnel]).Scope;
		var missing = Ref.NotFound().Message;

		foreach (var act in new Func<IScopedRecord?, Task>[]
		{
			r => scope.EnsureCanViewAsync(Pev, Ref, r),
			r => scope.EnsureCanEditAsync(Pev, Ref, r),
			r => scope.EnsureCanDeleteAsync(Pev, Ref, r),
			r => scope.EnsureCanSignAsync(Pev, Ref, r, SignerRole.Supervisor),
			r => scope.EnsureCanSignAsync(Pev, Ref, r, SignerRole.Employee)
		})
		{
			var forMissing = await Assert.ThrowsAsync<NotFoundException>(() => act(null));
			var forHidden = await Assert.ThrowsAsync<NotFoundException>(() => act(Evaluation(OtherAgent, OtherDepartment)));
			var forNoDepartment = await Assert.ThrowsAsync<NotFoundException>(() => act(Evaluation(Sfr3Agent, null)));
			Assert.Equal(missing, forMissing.Message);
			Assert.Equal(missing, forHidden.Message);
			Assert.Equal(missing, forNoDepartment.Message);
		}
	}

	[Fact]
	public async Task BR_PEV_011_Hr_IsJudgedOnTheStoredDepartment_NotTheEmployeesCurrentOne()
	{
		var scope = Make([HrPersonnel]).Scope;

		// Employee 3 is in department 19 now, but this evaluation was written under 20.
		Assert.Equal(NotFound, await Outcome(() => scope.EnsureCanViewAsync(Pev, Ref, Evaluation(Sfr3Agent, OtherDepartment))));
		// Employee 4 is in department 20 now, but this evaluation was written under 19.
		Assert.Equal(Allowed, await Outcome(() => scope.EnsureCanViewAsync(Pev, Ref, Evaluation(OtherAgent, Sfr3Department))));
	}

	[Fact]
	public async Task BR_PEV_011_Hr_Sfr3Evaluation_IsVisible_AndEveryWriteIs409ViewOnly()
	{
		var scope = Make([HrPersonnel]).Scope;
		var record = Evaluation(Sfr3Agent, Sfr3Department);

		await scope.EnsureCanViewAsync(Pev, Ref, record);
		await scope.EnsureCanViewAsync(Pev, Ref, Evaluation(Om, Sfr3Department));

		foreach (var act in new Func<Task>[]
		{
			() => scope.EnsureCanEditAsync(Pev, Ref, record),
			() => scope.EnsureCanDeleteAsync(Pev, Ref, record),
			() => scope.EnsureCanSignAsync(Pev, Ref, record, SignerRole.Supervisor),
			() => scope.EnsureCanCreateAboutAsync(Pev, Sfr3Agent)
		})
			Assert.Equal(ViewOnly, (await Assert.ThrowsAsync<ConflictException>(act)).Message);

		// Create is judged on the department the employee is in now (the one a new evaluation stores):
		// outside the set, the employee is the same 404 as an unknown one.
		var hidden = await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanCreateAboutAsync(Pev, OtherAgent));
		Assert.Equal(RecordRef.Employee(OtherAgent).NotFound().Message, hidden.Message);
	}

	[Fact]
	public async Task BR_PEV_011_Hr_WithAnEmptySfr3Set_SeesOnlyTheirOwnEvaluations()
	{
		var scope = Make([HrPersonnel], sfr3: []).Scope;

		var listed = await ListAsync(scope, Pev, Evaluation(Sfr3Agent, Sfr3Department), Evaluation(Self, OtherDepartment));

		Assert.Equal([(Self, OtherDepartment)], listed);
		Assert.Equal(NotFound, await Outcome(() => scope.EnsureCanViewAsync(Pev, Ref, Evaluation(Sfr3Agent, Sfr3Department))));
	}

	// ---- HR plus a writing type ------------------------------------------------------------------

	[Fact]
	public async Task BR_PEV_011_TeamLeadPlusHr_OnAnHrOnlyEvaluation_EveryWriteIs409ViewOnly()
	{
		var scope = Make([TeamLead, HrPersonnel]).Scope;
		var hrOnly = Evaluation(Sfr3Agent, Sfr3Department);

		await scope.EnsureCanViewAsync(Pev, Ref, hrOnly);
		foreach (var act in new Func<Task>[]
		{
			() => scope.EnsureCanEditAsync(Pev, Ref, hrOnly),
			() => scope.EnsureCanDeleteAsync(Pev, Ref, hrOnly),
			() => scope.EnsureCanSignAsync(Pev, Ref, hrOnly, SignerRole.Supervisor),
			() => scope.EnsureCanCreateAboutAsync(Pev, Sfr3Agent)
		})
			Assert.Equal(ViewOnly, (await Assert.ThrowsAsync<ConflictException>(act)).Message);

		// Outside both reaches: hidden.
		Assert.Equal(NotFound, await Outcome(() => scope.EnsureCanViewAsync(Pev, Ref, Evaluation(OtherAgent, OtherDepartment))));
	}

	[Fact]
	public async Task BR_PEV_011_TeamLeadPlusHr_OwnTeamEvaluations_StayWritable_InAnyDepartment()
	{
		var scope = Make([TeamLead, HrPersonnel]).Scope;

		foreach (var department in new int?[] { CallerDepartment, Sfr3Department, null })
		{
			var own = Evaluation(Team, department);
			await scope.EnsureCanViewAsync(Pev, Ref, own);
			await scope.EnsureCanEditAsync(Pev, Ref, own);
			await scope.EnsureCanDeleteAsync(Pev, Ref, own);
			await scope.EnsureCanSignAsync(Pev, Ref, own, SignerRole.Supervisor);
		}
		await scope.EnsureCanCreateAboutAsync(Pev, Team);

		// The TL cannot see an STL in their team (BR-ACC-003); HR can, in an SFR3 department, but only to read.
		var stl = Evaluation(TeamStl, Sfr3Department);
		await scope.EnsureCanViewAsync(Pev, Ref, stl);
		Assert.Equal(ViewOnly, (await Assert.ThrowsAsync<ConflictException>(() => scope.EnsureCanEditAsync(Pev, Ref, stl))).Message);
		Assert.Equal(NotFound, await Outcome(() => scope.EnsureCanViewAsync(Pev, Ref, Evaluation(TeamStl, OtherDepartment))));
	}

	[Fact]
	public async Task BR_PEV_011_TeamLeadPlusHr_ListIsTheUnionOfTeamReachAndHrsSfr3Reach()
	{
		var scope = Make([TeamLead, HrPersonnel]).Scope;

		var listed = await ListAsync(scope, Pev,
			Evaluation(Team, CallerDepartment),       // TL
			Evaluation(Team, null),                   // TL: the department does not matter to TL
			Evaluation(Sfr3Agent, Sfr3Department),    // HR
			Evaluation(Sfr3Agent, OtherDepartment),   // neither
			Evaluation(OtherAgent, OtherDepartment),  // neither
			Evaluation(TeamStl, Sfr3Department),      // HR (TL is held back by the overlay)
			Evaluation(TeamStl, CallerDepartment),    // neither
			Evaluation(Self, OtherDepartment));       // self

		Assert.Equal(
			[(Team, CallerDepartment), (Team, null), (Sfr3Agent, Sfr3Department), (TeamStl, Sfr3Department), (Self, OtherDepartment)],
			listed);
	}

	// ---- Every other type: exactly EmployeeRecord ------------------------------------------------

	public static TheoryData<string> TypesButHr()
	{
		var data = new TheoryData<string>();
		foreach (var code in AccessTypeCodes.All.Where(c => c != HrPersonnel)) data.Add(code);
		return data;
	}

	[Theory]
	[MemberData(nameof(TypesButHr))]
	public async Task BR_PEV_011_EveryTypeButHr_IsExactlyEmployeeRecord_AndReadsNoSet(string type)
	{
		var org = Make([type]);
		var records = new[] { Self, Team, Sfr3Agent, OtherAgent, Om, TeamStl }
			.SelectMany(s => new[] { Evaluation(s, Sfr3Department), Evaluation(s, OtherDepartment), Evaluation(s, null) })
			.ToArray();

		foreach (var record in records)
		{
			Assert.Equal(await Outcome(() => org.Scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, record)),
				await Outcome(() => org.Scope.EnsureCanViewAsync(Pev, Ref, record)));
			Assert.Equal(await Outcome(() => org.Scope.EnsureCanEditAsync(ScopePolicies.EmployeeRecord, Ref, record)),
				await Outcome(() => org.Scope.EnsureCanEditAsync(Pev, Ref, record)));
			Assert.Equal(await Outcome(() => org.Scope.EnsureCanDeleteAsync(ScopePolicies.EmployeeRecord, Ref, record)),
				await Outcome(() => org.Scope.EnsureCanDeleteAsync(Pev, Ref, record)));
		}
		Assert.Equal(await ListAsync(org.Scope, ScopePolicies.EmployeeRecord, records), await ListAsync(org.Scope, Pev, records));
		await org.Sets.DidNotReceiveWithAnyArgs().GetAsync(default);
	}

	[Fact]
	public void BR_PEV_011_HrReach_IsSfr3PevOnly_WhileDecision2IsD2()
	{
		// Decision #2 = D2: HR reaches nothing in the other modules; PEV sets HR = All + the SFR3 limit itself.
		Assert.Equal(RecordReach.None, ScopePolicies.EmployeeRecord.ReachOf(HrPersonnel));
		Assert.Null(ScopePolicies.EmployeeRecord.DepartmentLimitOf(HrPersonnel));
		Assert.Equal(RecordReach.All, Pev.ReachOf(HrPersonnel));
		Assert.Equal(RecordDepartmentSet.Sfr3Metrics, Pev.DepartmentLimitOf(HrPersonnel));
		Assert.Contains(HrPersonnel, Pev.ReadOnlyTypes);
		Assert.Contains(HrPersonnel, ScopePolicies.EmployeeRecord.ReadOnlyTypes);
	}

	[Fact]
	public async Task BR_PEV_011_EmployeeRecord_HrOnly_SeesNoOneElse_AndReadsNoSet()
	{
		var org = Make([HrPersonnel]);
		var records = new[] { Evaluation(Sfr3Agent, Sfr3Department), Evaluation(OtherAgent, OtherDepartment), Evaluation(Self, Sfr3Department) };

		foreach (var record in records.Where(r => r.SubjectEmployeeId != Self))
			Assert.Equal(NotFound, await Outcome(() => org.Scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, record)));
		var listed = await ListAsync(org.Scope, ScopePolicies.EmployeeRecord, records);

		Assert.Equal([(Self, (int?)Sfr3Department)], listed);
		await org.Sets.DidNotReceiveWithAnyArgs().GetAsync(default);
	}

	[Fact]
	public async Task BR_PEV_011_EmployeeRecord_TeamLeadPlusHr_ListsAndViewsExactlyWhatTeamLeadAloneDoes()
	{
		// Review C1: an HR-list email beside a TL grant must not open other modules company-wide.
		var alone = Make([TeamLead]).Scope;
		var withHr = Make([TeamLead, HrPersonnel]).Scope;
		var records = new[] { Self, Team, Sfr3Agent, OtherAgent, Om, TeamStl }
			.SelectMany(s => new[] { Evaluation(s, Sfr3Department), Evaluation(s, OtherDepartment) })
			.ToArray();

		foreach (var record in records)
			Assert.Equal(await Outcome(() => alone.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, record)),
				await Outcome(() => withHr.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, record)));
		Assert.Equal(await ListAsync(alone, ScopePolicies.EmployeeRecord, records),
			await ListAsync(withHr, ScopePolicies.EmployeeRecord, records));
		Assert.Equal(NotFound, await Outcome(() =>
			withHr.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, Evaluation(Sfr3Agent, Sfr3Department))));
	}

	// ---- Plumbing --------------------------------------------------------------------------------

	[Fact]
	public async Task BR_PEV_011_ListWithoutTheDepartmentColumn_IsRefusedForANarrowedPolicy()
	{
		var scope = Make([Admin]).Scope;
		var rows = new[] { Evaluation(Team, CallerDepartment) }.AsQueryable();

		await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ApplyAsync(rows, Pev, r => r.SubjectEmployeeId));
		// The department overload works for any policy and changes nothing for one without limits.
		Assert.Single(await scope.ApplyAsync(rows, ScopePolicies.EmployeeRecord, r => r.SubjectEmployeeId, r => r.DepartmentId));
	}

	[Fact]
	public async Task BR_PEV_011_TheSfr3SetIsReadOncePerRequest()
	{
		var org = Make([HrPersonnel]);
		var record = Evaluation(Sfr3Agent, Sfr3Department);

		await org.Scope.EnsureCanViewAsync(Pev, Ref, record);
		await org.Scope.EnsureCanViewAsync(Pev, Ref, record);
		await ListAsync(org.Scope, Pev, record);

		await org.Sets.ReceivedWithAnyArgs(1).GetAsync(default);
	}
}
