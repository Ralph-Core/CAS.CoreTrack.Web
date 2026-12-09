using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Application.Features.Ovr;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>
/// The OVR's Home pieces on SQLite (relational, so a projection that does not translate fails here): awaiting
/// signature (BR-ACC-007, BR-OVR-004), recent activity (BR-ACC-008) and the Violations, 30 days tile (BR-ACC-009).
/// </summary>
public sealed class OvrHomeSourcesTests : OvrTestBase
{
	private async Task<TResult> HomeAsync<TSource, TResult>(int employeeId, Func<TSource, Task<TResult>> call) where TSource : class
	{
		await using var request = Db.Request(employeeId);
		var source = request.ServiceProvider.GetServices<TSource>()
			.Single(s => s is OvrAwaitingSource or OvrRecentSource or OvrViolationsTileSource);
		return await call(source);
	}

	private Task<HomeTileValue> TileAsync(int employeeId) =>
		HomeAsync<IHomeTileSource, HomeTileValue>(employeeId, s => s.GetAsync());

	private Task<int> AwaitingAsync(int employeeId) => HomeAsync<IAwaitingSignatureSource, int>(employeeId, s => s.CountAsync());

	private Task<IReadOnlyList<RecentActivityRow>> RecentAsync(int employeeId) =>
		HomeAsync<IRecentActivitySource, IReadOnlyList<RecentActivityRow>>(employeeId, s => s.GetRecentAsync(8));

	/// <summary>Creates a report as <paramref name="creator"/> as if on <paramref name="when"/>, then puts the clock back.</summary>
	private async Task<int> CreateOnAsync(DateTime when, int creator, int employeeId)
	{
		Db.SetNow(when);
		var id = await CreateIdAsync(creator, employeeId);
		Db.SetNow(Now);
		return id;
	}

	/// <summary>The tile's Business Unit is the Team Roster team (ISS-001): move the employee onto a team of that name.</summary>
	private void SetTeam(int employeeId, string team)
	{
		Db.Exec($"UPDATE app.EmployeeRosters SET IsActive = 0 WHERE EmployeeId = {employeeId}");
		Db.RosterTeam(9000 + employeeId, team, null);
		Db.Roster(employeeId, 9000 + employeeId, null);
	}

	[Fact]
	public async Task BR_ACC_007_home_awaiting_counts_my_pending_reports_without_my_signature()
	{
		var first = await CreateIdAsync(TlA, Agent10);
		var supervisorSigned = await CreateIdAsync(TlA, Agent10, Png);
		await CreateIdAsync(TlA, Agent11);
		var deleted = await CreateIdAsync(TlA, Agent10);
		await DeleteAsync(TlA, deleted);

		Assert.Equal(2, await AwaitingAsync(Agent10));
		await AcknowledgeAsync(Agent10, first);
		Assert.Equal(1, await AwaitingAsync(Agent10));

		await AcknowledgeAsync(Agent10, supervisorSigned); // supervisor already signed: Completed
		Assert.Equal(0, await AwaitingAsync(Agent10));
		Assert.Equal(0, await AwaitingAsync(TlA)); // reports they wrote are not about them
	}

	[Fact]
	public async Task BR_ACC_007_home_awaiting_ignores_a_report_signed_by_the_employee_and_waiting_on_the_supervisor()
	{
		// BR-OVR-004: Pending with the employee signed and the Supervisor not is waiting on the Supervisor, not on me.
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal(0, await AwaitingAsync(Agent10));
	}

	[Fact]
	public async Task BR_ACC_008_home_recent_activity_is_scoped_and_reads_created_then_acknowledged()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(TlB, Agent20);
		var deleted = await CreateIdAsync(TlA, Agent11);
		await DeleteAsync(TlA, deleted);

		var row = Assert.Single(await RecentAsync(TlA));
		Assert.Equal((id, "First10 Last10", "created", "First2 Last2"), (row.RecordId, row.SubjectName, row.Action, row.ActorName));

