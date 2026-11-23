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
/// Portal Home (Plan 01 Task 2): BR-ACC-007 and BR-ACC-008 live in the two source base classes,
/// HomeService only aggregates. The base classes are driven here with in-memory rows.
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
			RecordId = r.Id, SubjectName = "Employee " + r.Subject, Action = "Created", At = r.At
		};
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

		public Task EnsureCanViewAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanCreateAboutAsync(ScopePolicy policy, int employeeId, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanEditAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanDeleteAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, CancellationToken ct = default) => throw new NotSupportedException();
		public Task EnsureCanSignAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record, SignerRole role, CancellationToken ct = default) => throw new NotSupportedException();
	}

	private static ICurrentUser User(int? employeeId)
	{
		var user = Substitute.For<ICurrentUser>();
		user.GetEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(new ValueTask<int?>(employeeId));
		return user;
	}

	private static IEmployeeDirectory Directory(string firstName = "Ana")
	{
		var directory = Substitute.For<IEmployeeDirectory>();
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

	private static RecentActivityRow Item(int id, int minutesAgo) =>
		new() { RecordId = id, SubjectName = $"S{id}", Action = "Signed", At = Now.AddMinutes(-minutesAgo) };

	private static HomeService Home(
		IEnumerable<IAwaitingSignatureSource>? awaiting = null,
		IEnumerable<IRecentActivitySource>? recent = null,
		int? employeeId = Me) =>
		new(User(employeeId), Directory(), awaiting ?? [], recent ?? []);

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
	public async Task Home_module_catalog_titles_and_routes_are_the_prototype_rows()
	{
		var home = (await Home().GetHomeAsync()).Data!;

		Assert.Equal(
			[
				("Scorecard", "/scorecards"), ("Performance Evaluation", "/performance-evaluations"),
				("Coaching", "/coaching"), ("PIP", "/pips"), ("Violation", "/violation-reports"),
				("Attendance EVR", "/trainee-attendance/my-evrs"), ("Policy Documents", "/policies")
			],
			home.Modules.Select(m => (m.Title, m.Route)));
	}

	[Fact]
	public async Task Home_with_no_sources_has_zero_total_and_null_tiles()
	{
		var home = (await Home().GetHomeAsync()).Data!;

		Assert.Equal("Ana", home.FirstName);
		Assert.Equal(0, home.AwaitingTotal);
		Assert.All(home.Modules, m => Assert.Null(m.AwaitingCount));
		Assert.Empty(home.Recent);
		Assert.Equal(["Awaiting your signature", "Modules with items waiting", "Recent updates"], home.Tiles.Select(t => t.Label));
		Assert.All(home.Tiles, t => Assert.Null(t.Value));
	}

	[Fact]
	public async Task Home_tiles_sum_registered_modules()
	{
		var sut = Home(
			awaiting: [Awaiting(DashboardModuleKeys.Scorecard, 2), Awaiting(DashboardModuleKeys.Ovr, 0), Awaiting(DashboardModuleKeys.Policy, 5)],
			recent: [Recent(DashboardModuleKeys.Scorecard, Item(1, 1), Item(2, 2))]);

		var home = (await sut.GetHomeAsync()).Data!;

		Assert.Equal(7, home.AwaitingTotal);
		Assert.Equal([7, 2, 2], home.Tiles.Select(t => t.Value));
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
		Assert.Contains(typeof(RowAwaitingSource), awaiting.Select(d => d.ImplementationType));
		Assert.Contains(typeof(RowRecentSource), recent.Select(d => d.ImplementationType));
		Assert.DoesNotContain(awaiting.Concat(recent), d => d.ImplementationType!.IsAbstract || d.ImplementationType.ContainsGenericParameters);
		Assert.All(awaiting.Concat(recent), d => Assert.Equal(ServiceLifetime.Scoped, d.Lifetime));
		Assert.Equal(once.Count, twice.Count); // idempotent: a second scan adds nothing
	}

	[Fact]
	public void Application_registers_the_home_service()
	{
		var services = new ServiceCollection().AddApplication();

		Assert.Contains(services, d => d.ServiceType == typeof(IHomeService) && d.ImplementationType == typeof(HomeService));
	}
}
