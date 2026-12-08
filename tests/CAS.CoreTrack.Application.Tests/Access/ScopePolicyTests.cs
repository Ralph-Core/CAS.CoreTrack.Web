using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Infrastructure.Records;
using NSubstitute;
using static CAS.CoreTrack.Application.Common.Access.AccessTypeCodes;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// ScopePolicies.EmployeeRecord (Scorecard, PEV, Coaching, PIP, OVR) through RecordScope, with
/// NSubstitute fakes for ICurrentUser and IEmployeeDirectory.
/// </summary>
public class ScopePolicyTests
{
	// ---- The organisation every test runs in ----------------------------------------------
	// Caller: login 1001, employee 1, department 10.
	// Team of 1 (direct reports)   : 2, and the senior subjects 6 (OM), 7 (BPM), 8 (STL)
	// Sub-team (one level down)    : 3
	// Department 10 (current, HRIS): 1, 2, 3, 4, 6, 7, 8   · department 20: 5
	// The senior subjects sit inside the caller's team AND department on purpose: every lead
	// reaches them structurally, so only the BR-ACC-003 overlay decides whether they are visible.
	private const int CallerUserId = 1001;
	// CreatedBy holds an HRIS EmployeeId (ADR 0010): "created by the caller" is the caller's EmployeeId
	// (Self by default), and CallerUserId is the LOGIN id, which must never count as ownership.
	private const int OtherEmployeeId = 9999;
	private const int Self = 1, Team = 2, SubTeam = 3, Dept = 4, OtherDept = 5, Om = 6, Bpm = 7, Stl = 8;

	private static readonly Dictionary<string, int> Subjects = new()
	{
		["self"] = Self, ["team"] = Team, ["subteam"] = SubTeam, ["dept"] = Dept,
		["otherdept"] = OtherDept, ["om"] = Om, ["bpm"] = Bpm, ["stl"] = Stl
	};

	private static readonly ScopePolicy Policy = ScopePolicies.EmployeeRecord;
	private static readonly RecordRef Ref = new("Evaluation", 42);

	private sealed record Org(IEmployeeDirectory Directory, ICurrentUser User, RecordScope Scope);