		Db.SetNow(Now.AddMinutes(1));
		await AcknowledgeAsync(Agent10, id);
		var acknowledged = Assert.Single(await RecentAsync(TlA));
		Assert.Equal(("acknowledged", (string?)null, Now.AddMinutes(1)), (acknowledged.Action, acknowledged.ActorName, acknowledged.At));

		var other = Assert.Single(await RecentAsync(TlB));
		Assert.Equal("First20 Last20", other.SubjectName);
	}

	[Fact]
	public async Task BR_ACC_009_violations_30_days_counts_only_in_scope_within_30_days()
	{
		await CreateOnAsync(Now.AddDays(-10), TlA, Agent10);
		await CreateOnAsync(Now.AddDays(-20), TlA, Agent11);
		await CreateOnAsync(Now.AddDays(-40), TlA, Agent10);                 // too old
		await CreateOnAsync(Now.AddDays(-10), TlB, Agent20);                 // outside TlA's scope
		var deleted = await CreateOnAsync(Now.AddDays(-5), TlA, Agent10);    // deleted
		await DeleteAsync(TlA, deleted);

		Assert.Equal(2, (await TileAsync(TlA)).Value);
		Assert.Equal(3, (await TileAsync(Admin)).Value);
		Assert.Equal(1, (await TileAsync(TlB)).Value);
		Assert.Equal(0, (await TileAsync(Hr)).Value); // HR reaches no OVR (decision #2 = D2)
	}

	[Fact]
	public async Task BR_ACC_009_violations_30_days_window_starts_at_manila_midnight_thirty_days_ago()
	{
		var start = Now.Date.AddDays(-30);
		await CreateOnAsync(start, TlA, Agent10);                    // first instant of the window: counted
		await CreateOnAsync(start.AddSeconds(-1), TlA, Agent10);     // the second before: not

		Assert.Equal(1, (await TileAsync(TlA)).Value);
	}

	[Fact]
	public async Task BR_ACC_009_violations_hint_lists_top_two_business_units_most_frequent_first()
	{
		SetTeam(Agent10, "HCV");
		SetTeam(Agent11, "Support");
		SetTeam(Agent20, "Sales");
		for (var i = 0; i < 3; i++) await CreateOnAsync(Now.AddDays(-i - 1), Admin, Agent10);
		for (var i = 0; i < 2; i++) await CreateOnAsync(Now.AddDays(-i - 1), Admin, Agent11);
		await CreateOnAsync(Now.AddDays(-1), Admin, Agent20);
		await CreateOnAsync(Now.AddDays(-40), Admin, Agent20); // outside the window: never in the hint's figures

		var tile = await TileAsync(Admin);
		Assert.Equal((6, "HCV · Support"), (tile.Value, tile.Hint));
	}

	[Fact]
	public async Task BR_ACC_009_violations_hint_ties_break_by_business_unit_name()
	{
		SetTeam(Agent10, "Zeta");
		SetTeam(Agent11, "Alpha");
		SetTeam(Agent20, "Mid");
		foreach (var employee in new[] { Agent10, Agent11, Agent20 }) await CreateOnAsync(Now.AddDays(-1), Admin, employee);

		Assert.Equal("Alpha · Mid", (await TileAsync(Admin)).Hint);
	}

	[Fact]
	public async Task BR_ACC_009_violations_hint_follows_the_callers_scope()
	{
		SetTeam(Agent10, "HCV");
		SetTeam(Agent20, "Sales");
		await CreateOnAsync(Now.AddDays(-1), Admin, Agent10);
		await CreateOnAsync(Now.AddDays(-1), Admin, Agent20);

		var tile = await TileAsync(TlA); // sees Agent10 only
		Assert.Equal((1, "HCV"), (tile.Value, tile.Hint));
	}

	[Fact]
	public async Task BR_ACC_009_violations_hint_absent_when_zero()
	{
		await CreateOnAsync(Now.AddDays(-40), TlA, Agent10);

		var tile = await TileAsync(TlA);
		Assert.Equal(0, tile.Value);
		Assert.Null(tile.Hint);
	}
}
