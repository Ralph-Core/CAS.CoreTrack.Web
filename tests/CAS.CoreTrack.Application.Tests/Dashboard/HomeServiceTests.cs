using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Dashboard;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Dashboard;

/// <summary>
/// Portal Home (Plan 01 Task 2, Plan 01b Task 2): BR-ACC-007 and BR-ACC-008 live in the two source
/// base classes; HomeService aggregates and applies BR-ACC-009 (no tiles or Recent activity for an
/// agent-only caller). The base classes are driven here with in-memory rows.
/// </summary>
public class HomeServiceTests
{
	private const int Me = 10;
	private static readonly DateTime Now = new(2026, 12, 2, 9, 0, 0);

	/// <summary>One module record as a module's query would expose it.</summary>
	public sealed record Row(int Id, int Subject, string Status, bool EmployeeSigned, DateTime At, bool IsDeleted = false);

	private sealed class ListExecutor : IQueryExecutor
	{
		public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.ToList());
		public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.Count());
		public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.FirstOrDefault());
	}

	/// <summary>A module's awaiting source, as Plans 02-09 will write one.</summary>
	private sealed class RowAwaitingSource(ICurrentUser currentUser, IQueryExecutor executor, IEnumerable<Row> rows)
		: AwaitingSignatureSource<Row>(currentUser, executor)
	{
		public override string ModuleKey => DashboardModuleKeys.Scorecard;
		protected override IQueryable<Row> Query() => rows.AsQueryable().Where(r => !r.IsDeleted);
		protected override Expression<Func<Row, int>> SubjectEmployeeId => r => r.Subject;
		protected override Expression<Func<Row, bool>> AwaitingEmployeeSignature =>
			r => r.Status == RecordStatus.Pending && !r.EmployeeSigned;
	}

	/// <summary>A module's recent-activity source, as Plans 02-09 will write one.</summary>
	private sealed class RowRecentSource(IRecordScope scope, IQueryExecutor executor, IEnumerable<Row> rows)
		: RecentActivitySource<Row>(scope, executor)
	{
		public override string ModuleKey => DashboardModuleKeys.Coaching;
		protected override ScopePolicy Policy => ScopePolicies.EmployeeRecord;
		protected override IQueryable<Row> Query() => rows.AsQueryable().Where(r => !r.IsDeleted);
		protected override Expression<Func<Row, int>> SubjectEmployeeId => r => r.Subject;
		protected override Expression<Func<Row, RecentActivityRow>> Project => r => new RecentActivityRow
		{
			RecordId = r.Id, SubjectName = "Employee " + r.Subject, Action = "created", At = r.At
		};
	}

	/// <summary>A module's tile source, as Plans 05-07 will write one (discovery only; never resolved).</summary>
	private sealed class OpenPipsTileStub : IHomeTileSource
	{
		public string TileKey => DashboardTileKeys.OpenPips;
		public Task<HomeTileValue> GetAsync(CancellationToken ct = default) => Task.FromResult(new HomeTileValue(0, null));
	}

	/// <summary>Scope that lets only <paramref name="visibleSubjects"/> through, and records what it saw.</summary>
	private sealed class SubjectScope(params int[] visibleSubjects) : IRecordScope
	{
		public ScopePolicy? PolicySeen { get; private set; }
		public int Calls { get; private set; }

		public Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, ScopePolicy policy,
			Expression<Func<T, int>> subjectEmployeeId, CancellationToken ct = default)
		{
			Calls++;
			PolicySeen = policy;
			var subject = subjectEmployeeId.Compile();
			return Task.FromResult(query.Where(x => visibleSubjects.Contains(subject(x))));
		}

		public Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, ScopePolicy policy,
			Expression<Func<T, int>> subjectEmployeeId, Expression<Func<T, int?>> recordDepartmentId,
			CancellationToken ct = default)
		{
			DepartmentCalls++;
			return ApplyAsync(query, policy, subjectEmployeeId, ct);
		}

		public int DepartmentCalls { get; private set; }

		public Task EnsureCanViewAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanCreateAboutAsync(ScopePolicy policy, int employeeId, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanEditAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanDeleteAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanSignAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, SignerRole role, CancellationToken ct = default) => throw new NotSupportedException();
	}

	private static ICurrentUser User(int? employeeId, params string[] codes)
	{
		var user = Substitute.For<ICurrentUser>();
		user.GetEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(new ValueTask<int?>(employeeId));
		user.GetAccessTypeCodesAsync(Arg.Any<CancellationToken>())
			.Returns(new ValueTask<IReadOnlyCollection<string>>(codes));
		return user;
	}

	private static IEmployeeDirectory Directory(string firstName = "Ana")
	{
		var directory = Substitute.For<IEmployeeDirectory>();
		directory.IsRosteredAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true); // BR-ACC-010
		directory.GetAsync(Me, Arg.Any<CancellationToken>())
			.Returns(new EmployeeInfo(Me, firstName, "Reyes", null, 5, "Ops", "Team A", true, []));
		return directory;
	}

	private static IAwaitingSignatureSource Awaiting(string key, int count)
	{
		var source = Substitute.For<IAwaitingSignatureSource>();
		source.ModuleKey.Returns(key);
		source.CountAsync(Arg.Any<CancellationToken>()).Returns(count);
		return source;
	}

	private static IRecentActivitySource Recent(string key, params RecentActivityRow[] rows)
	{
		var source = Substitute.For<IRecentActivitySource>();
		source.ModuleKey.Returns(key);
		source.GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(rows);
		return source;
	}

	private static IHomeTileSource Tile(string key, int value, string? hint = null)
	{
		var source = Substitute.For<IHomeTileSource>();
		source.TileKey.Returns(key);
		source.GetAsync(Arg.Any<CancellationToken>()).Returns(new HomeTileValue(value, hint));
		return source;
	}

	private static RecentActivityRow Item(int id, int minutesAgo) =>
		new() { RecordId = id, SubjectName = $"S{id}", Action = "signed", At = Now.AddMinutes(-minutesAgo) };

	/// <summary>The caller is a Team Lead unless <paramref name="codes"/> says otherwise.</summary>
	private static HomeService Home(
		IEnumerable<IAwaitingSignatureSource>? awaiting = null,
		IEnumerable<IRecentActivitySource>? recent = null,
		int? employeeId = Me,
		IEnumerable<IHomeTileSource>? tiles = null,
		string[]? codes = null) =>
		new(User(employeeId, codes ?? [AccessTypeCodes.TeamLead]), Directory(), awaiting ?? [], recent ?? [], tiles ?? []);

	// ---- BR-ACC-007 --------------------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_007_counts_only_my_pending_unsigned_records()
	{
		Row[] rows =
		[
			new(1, Me, RecordStatus.Pending, EmployeeSigned: false, Now),                 // counts
			new(2, Me, RecordStatus.Pending, EmployeeSigned: false, Now),                 // counts
			new(3, Me, RecordStatus.Completed, EmployeeSigned: true, Now),                // completed
			new(4, Me, RecordStatus.Pending, EmployeeSigned: true, Now),                  // I already signed (OVR: supervisor still to sign)
			new(5, 77, RecordStatus.Pending, EmployeeSigned: false, Now),                 // about someone I may supervise
			new(6, 78, RecordStatus.Pending, EmployeeSigned: false, Now),                 // about someone else
			new(7, Me, RecordStatus.Pending, EmployeeSigned: false, Now, IsDeleted: true) // unavailable (ADR 0002)
		];

		var mine = await new RowAwaitingSource(User(Me), new ListExecutor(), rows).CountAsync();
		var noEmployee = await new RowAwaitingSource(User(null), new ListExecutor(), rows).CountAsync();

		Assert.Equal(2, mine);
		Assert.Equal(0, noEmployee);
	}

	[Fact]
	public async Task BR_ACC_007_count_is_not_scope_filtered_so_a_policy_cannot_hide_my_own_records()
	{
		// The awaiting base takes no IRecordScope at all: the only filter is subject == me.
		var ctorParameters = typeof(AwaitingSignatureSource<Row>).GetConstructors(
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
			.SelectMany(c => c.GetParameters()).Select(p => p.ParameterType);
		Assert.DoesNotContain(typeof(IRecordScope), ctorParameters);

		var count = await new RowAwaitingSource(User(Me), new ListExecutor(),
			[new Row(1, Me, RecordStatus.Pending, false, Now)]).CountAsync();
		Assert.Equal(1, count);
	}

	// ---- BR-ACC-008 --------------------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_008_recent_activity_is_scoped()
	{
		const int visible = 20, hidden = 99;
		// 12 rows, one minute apart, newest first: the 3 newest are about a subject out of scope.
		var rows = Enumerable.Range(1, 12)
			.Select(i => new Row(i, i <= 3 ? hidden : visible, RecordStatus.Pending, false, Now.AddMinutes(-i)))
			.ToList();
		var scope = new SubjectScope(visible);

		var result = await new RowRecentSource(scope, new ListExecutor(), rows).GetRecentAsync(HomeService.RecentLimit);

		// Out-of-scope rows never appear, and the scope ran before Take: 8 in-scope rows fill the list.
		Assert.Equal(Enumerable.Range(4, 8), result.Select(r => r.RecordId));
		Assert.All(result, r => Assert.Equal($"Employee {visible}", r.SubjectName));
		Assert.Equal(1, scope.Calls);
		Assert.Same(ScopePolicies.EmployeeRecord, scope.PolicySeen);
		Assert.Equal(0, scope.DepartmentCalls);
	}

	/// <summary>A source over a department-narrowed policy (Performance Evaluation, BR-PEV-011).</summary>
	private sealed class DepartmentRecentSource(IRecordScope scope, IQueryExecutor executor, IEnumerable<Row> rows)
		: RecentActivitySource<Row>(scope, executor)
	{
		public override string ModuleKey => DashboardModuleKeys.PerformanceEvaluation;
		protected override ScopePolicy Policy => ScopePolicies.PerformanceEvaluation;
		protected override IQueryable<Row> Query() => rows.AsQueryable();
		protected override Expression<Func<Row, int>> SubjectEmployeeId => r => r.Subject;
		protected override Expression<Func<Row, int?>> RecordDepartmentId => r => 19;
		protected override Expression<Func<Row, RecentActivityRow>> Project => r => new RecentActivityRow
		{
			RecordId = r.Id, SubjectName = "Employee " + r.Subject, Action = "created", At = r.At
		};
	}

	[Fact]
	public async Task BR_PEV_011_recent_activity_passes_the_department_column_when_the_source_names_one()
	{
		var scope = new SubjectScope(20);

		await new DepartmentRecentSource(scope, new ListExecutor(), [new Row(1, 20, RecordStatus.Pending, false, Now)])
			.GetRecentAsync(HomeService.RecentLimit);

		Assert.Equal(1, scope.DepartmentCalls);
		Assert.Same(ScopePolicies.PerformanceEvaluation, scope.PolicySeen);
	}

	[Fact]
	public async Task BR_ACC_008_home_merges_modules_newest_first_and_keeps_eight()
	{
		var sut = Home(recent:
		[
			Recent(DashboardModuleKeys.Scorecard, Item(1, 1), Item(2, 4), Item(3, 6), Item(4, 8), Item(5, 10), Item(6, 12)),
			Recent(DashboardModuleKeys.Pip, Item(11, 2), Item(12, 3), Item(13, 5), Item(14, 7), Item(15, 9), Item(16, 11))
		]);

		var recent = (await sut.GetHomeAsync()).Data!.Recent;

		Assert.Equal([1, 11, 12, 2, 13, 3, 14, 4], recent.Select(r => r.RecordId));
		Assert.Equal(DashboardModuleKeys.Pip, recent[1].Module);
		Assert.Equal("PIP", recent[1].ModuleTitle);
	}

	[Fact]
	public async Task BR_ACC_008_recent_item_carries_the_actor_and_a_null_actor_stays_null()
	{
		// Open question (n): a supervisor's act names the supervisor; the subject's own act has no actor.
		var byActor = Item(1, 1) with { Action = "created", ActorName = "Maria Santos" };
		var bySubject = Item(2, 2) with { Action = "acknowledged" };
		var sut = Home(recent: [Recent(DashboardModuleKeys.Coaching, byActor, bySubject)]);

		var recent = (await sut.GetHomeAsync()).Data!.Recent;

		Assert.Equal("Maria Santos", recent[0].ActorName);
		Assert.Equal("created", recent[0].Action);
		Assert.Equal("S1", recent[0].SubjectName);
		Assert.Null(recent[1].ActorName);
		Assert.Equal("acknowledged", recent[1].Action);
	}

	// ---- BR-ACC-009: summary tiles -----------------------------------------------------------

	[Fact]
	public async Task BR_ACC_009_agent_only_caller_gets_no_tiles_and_no_recent()
	{
		var tile = Tile(DashboardTileKeys.OpenPips, 2, "1 waiting on employee signature");
		var recent = Recent(DashboardModuleKeys.Coaching, Item(1, 1));
		var sut = Home(
			awaiting: [Awaiting(DashboardModuleKeys.Scorecard, 1)], recent: [recent], tiles: [tile],
			codes: [AccessTypeCodes.Agent]);

		var home = (await sut.GetHomeAsync()).Data!;

		Assert.Empty(home.Tiles);
		Assert.Empty(home.Recent);
		await tile.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
		await recent.DidNotReceive().GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
		// The agent's own rows and counts are still theirs (BR-ACC-007).
		Assert.Equal(7, home.Modules.Count);
		Assert.Equal(1, home.Modules[0].AwaitingCount);
		Assert.Equal(1, home.AwaitingTotal);
	}

	[Fact]
	public async Task BR_ACC_009_caller_with_no_access_type_is_treated_as_agent_only()
	{
		var tile = Tile(DashboardTileKeys.OpenPips, 2);
		var recent = Recent(DashboardModuleKeys.Coaching, Item(1, 1));
		var sut = Home(tiles: [tile], recent: [recent], codes: []);

		var home = (await sut.GetHomeAsync()).Data!;

		Assert.Empty(home.Tiles);
		Assert.Empty(home.Recent);
		await tile.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
		await recent.DidNotReceive().GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[InlineData("TRAINEE")]                       // a code this build does not know
	[InlineData(AccessTypeCodes.Agent, "TRAINEE")] // agent plus an unknown code
	public async Task BR_ACC_009_caller_with_only_unknown_or_agent_codes_gets_no_tiles_and_no_recent(params string[] codes)
	{
		// Allow-list, fails closed: only Team Lead and above, and HR, see team figures.
		var tile = Tile(DashboardTileKeys.OpenPips, 2);
		var recent = Recent(DashboardModuleKeys.Coaching, Item(1, 1));
		var sut = Home(tiles: [tile], recent: [recent], codes: codes);

		var home = (await sut.GetHomeAsync()).Data!;

		Assert.Empty(home.Tiles);
		Assert.Empty(home.Recent);
		await tile.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
		await recent.DidNotReceive().GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[InlineData(AccessTypeCodes.Admin)]
	[InlineData(AccessTypeCodes.OperationsManager)]
	[InlineData(AccessTypeCodes.BusinessProcessManager)]
	[InlineData(AccessTypeCodes.DepartmentLead)]
	[InlineData(AccessTypeCodes.SeniorTeamLead)]
	[InlineData(AccessTypeCodes.HrPersonnel)] // open question (l): controller ruling, HR-only gets tiles
	public async Task BR_ACC_009_team_lead_and_above_and_hr_get_tiles_and_recent(string code)
	{
		var sut = Home(recent: [Recent(DashboardModuleKeys.Coaching, Item(1, 1))], codes: [code]);

		var home = (await sut.GetHomeAsync()).Data!;

		Assert.Equal(4, home.Tiles.Count);
		Assert.Single(home.Recent);
	}

	[Fact]
	public async Task BR_ACC_009_agent_who_also_holds_team_lead_gets_tiles()
	{
		var home = (await Home(codes: [AccessTypeCodes.Agent, AccessTypeCodes.TeamLead]).GetHomeAsync()).Data!;

		Assert.Equal(4, home.Tiles.Count);
	}

	[Fact]
	public async Task BR_ACC_009_team_lead_gets_four_tiles_in_catalog_order()
	{
		var tile = Tile(DashboardTileKeys.OpenPips, 2, "1 waiting on employee signature");
		var sut = Home(tiles: [tile], codes: [AccessTypeCodes.TeamLead]);

		var tiles = (await sut.GetHomeAsync()).Data!.Tiles;

		Assert.Equal(["awaiting", "open-pips", "violations-30-days", "policy-acknowledgement"], tiles.Select(t => t.Key));
		Assert.Equal(
			["Awaiting your signature", "Open PIPs", "Violations, 30 days", "Policy acknowledgement"],
			tiles.Select(t => t.Label));
		Assert.Equal(["count", "count", "count", "percent"], tiles.Select(t => t.Unit));
		Assert.Equal(2, tiles[1].Value);
		Assert.Equal("1 waiting on employee signature", tiles[1].Hint);
		Assert.Equal("count", tiles[1].Unit);
		// Review focus 2: an unfed tile is null ("—"), never 0 or 0%.
		Assert.Null(tiles[2].Value);
		Assert.Null(tiles[2].Hint);
		Assert.Null(tiles[3].Value);
		Assert.Null(tiles[3].Hint);
		Assert.Equal("percent", tiles[3].Unit);
		await tile.Received(1).GetAsync(Arg.Any<CancellationToken>());
	}

	[Theory]
	[InlineData(140, 100)]
	[InlineData(-5, 0)]
	[InlineData(85, 85)]
	public async Task BR_ACC_009_percent_tile_value_is_clamped_to_0_100(int fromSource, int shown)
	{
		var policy = Tile(DashboardTileKeys.PolicyAcknowledgement, fromSource, "105 of 124 signatures");
		var pips = Tile(DashboardTileKeys.OpenPips, 140); // a count is never clamped

		var tiles = (await Home(tiles: [policy, pips]).GetHomeAsync()).Data!.Tiles;

		Assert.Equal(shown, tiles.Single(t => t.Key == DashboardTileKeys.PolicyAcknowledgement).Value);
		Assert.Equal(140, tiles.Single(t => t.Key == DashboardTileKeys.OpenPips).Value);
	}

	[Fact]
	public async Task BR_ACC_007_awaiting_tile_hint_counts_modules_with_items()
	{
		async Task<HomeTileDto> AwaitingTileOf(params IAwaitingSignatureSource[] sources) =>
			(await Home(awaiting: sources).GetHomeAsync()).Data!.Tiles.Single(t => t.Key == DashboardTileKeys.Awaiting);

		var two = await AwaitingTileOf(Awaiting(DashboardModuleKeys.Scorecard, 3), Awaiting(DashboardModuleKeys.Pip, 2));
		var one = await AwaitingTileOf(Awaiting(DashboardModuleKeys.Coaching, 1), Awaiting(DashboardModuleKeys.Ovr, 0));
		var zero = await AwaitingTileOf(Awaiting(DashboardModuleKeys.Scorecard, 0), Awaiting(DashboardModuleKeys.Policy, 0));
		var none = await AwaitingTileOf();

		Assert.Equal(5, two.Value);
		Assert.Equal("Across 2 modules", two.Hint);
		Assert.Equal(1, one.Value);
		Assert.Equal("Across 1 module", one.Hint);
		Assert.Equal(0, zero.Value);
		Assert.Null(zero.Hint);
		Assert.Null(none.Value);
		Assert.Null(none.Hint);
		Assert.Equal("Awaiting your signature", two.Label);
		Assert.Equal("count", two.Unit);
	}

	// ---- Aggregation -------------------------------------------------------------------------

	[Fact]
	public async Task unregistered_module_reports_null_count()
	{
		var sut = Home(awaiting: [Awaiting(DashboardModuleKeys.Scorecard, 3)]);

		var home = (await sut.GetHomeAsync()).Data!;

		Assert.Equal(
			["scorecard", "performance-evaluation", "coaching", "pip", "ovr", "evr", "policy"],
			home.Modules.Select(m => m.Key));
		Assert.Equal(3, home.Modules[0].AwaitingCount);
		Assert.All(home.Modules.Skip(1), m => Assert.Null(m.AwaitingCount));
		Assert.Equal(3, home.AwaitingTotal);
	}

	[Fact]
	public async Task Home_module_catalog_titles_are_the_prototype_rows()
	{
		var home = (await Home().GetHomeAsync()).Data!;

		// Title is the short module name Recent activity also shows (ModuleTitle).
		Assert.Equal(
			["Scorecard", "Performance Evaluation", "Coaching", "PIP", "Violation", "Attendance EVR", "Policy Documents"],
			home.Modules.Select(m => m.Title));
	}

	[Fact]
	public async Task module_rows_link_to_my_records_pages()
	{
		var home = (await Home().GetHomeAsync()).Data!;

		// Open question (k), option 3: each row opens the module's "My records" page.
		Assert.Equal(
			[
				"/scorecards/my-records", "/performance-evaluations/my-records", "/coaching/my-records", "/pips/my-records",
				"/violation-reports/my-records", "/trainee-attendance/my-evrs", "/policies/my-records"
			],
			home.Modules.Select(m => m.Route));
		Assert.Equal(
			[
				"Scorecard Records", "Performance Evaluation Records", "Coaching Records", "PIP Records",
				"Violation Records", "Attendance EVR Records", "Policy Documents"
			],
			home.Modules.Select(m => m.RecordsTitle));
	}

	[Fact]
	public async Task Home_with_no_sources_has_zero_total_and_null_tiles()
	{
		var home = (await Home().GetHomeAsync()).Data!;

		Assert.Equal("Ana", home.FirstName);
		Assert.Equal(0, home.AwaitingTotal);
		Assert.All(home.Modules, m => Assert.Null(m.AwaitingCount));
		Assert.Empty(home.Recent);
		Assert.Equal(4, home.Tiles.Count);
		Assert.All(home.Tiles, t => Assert.Null(t.Value));
		Assert.All(home.Tiles, t => Assert.Null(t.Hint));
	}

	[Fact]
	public async Task Home_without_employee_has_empty_first_name()
	{
		var home = (await Home(employeeId: null).GetHomeAsync()).Data!;

		Assert.Equal(string.Empty, home.FirstName);
	}

	[Fact]
	public async Task Home_two_sources_for_one_module_fail_fast()
	{
		var sut = Home(awaiting: [Awaiting(DashboardModuleKeys.Pip, 1), Awaiting(DashboardModuleKeys.Pip, 2)]);

		await Assert.ThrowsAsync<InvalidOperationException>(() => sut.GetHomeAsync());
	}

	[Fact]
	public async Task Home_source_with_a_key_outside_the_catalog_fails_fast()
	{
		var sut = Home(recent: [Recent("scorecards")]);

		await Assert.ThrowsAsync<InvalidOperationException>(() => sut.GetHomeAsync());
	}

	[Fact]
	public async Task Home_two_tile_sources_for_one_tile_fail_fast()
	{
		var sut = Home(tiles: [Tile(DashboardTileKeys.OpenPips, 1), Tile(DashboardTileKeys.OpenPips, 2)]);

		await Assert.ThrowsAsync<InvalidOperationException>(() => sut.GetHomeAsync());
	}

	[Theory]
	[InlineData("open-pip")]                 // typo: not a DashboardTileKeys constant
	[InlineData(DashboardTileKeys.Awaiting)] // HomeService computes this tile; a source for it would be ignored
	public async Task Home_tile_source_with_a_key_outside_the_catalog_fails_fast(string key)
	{
		var sut = Home(tiles: [Tile(key, 1)]);

		await Assert.ThrowsAsync<InvalidOperationException>(() => sut.GetHomeAsync());
	}

	[Fact]
	public async Task Home_mis_keyed_tile_source_fails_fast_even_for_an_agent()
	{
		// The programming error surfaces on every Home load, not only on a Team Lead's.
		var sut = Home(tiles: [Tile("open-pip", 1)], codes: [AccessTypeCodes.Agent]);

		await Assert.ThrowsAsync<InvalidOperationException>(() => sut.GetHomeAsync());
	}

	// ---- Discovery ---------------------------------------------------------------------------

	[Fact]
	public void Sources_are_discovered_by_assembly_scan_as_scoped_and_only_once()
	{
		// The test assembly holds several sources (here, the relational tests, the key-check stubs).
		var once = new ServiceCollection().AddDashboardSources(typeof(HomeServiceTests).Assembly);
		var twice = new ServiceCollection()
			.AddDashboardSources(typeof(HomeServiceTests).Assembly)
			.AddDashboardSources(typeof(HomeServiceTests).Assembly);

		var awaiting = twice.Where(d => d.ServiceType == typeof(IAwaitingSignatureSource)).ToList();
		var recent = twice.Where(d => d.ServiceType == typeof(IRecentActivitySource)).ToList();
		var tiles = twice.Where(d => d.ServiceType == typeof(IHomeTileSource)).ToList();
		var all = awaiting.Concat(recent).Concat(tiles).ToList();
		Assert.Contains(typeof(RowAwaitingSource), awaiting.Select(d => d.ImplementationType));
		Assert.Contains(typeof(RowRecentSource), recent.Select(d => d.ImplementationType));
		Assert.Contains(typeof(OpenPipsTileStub), tiles.Select(d => d.ImplementationType));
		Assert.DoesNotContain(all, d => d.ImplementationType!.IsAbstract || d.ImplementationType.ContainsGenericParameters);
		Assert.All(all, d => Assert.Equal(ServiceLifetime.Scoped, d.Lifetime));
		Assert.Equal(once.Count, twice.Count); // idempotent: a second scan adds nothing
	}

	[Fact]
	public void Application_registers_the_home_service()
	{
		var services = new ServiceCollection().AddApplication();

		Assert.Contains(services, d => d.ServiceType == typeof(IHomeService) && d.ImplementationType == typeof(HomeService));
	}
}