	private static Org Make(string[] callerCodes, int? callerEmployeeId = Self,
		Dictionary<int, string[]>? extraCodes = null, Dictionary<int, int>? extraDepartments = null,
		int[]? extraTeam = null)
	{
		var departments = new Dictionary<int, int>
		{
			[Self] = 10, [Team] = 10, [SubTeam] = 10, [Dept] = 10, [OtherDept] = 20, [Om] = 10, [Bpm] = 10, [Stl] = 10
		};
		foreach (var (id, dept) in extraDepartments ?? []) departments[id] = dept;

		var codes = new Dictionary<int, string[]>
		{
			[Om] = [OperationsManager], [Bpm] = [BusinessProcessManager], [Stl] = [SeniorTeamLead]
		};
		foreach (var (id, c) in extraCodes ?? []) codes[id] = c;

		var team = new HashSet<int> { Team, Om, Bpm, Stl };
		team.UnionWith(extraTeam ?? []);
		var teamAndSub = new HashSet<int>(team) { SubTeam };

		var directory = Substitute.For<IEmployeeDirectory>();
		directory.CurrentEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(callerEmployeeId);
		directory.IsRosteredAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true); // BR-ACC-010: no unrostered people here
		directory.GetAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
		{
			var id = call.Arg<int>();
			return departments.TryGetValue(id, out var dept)
				? new EmployeeInfo(id, "F", "L", null, dept, "D" + dept, null, true, codes.GetValueOrDefault(id) ?? [])
				: null;
		});
		directory.TeamMemberIdsAsync(Self, false, Arg.Any<CancellationToken>()).Returns(team);
		directory.TeamMemberIdsAsync(Self, true, Arg.Any<CancellationToken>()).Returns(teamAndSub);
		directory.DepartmentEmployeeIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
			(IReadOnlySet<int>)departments.Where(d => d.Value == call.Arg<int>()).Select(d => d.Key).ToHashSet());
		directory.SeniorStaffCodesAsync(Arg.Any<CancellationToken>()).Returns(
			codes.Where(c => c.Value.Any(SeniorStaff.Contains))
				.ToDictionary(c => c.Key, c => (IReadOnlyList<string>)c.Value));

		var user = Substitute.For<ICurrentUser>();
		user.UserId.Returns(CallerUserId);
		user.GetAccessTypeCodesAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyCollection<string>)callerCodes);

		return new Org(directory, user, new RecordScope(user, directory, Substitute.For<IRecordDepartmentSets>()));
	}

	/// <summary>A record about <paramref name="subject"/>, created by the caller unless it is about the caller.</summary>
	private static ScopedRecord RecordAbout(int subject, bool signed = false, int? createdBy = null) =>
		new(subject, createdBy ?? (subject == Self ? OtherEmployeeId : Self), 10, signed);

	[Fact]
	public async Task C1_BR_ACC_001_DepartmentLeadWithoutADepartment_ReachesNobodyByDepartment_ButKeepsSelf()
	{
		// The directory view keeps employees with no department (LEFT JOIN): their DepartmentId is null.
		var org = Make([DepartmentLead]);
		org.Directory.GetAsync(Self, Arg.Any<CancellationToken>())
			.Returns(new EmployeeInfo(Self, "F", "L", null, null, null, null, true, []));

		Assert.Equal(NotFound, await Run(org.Scope, "view", Dept));
		Assert.Equal(Allowed, await Run(org.Scope, "view", Self));
		await org.Directory.DidNotReceiveWithAnyArgs().DepartmentEmployeeIdsAsync(default);
	}

	// ---- Outcomes ----------------------------------------------------------------------------
	private const char Allowed = 'A', NotFound = 'N', Conflict = 'C';

	private static async Task<char> Outcome(Func<Task> act)
	{
		try { await act(); return Allowed; }
		catch (NotFoundException) { return NotFound; }
		catch (ConflictException) { return Conflict; }
	}

	private static Task<char> Run(RecordScope scope, string action, int subject) => Outcome(action switch
	{
		"view" => () => scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(subject)),
		"create" => () => scope.EnsureCanCreateAboutAsync(Policy, subject),
		"editUnsigned" => () => scope.EnsureCanEditAsync(Policy, Ref, RecordAbout(subject)),
		"editSigned" => () => scope.EnsureCanEditAsync(Policy, Ref, RecordAbout(subject, signed: true)),
		"deleteUnsigned" => () => scope.EnsureCanDeleteAsync(Policy, Ref, RecordAbout(subject)),
		"deleteSigned" => () => scope.EnsureCanDeleteAsync(Policy, Ref, RecordAbout(subject, signed: true)),
		_ => throw new ArgumentOutOfRangeException(nameof(action))
	});

	// ---- The expectation table ---------------------------------------------------------------
	// A = allowed, N = 404 NotFound, C = 409 Conflict.
	// Columns: view, create, edit unsigned, edit signed, delete unsigned, delete signed.
	// Records are created by the caller (so "own" for DL/STL/TL), except the self record, which
	// someone else wrote about the caller (BR-ACC-004 forbids writing it yourself).
	//
	// Matrix lines (business-rules-reference §0, ADR 0006, and the decisions recorded with BR-ACC-001…006):
	// - Admin/OM/BPM: view all, create, edit any until signed, delete any even signed  -> A A A C A A
	// - HR: decision #2 = D2 (BR-PEV-011): no reach in EmployeeRecord (SFR3 PEV only)  -> self only
	//   (the RBAC matrix's "HR views all, read-only" returns if #2 is answered "all modules")
	// - DL: own department; STL: own team + sub-team; TL: own team; create; edit own until
	//   signed; delete own unsigned only                                               -> A A A C A C
	// - Agent: own records only                                                         -> self only
	// - Out of reach (BR-ACC-001) or hidden by the overlay (BR-ACC-003)                 -> N N N N N N
	// - BR-ACC-003 ranks: Admin 0, OM = BPM 1, DL 2, STL 3, TL 4, Agent 5; Admin (and HR, where it reaches) see all.
	//   Anyone holding OM, BPM or STL is covered, and the caller must outrank their best senior code.
	//   OM/BPM do not see each other; DL (2) sees the STL (3) in their department; STL and TL do not.
	// - BR-ACC-002: everyone views the record about themselves; BR-ACC-004: nobody creates one, and
	//   (with NoSelfRecords) nobody edits or deletes one either                         -> A C C C C C
	// - BR-ACC-006: the overlay does not stop Admin creating about an OM/BPM.
	private static readonly string[] Table =
	[
		//  type                    subject       view create editU editS delU delS
		$"{Admin}                  self          A C C C C C",
		$"{Admin}                  team          A A A C A A",
		$"{Admin}                  subteam       A A A C A A",
		$"{Admin}                  dept          A A A C A A",
		$"{Admin}                  otherdept     A A A C A A",
		$"{Admin}                  om            A A A C A A",
		$"{Admin}                  bpm           A A A C A A",
		$"{Admin}                  stl           A A A C A A",

		$"{OperationsManager}      self          A C C C C C",
		$"{OperationsManager}      team          A A A C A A",
		$"{OperationsManager}      subteam       A A A C A A",
		$"{OperationsManager}      dept          A A A C A A",
		$"{OperationsManager}      otherdept     A A A C A A",
		$"{OperationsManager}      om            N N N N N N",
		$"{OperationsManager}      bpm           N N N N N N",
		$"{OperationsManager}      stl           A A A C A A",

		$"{BusinessProcessManager} self          A C C C C C",
		$"{BusinessProcessManager} team          A A A C A A",
		$"{BusinessProcessManager} subteam       A A A C A A",
		$"{BusinessProcessManager} dept          A A A C A A",
		$"{BusinessProcessManager} otherdept     A A A C A A",
		$"{BusinessProcessManager} om            N N N N N N",
		$"{BusinessProcessManager} bpm           N N N N N N",
		$"{BusinessProcessManager} stl           A A A C A A",

		$"{HrPersonnel}            self          A C C C C C",
		$"{HrPersonnel}            team          N N N N N N",
		$"{HrPersonnel}            subteam       N N N N N N",
		$"{HrPersonnel}            dept          N N N N N N",
		$"{HrPersonnel}            otherdept     N N N N N N",
		$"{HrPersonnel}            om            N N N N N N",
		$"{HrPersonnel}            bpm           N N N N N N",
		$"{HrPersonnel}            stl           N N N N N N",

		$"{DepartmentLead}         self          A C C C C C",
		$"{DepartmentLead}         team          A A A C A C",
		$"{DepartmentLead}         subteam       A A A C A C",
		$"{DepartmentLead}         dept          A A A C A C",
		$"{DepartmentLead}         otherdept     N N N N N N",
		$"{DepartmentLead}         om            N N N N N N",
		$"{DepartmentLead}         bpm           N N N N N N",
		$"{DepartmentLead}         stl           A A A C A C",

		$"{SeniorTeamLead}         self          A C C C C C",
		$"{SeniorTeamLead}         team          A A A C A C",
		$"{SeniorTeamLead}         subteam       A A A C A C",
		$"{SeniorTeamLead}         dept          N N N N N N",
		$"{SeniorTeamLead}         otherdept     N N N N N N",
		$"{SeniorTeamLead}         om            N N N N N N",
		$"{SeniorTeamLead}         bpm           N N N N N N",
		$"{SeniorTeamLead}         stl           N N N N N N",

		$"{TeamLead}               self          A C C C C C",
		$"{TeamLead}               team          A A A C A C",
		$"{TeamLead}               subteam       N N N N N N",
		$"{TeamLead}               dept          N N N N N N",
		$"{TeamLead}               otherdept     N N N N N N",
		$"{TeamLead}               om            N N N N N N",
		$"{TeamLead}               bpm           N N N N N N",
		$"{TeamLead}               stl           N N N N N N",

		$"{Agent}                  self          A C C C C C",
		$"{Agent}                  team          N N N N N N",
		$"{Agent}                  subteam       N N N N N N",
		$"{Agent}                  dept          N N N N N N",
		$"{Agent}                  otherdept     N N N N N N",
		$"{Agent}                  om            N N N N N N",
		$"{Agent}                  bpm           N N N N N N",
		$"{Agent}                  stl           N N N N N N",
	];

	private static readonly string[] Actions =
		["view", "create", "editUnsigned", "editSigned", "deleteUnsigned", "deleteSigned"];

	private static IEnumerable<object[]> Cases(params string[] actions) =>
		from row in Table
		let cells = row.Split(' ', StringSplitOptions.RemoveEmptyEntries)
		from index in Enumerable.Range(0, Actions.Length)
		where actions.Contains(Actions[index])
		select new object[] { cells[0], cells[1], Actions[index], cells[2 + index][0] };

	public static IEnumerable<object[]> ViewCases => Cases("view");
	public static IEnumerable<object[]> CreateCases => Cases("create");
	public static IEnumerable<object[]> EditDeleteCases =>
		Cases("editUnsigned", "editSigned", "deleteUnsigned", "deleteSigned");

	[Fact]
	public void Table_CoversEveryTypeAndSubjectOnce()
	{
		var keys = Table.Select(r => r.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			.Select(c => (c[0], c[1])).ToList();
		Assert.Equal(64, keys.Distinct().Count());
		Assert.Equal(64, keys.Count);
		Assert.All(AccessTypeCodes.All, code => Assert.Equal(8, keys.Count(k => k.Item1 == code)));
	}

	[Theory]
	[MemberData(nameof(ViewCases))]
	public async Task BR_ACC_001_BR_ACC_002_BR_ACC_003_View_FollowsTheMatrix(string type, string subject, string action, char expected)
	{
		var org = Make([type]);
		Assert.Equal(expected, await Run(org.Scope, action, Subjects[subject]));
	}

	[Theory]
	[MemberData(nameof(CreateCases))]
	public async Task BR_ACC_004_Create_FollowsTheMatrix(string type, string subject, string action, char expected)
	{
		var org = Make([type]);
		Assert.Equal(expected, await Run(org.Scope, action, Subjects[subject]));
	}

	[Theory]
	[MemberData(nameof(EditDeleteCases))]
	public async Task BR_SIG_002_EditAndDelete_FollowTheMatrix(string type, string subject, string action, char expected)
	{
		var org = Make([type]);
		Assert.Equal(expected, await Run(org.Scope, action, Subjects[subject]));
	}

	public static IEnumerable<object[]> TypeCases => AccessTypeCodes.All.Select(c => new object[] { c });

	[Theory]
	[MemberData(nameof(TypeCases))]
	public async Task BR_ACC_001_Apply_ListsExactlyTheSubjectsTheCallerCanView(string type)
	{
		var org = Make([type]);
		var rows = Subjects.Values.Select(id => new ScopedRecord(id, null, null, false)).AsQueryable();

		var listed = (await org.Scope.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId)).Select(r => r.SubjectEmployeeId);

		var viewable = Table.Select(r => r.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			.Where(c => c[0] == type && c[2] == "A").Select(c => Subjects[c[1]]);
		Assert.Equal(viewable.Order(), listed.Order());
	}

	// ---- BR-ACC-005: one 404 ----------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_005_OutOfScopeRecord_Gives_ExactlyTheMissingRecord404()
	{
		var scope = Make([TeamLead]).Scope;
		var missing = NotFoundException.For("Evaluation", 42);

		foreach (var act in new Func<IScopedRecord?, Task>[]
		{
			r => scope.EnsureCanViewAsync(Policy, Ref, r),
			r => scope.EnsureCanEditAsync(Policy, Ref, r),
			r => scope.EnsureCanDeleteAsync(Policy, Ref, r),
			r => scope.EnsureCanSignAsync(Policy, Ref, r, SignerRole.Supervisor),
			r => scope.EnsureCanSignAsync(Policy, Ref, r, SignerRole.Employee)
		})
		{
			var forMissing = await Assert.ThrowsAsync<NotFoundException>(() => act(null));
			var forHidden = await Assert.ThrowsAsync<NotFoundException>(() => act(RecordAbout(OtherDept)));
			Assert.Equal(forMissing.GetType(), forHidden.GetType());
			Assert.Equal(missing.Message, forMissing.Message);
			Assert.Equal(missing.Message, forHidden.Message);
			Assert.Equal(missing.Message, Ref.NotFound().Message);
		}
	}

	[Fact]
	public async Task BR_ACC_005_CreateAboutOutOfScopeEmployee_Gives_ExactlyTheMissingEmployee404()
	{
		var tl = Make([TeamLead]).Scope;
		var hidden = await Assert.ThrowsAsync<NotFoundException>(() => tl.EnsureCanCreateAboutAsync(Policy, OtherDept));
		Assert.Equal(NotFoundException.For("Employee", OtherDept).Message, hidden.Message);

		var admin = Make([Admin]).Scope;
		var missing = await Assert.ThrowsAsync<NotFoundException>(() => admin.EnsureCanCreateAboutAsync(Policy, 404));
		Assert.Equal(NotFoundException.For("Employee", 404).Message, missing.Message);
		Assert.Equal(RecordRef.Employee(404).NotFound().Message, missing.Message);
	}

	// ---- BR-ACC-006 / BR-ACC-004 ------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_006_Admin_CreatesAboutOmAndBpm_OmCannotCreateAboutPeers()
	{
		var admin = Make([Admin]).Scope;
		await admin.EnsureCanCreateAboutAsync(Policy, Om);
		await admin.EnsureCanCreateAboutAsync(Policy, Bpm);

		var om = Make([OperationsManager]).Scope;
		await Assert.ThrowsAsync<NotFoundException>(() => om.EnsureCanCreateAboutAsync(Policy, Bpm));
	}

	[Fact]
	public async Task BR_ACC_004_CreateAboutYourself_Is409_EvenForAdmin()
	{
		var admin = Make([Admin]).Scope;
		var ex = await Assert.ThrowsAsync<ConflictException>(() => admin.EnsureCanCreateAboutAsync(Policy, Self));
		Assert.Contains("yourself", ex.Message);
	}

	// ---- BR-ACC-001: a caller with several types gets the union of what each type allows ---------

	public static TheoryData<string> WriterTypes()
	{
		var data = new TheoryData<string>();
		foreach (var code in AccessTypeCodes.All.Where(c => c != HrPersonnel)) data.Add(code);
		return data;
	}

	[Theory]
	[MemberData(nameof(WriterTypes))]
	public async Task BR_PEV_011_EmployeeRecord_AnyTypePlusHr_IsExactlyThatTypeAlone(string type)
	{
		// Decision #2 = D2: an HR-list email beside a real grant adds nothing outside SFR3 PEV
		// (review C1: TL + HR must not read every scorecard).
		var alone = Make([type]).Scope;
		var withHr = Make([type, HrPersonnel]).Scope;

		foreach (var (_, subject) in Subjects)
			foreach (var action in new[] { "view", "create", "editUnsigned", "editSigned", "deleteUnsigned", "deleteSigned" })
				Assert.Equal(await Run(alone, action, subject), await Run(withHr, action, subject));

		var rows = Subjects.Values.Select(id => new ScopedRecord(id, null, null, false)).AsQueryable();
		Assert.Equal(
			(await alone.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId)).Select(r => r.SubjectEmployeeId).Order(),
			(await withHr.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId)).Select(r => r.SubjectEmployeeId).Order());
	}

	[Fact]
	public async Task BR_ACC_001_MultiType_TeamLeadPlusDepartmentLead_ReachesTheDepartment()
	{
		var scope = Make([TeamLead, DepartmentLead]).Scope;
		await scope.EnsureCanEditAsync(Policy, Ref, RecordAbout(Dept));
		await scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(Stl));
		await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(OtherDept)));
	}

	[Fact]
	public async Task BR_PEV_011_EmployeeRecord_HrOnly_SeesNothingButTheirOwnRecords()
	{
		var scope = Make([HrPersonnel]).Scope;

		foreach (var (_, subject) in Subjects.Where(s => s.Value != Self))
			Assert.Equal(NotFound, await Run(scope, "view", subject));
		var rows = Subjects.Values.Select(id => new ScopedRecord(id, null, null, false)).AsQueryable();
		Assert.Equal([Self], (await scope.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId)).Select(r => r.SubjectEmployeeId));

		// Their own record (BR-ACC-002) stays visible; writing it is the BR-ACC-004 refusal.
		Assert.Equal(Allowed, await Run(scope, "view", Self));
		Assert.Contains("yourself", (await Assert.ThrowsAsync<ConflictException>(() =>
			scope.EnsureCanEditAsync(Policy, Ref, RecordAbout(Self)))).Message);
	}

	// ---- BR-ACC-001: department reach uses the subject's CURRENT department -------------------

	[Fact]
	public async Task BR_ACC_001_DepartmentReach_UsesTheSubjectsCurrentDepartment_NotTheSnapshot()
	{
		var scope = Make([DepartmentLead]).Scope;
		await Assert.ThrowsAsync<NotFoundException>(() =>
			scope.EnsureCanViewAsync(Policy, Ref, new ScopedRecord(OtherDept, Self, DepartmentId: 10, false)));
		await scope.EnsureCanViewAsync(Policy, Ref, new ScopedRecord(Dept, Self, DepartmentId: 20, false));
	}

	// ---- BR-ACC-003 ranks ------------------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_003_DepartmentLead_SeesAnStlInTheirDepartmentOnly()
	{
		const int stlElsewhere = 20;
		var scope = Make([DepartmentLead],
			extraCodes: new() { [stlElsewhere] = [SeniorTeamLead] },
			extraDepartments: new() { [stlElsewhere] = 20 }).Scope;
		await scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(Stl));
		await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(stlElsewhere)));
	}

	// BR-ACC-003 (amended 2026-11-21): anyone holding OM, BPM or STL is an overlay subject, whatever
	// else they hold. A caller type must rank strictly better than the subject's best SENIOR code
	// (OM = BPM 1, STL 3), or be Admin, HR or the subject. Reach is unchanged: the subject sits in
	// the caller's team and department, so every lead reaches them and only the overlay decides.
	[Theory]
	[InlineData(new[] { Admin, OperationsManager }, OperationsManager, 'N')]
	[InlineData(new[] { Admin, OperationsManager }, BusinessProcessManager, 'N')]
	[InlineData(new[] { Admin, OperationsManager }, DepartmentLead, 'N')]
	[InlineData(new[] { Admin, OperationsManager }, TeamLead, 'N')]
	[InlineData(new[] { Admin, OperationsManager }, Admin, 'A')]
	[InlineData(new[] { Admin, OperationsManager }, HrPersonnel, 'N')] // decision #2 = D2: HR reaches nothing here (the HR overlay bypass is pinned in PerformanceEvaluationScopeTests)
	[InlineData(new[] { DepartmentLead, SeniorTeamLead }, DepartmentLead, 'A')]
	[InlineData(new[] { DepartmentLead, SeniorTeamLead }, OperationsManager, 'A')]
	[InlineData(new[] { DepartmentLead, SeniorTeamLead }, SeniorTeamLead, 'N')]
	[InlineData(new[] { DepartmentLead, SeniorTeamLead }, TeamLead, 'N')]
	[InlineData(new[] { HrPersonnel, SeniorTeamLead }, TeamLead, 'N')]
	[InlineData(new[] { HrPersonnel, SeniorTeamLead }, DepartmentLead, 'A')]
	[InlineData(new[] { Agent, SeniorTeamLead }, TeamLead, 'N')]
	[InlineData(new[] { Agent, SeniorTeamLead }, DepartmentLead, 'A')]
	public async Task BR_ACC_003_AnyoneHoldingASeniorCode_IsAnOverlaySubject(string[] subjectCodes, string callerType, char expected)
	{
		const int subject = 30;
		var scope = Make([callerType],
			extraCodes: new() { [subject] = subjectCodes },
			extraDepartments: new() { [subject] = 10 },
			extraTeam: [subject]).Scope;

		Assert.Equal(expected, await Outcome(() => scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(subject))));

		// The list filter agrees with the detail check.
		var rows = new[] { new ScopedRecord(subject, null, null, false) }.AsQueryable();
		var listed = await scope.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId);
		Assert.Equal(expected == 'A' ? 1 : 0, listed.Count());
	}

	[Fact]
	public async Task BR_ACC_003_SeniorSubjectWithAnAdminCode_StillSeesTheirOwnRecords()
	{
		var scope = Make([Admin, OperationsManager], extraCodes: new() { [Self] = [Admin, OperationsManager] }).Scope;
		await scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(Self));
	}

	[Fact]
	public async Task BR_ACC_003_SeniorTeamLead_CannotSeeAnStlPeerInTheirSubTeam()
	{
		var scope = Make([SeniorTeamLead], extraCodes: new() { [SubTeam] = [SeniorTeamLead] }).Scope;
		await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(SubTeam)));
		await scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(Team));
	}

	[Fact]
	public async Task BR_ACC_002_SeniorSubject_AlwaysSeesTheirOwnRecords()
	{
		// The caller is an STL; the record is about them.
		var scope = Make([SeniorTeamLead], extraCodes: new() { [Self] = [SeniorTeamLead] }).Scope;
		await scope.EnsureCanViewAsync(Policy, Ref, RecordAbout(Self));
		await scope.EnsureCanSignAsync(Policy, Ref, RecordAbout(Self), SignerRole.Employee);
		var rows = new[] { new ScopedRecord(Self, null, null, false) }.AsQueryable();
		Assert.Single(await scope.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId));
	}

	// ---- BR-ACC-001: a non-employee login has no self, team or department reach ----------------

	[Fact]
	public async Task BR_ACC_001_NonEmployeeLogin_OnlyAllReachSeesAnything()
	{
		var admin = Make([Admin], callerEmployeeId: null).Scope;
		await admin.EnsureCanViewAsync(Policy, Ref, RecordAbout(Om));
		await admin.EnsureCanViewAsync(Policy, Ref, RecordAbout(Self)); // employee 1 is just another subject now
		await admin.EnsureCanCreateAboutAsync(Policy, Self);            // no self, so no BR-ACC-004 refusal

		var tl = Make([TeamLead, Agent], callerEmployeeId: null).Scope;
		await Assert.ThrowsAsync<NotFoundException>(() => tl.EnsureCanViewAsync(Policy, Ref, RecordAbout(Team)));
		await Assert.ThrowsAsync<NotFoundException>(() => tl.EnsureCanViewAsync(Policy, Ref, RecordAbout(Self)));
		var rows = Subjects.Values.Select(id => new ScopedRecord(id, null, null, false)).AsQueryable();
		Assert.Empty(await tl.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId));

		var none = Make([], callerEmployeeId: null).Scope;
		Assert.Empty(await none.ApplyAsync(rows, Policy, r => r.SubjectEmployeeId));
	}

	// ---- BR-SIG-002: own, signed, extra editors -------------------------------------------------

	[Theory]
	[InlineData(DepartmentLead, 'C')]
	[InlineData(SeniorTeamLead, 'C')]
	[InlineData(TeamLead, 'C')]
	[InlineData(Admin, 'A')]
	[InlineData(OperationsManager, 'A')]
	[InlineData(BusinessProcessManager, 'A')]
	public async Task BR_SIG_002_RecordCreatedBySomeoneElse_OnlyAdminOmBpmEditOrDelete(string type, char expected)
	{
		var scope = Make([type]).Scope;
		var notOwn = RecordAbout(Team, createdBy: OtherEmployeeId);
		Assert.Equal(expected, await Outcome(() => scope.EnsureCanEditAsync(Policy, Ref, notOwn)));
		Assert.Equal(expected, await Outcome(() => scope.EnsureCanDeleteAsync(Policy, Ref, notOwn)));
	}

	[Fact]
	public async Task BR_SIG_002_RefusalMessages_SayWhy()
	{
		var tl = Make([TeamLead]).Scope;
		var signed = await Assert.ThrowsAsync<ConflictException>(() =>
			tl.EnsureCanEditAsync(Policy, Ref, RecordAbout(Team, signed: true)));
		Assert.Contains("signed", signed.Message);
		var notOwn = await Assert.ThrowsAsync<ConflictException>(() =>
			tl.EnsureCanEditAsync(Policy, Ref, RecordAbout(Team, createdBy: OtherEmployeeId)));
		Assert.Contains("created", notOwn.Message);
	}

	[Fact]
	public async Task ADR0010_Own_IsTheCallersEmployeeId_NeverTheirLoginId()
	{
		var tl = Make([TeamLead]).Scope;

		// CreatedBy = the caller's EmployeeId: theirs.
		await tl.EnsureCanEditAsync(Policy, Ref, RecordAbout(Team, createdBy: Self));
		await tl.EnsureCanDeleteAsync(Policy, Ref, RecordAbout(Team, createdBy: Self));

		// CreatedBy = the caller's LOGIN id: some other employee's record that happens to carry the
		// same number. Not theirs.
		var ex = await Assert.ThrowsAsync<ConflictException>(() =>
			tl.EnsureCanEditAsync(Policy, Ref, RecordAbout(Team, createdBy: CallerUserId)));
		Assert.Contains("created", ex.Message);
		await Assert.ThrowsAsync<ConflictException>(() =>
			tl.EnsureCanDeleteAsync(Policy, Ref, RecordAbout(Team, createdBy: CallerUserId)));
	}

	[Fact]
	public async Task BR_SIG_002_ExtraEditors_AddAnEditor_ButNotPastTheLockOrTheScope()
	{
		// The pattern a module copies (e.g. BR-PIP-005, the PIP's creator): compare EmployeeIds (ADR 0010).
		var policy = Policy with { ExtraEditors = (_, caller) => caller.EmployeeId == Self };
		var scope = Make([TeamLead]).Scope;
		var notOwn = RecordAbout(Team, createdBy: OtherEmployeeId);

		await scope.EnsureCanEditAsync(policy, Ref, notOwn);
		await Assert.ThrowsAsync<ConflictException>(() => scope.EnsureCanEditAsync(policy, Ref, notOwn with { IsSignedByEmployee = true }));
		await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanEditAsync(policy, Ref, RecordAbout(OtherDept)));
		await Assert.ThrowsAsync<ConflictException>(() => scope.EnsureCanEditAsync(policy, Ref, RecordAbout(Self)));
	}

	// ---- Signing (contract for Task 7) -----------------------------------------------------------

	[Fact]
	public async Task BR_ACC_002_EmployeeSignature_OnlyTheSubject()
	{
		var agent = Make([Agent]).Scope;
		await agent.EnsureCanSignAsync(Policy, Ref, RecordAbout(Self), SignerRole.Employee);

		var admin = Make([Admin]).Scope;
		await Assert.ThrowsAsync<ConflictException>(() =>
			admin.EnsureCanSignAsync(Policy, Ref, RecordAbout(Team), SignerRole.Employee));
	}

	[Theory]
	[InlineData(TeamLead, Team, 'A')]
	[InlineData(Admin, Om, 'A')]
	[InlineData(HrPersonnel, Team, 'N')]     // decision #2 = D2: HR reaches nothing in EmployeeRecord
	[InlineData(Agent, Self, 'C')]           // the subject never signs as supervisor
	[InlineData(Admin, Self, 'C')]
	[InlineData(TeamLead, OtherDept, 'N')]   // out of scope
	[InlineData(OperationsManager, Bpm, 'N')]
	public async Task BR_ACC_001_SupervisorSignature_NeedsAWritingTypeThatReachesTheSubject(string type, int subject, char expected)
	{
		var scope = Make([type]).Scope;
		Assert.Equal(expected, await Outcome(() =>
			scope.EnsureCanSignAsync(Policy, Ref, RecordAbout(subject), SignerRole.Supervisor)));
	}

	// ---- Ranks ----------------------------------------------------------------------------------

	// BR-ACC-003 ranks: Admin 0, OM = BPM 1, DL 2, STL 3, TL 4, Agent 5; HR is outside the ranks.
	[Theory]
	[InlineData(Admin, 0)]
	[InlineData(OperationsManager, 1)]
	[InlineData(BusinessProcessManager, 1)]
	[InlineData(DepartmentLead, 2)]
	[InlineData(SeniorTeamLead, 3)]
	[InlineData(TeamLead, 4)]
	[InlineData(Agent, 5)]
	[InlineData(HrPersonnel, null)]
	public void BR_ACC_003_RankOf(string code, int? expected) =>
		Assert.Equal(expected, AccessTypeCodes.RankOf(code));

	// The overlay compares with the subject's best SENIOR code; anyone without one is not an overlay subject.
	[Theory]
	[InlineData(new[] { Admin, OperationsManager }, 1)]
	[InlineData(new[] { BusinessProcessManager }, 1)]
	[InlineData(new[] { DepartmentLead, SeniorTeamLead }, 3)]
	[InlineData(new[] { HrPersonnel, SeniorTeamLead }, 3)]
	[InlineData(new[] { OperationsManager, SeniorTeamLead }, 1)]
	[InlineData(new[] { Admin, DepartmentLead, TeamLead, Agent, HrPersonnel }, null)]
	[InlineData(new string[0], null)]
	public void BR_ACC_003_BestSeniorRank(string[] codes, int? expected) =>
		Assert.Equal(expected, AccessTypeCodes.BestSeniorRank(codes));
}

/// <summary>
/// SEC M2 guard: decision #2 = D2 (BR-PEV-011) gives HR_PERSONNEL record reach in Performance Evaluation ONLY. The
/// HR access list grants HR_PERSONNEL to whoever holds a listed email, so any other policy that lets HR reach a
/// record would open that module to every listed login too (the HR-list residual). Reflects over every static
/// policy, so a policy added later is covered without editing this test.
/// </summary>
public class ScopePolicyHrReachGuardTests
{
	private static IEnumerable<string> OtherPolicyNames() =>
		typeof(ScopePolicies).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
			.Where(f => f.FieldType == typeof(ScopePolicy) && f.Name != nameof(ScopePolicies.PerformanceEvaluation))
			.Select(f => f.Name);

	public static TheoryData<string> PoliciesOtherThanPerformanceEvaluation() => new(OtherPolicyNames());

	[Theory]
	[MemberData(nameof(PoliciesOtherThanPerformanceEvaluation))]
	public void SEC_M2_HrPersonnel_ReachesNothing_OutsidePerformanceEvaluation(string policyName)
	{
		var policy = (ScopePolicy)typeof(ScopePolicies).GetField(policyName)!.GetValue(null)!;

		Assert.True(policy.ReachOf(HrPersonnel) == RecordReach.None,
			$"ScopePolicies.{policyName} gives {HrPersonnel} reach {policy.ReachOf(HrPersonnel)}. Decision #2 = D2 " +
			"(BR-PEV-011): HR reaches SFR3 Performance Evaluation only, and every login on the HR access list holds " +
			$"{HrPersonnel}, so any other reach opens this module to the whole list (the HR-list residual). Widen it only " +
			"when decision #2 is re-answered, and then revisit the HR access list.");
	}

	[Fact]
	public void SEC_M2_TheGuardSeesThePolicies() =>
		Assert.Contains(nameof(ScopePolicies.EmployeeRecord), OtherPolicyNames());
}
