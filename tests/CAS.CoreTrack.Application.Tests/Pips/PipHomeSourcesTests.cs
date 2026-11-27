using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Application.Features.Pips;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>
/// The PIP's Home pieces on SQLite (relational, so a projection that does not translate fails here): awaiting
/// signature (BR-ACC-007, ruling R16), recent activity (BR-ACC-008) and the Open PIPs tile (BR-ACC-009).
/// </summary>
public sealed class PipHomeSourcesTests : PipTestBase
{
	private async Task<TResult> HomeAsync<TSource, TResult>(int employeeId, Func<TSource, Task<TResult>> call, params string[] codes)
		where TSource : class
	{
		await using var request = Db.Request(employeeId, codes);
		var source = request.ServiceProvider.GetServices<TSource>()
			.Single(s => s is PipAwaitingSource or PipRecentSource or PipOpenTileSource);
		return await call(source);
	}

	private Task<HomeTileValue> TileAsync(int employeeId, params string[] codes) =>
		HomeAsync<IHomeTileSource, HomeTileValue>(employeeId, s => s.GetAsync(), codes);

	private Task<int> AwaitingAsync(int employeeId) => HomeAsync<IAwaitingSignatureSource, int>(employeeId, s => s.CountAsync());

	[Fact]
	public async Task BR_ACC_007_home_awaiting_counts_my_pips_with_the_pip_or_a_live_checkin_unsigned()
	{
		var first = await CreateIdAsync(TlA, Agent10);
		var second = await CreateIdAsync(Admin, Agent10);
		await CreateIdAsync(TlA, Agent11);
		var deleted = await CreateIdAsync(TlA, Agent10);
		await As(TlA, s => s.DeleteAsync(deleted));

		Assert.Equal(2, await AwaitingAsync(Agent10));
		await AcknowledgeAsync(Agent10, first);
		Assert.Equal(1, await AwaitingAsync(Agent10));

		// Signed PIP, then an unsigned check-in: waiting again (old SelectPipEmployeePendingCount).
		var checkInId = await AddCheckInIdAsync(TlA, first);
		Assert.Equal(2, await AwaitingAsync(Agent10));
		await AcknowledgeCheckInAsync(Agent10, first, checkInId);
		Assert.Equal(1, await AwaitingAsync(Agent10));

		// A deleted check-in waits for nothing.
		await AcknowledgeAsync(Agent10, second);
		var removed = await AddCheckInIdAsync(Admin, second);
		await DeleteCheckInAsync(Admin, second, removed);
		Assert.Equal(0, await AwaitingAsync(Agent10));
		Assert.Equal(0, await AwaitingAsync(TlA)); // PIPs they wrote are not about them
	}

	[Fact]
	public async Task BR_ACC_008_home_recent_activity_is_scoped()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(TlB, Agent20);
		Db.SetNow(Now.AddMinutes(1));
		await AcknowledgeAsync(Agent10, id);

		var mine = await HomeAsync<IRecentActivitySource, IReadOnlyList<RecentActivityRow>>(TlA, s => s.GetRecentAsync(8));
		var row = Assert.Single(mine);
		Assert.Equal((id, "First10 Last10", "acknowledged", (string?)null, Now.AddMinutes(1)),
			(row.RecordId, row.SubjectName, row.Action, row.ActorName, row.At));

		Db.SetNow(Now.AddMinutes(2));
		await AddCheckInIdAsync(TlA, id);
		var updated = Assert.Single(await HomeAsync<IRecentActivitySource, IReadOnlyList<RecentActivityRow>>(TlA, s => s.GetRecentAsync(8)));
		Assert.Equal(("updated", "First2 Last2"), (updated.Action, updated.ActorName));

		var other = Assert.Single(await HomeAsync<IRecentActivitySource, IReadOnlyList<RecentActivityRow>>(TlB, s => s.GetRecentAsync(8)));
		Assert.Equal(("created", "First3 Last3"), (other.Action, other.ActorName));
	}

	[Fact]
	public async Task BR_ACC_009_open_pips_counts_only_in_scope_not_completed()
	{
		await CreateIdAsync(TlA, Agent10);                           // open, PIP unsigned
		var signedOpen = await CreateIdAsync(TlA, Agent11);          // open: PIP signed, a check-in unsigned
		await AcknowledgeAsync(Agent11, signedOpen);
		await AddCheckInIdAsync(TlA, signedOpen);
		var completed = await CreateIdAsync(TlA, Agent10);           // Completed: adds nothing
		await AcknowledgeAsync(Agent10, completed);
		var deleted = await CreateIdAsync(TlA, Agent11);             // deleted: adds nothing
		await As(TlA, s => s.DeleteAsync(deleted));
		await CreateIdAsync(TlB, Agent20);                           // out of TlA's scope, unsigned

		var tlA = await TileAsync(TlA);
		Assert.Equal(2, tlA.Value);
		Assert.Equal("1 waiting on employee signature", tlA.Hint);   // the hint counts the PIP's own signature only

		var admin = await TileAsync(Admin);
		Assert.Equal((3, "2 waiting on employee signature"), (admin.Value, admin.Hint));
		var tlB = await TileAsync(TlB);
		Assert.Equal((1, "1 waiting on employee signature"), (tlB.Value, tlB.Hint));
	}

	[Fact]
	public async Task BR_ACC_009_open_pips_with_no_pips_is_zero_not_null()
	{
		var none = await TileAsync(TlA);
		Assert.Equal(0, none.Value);
		Assert.Null(none.Hint);

		// All open PIPs signed by the employee (a check-in still open): a value, and no hint.
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);
		await AddCheckInIdAsync(TlA, id);
		Assert.Equal((1, (string?)null), ((await TileAsync(TlA)).Value, (await TileAsync(TlA)).Hint));
		// HR reaches no PIP (decision #2 = D2).
		Assert.Equal((0, (string?)null), ((await TileAsync(Hr)).Value, (await TileAsync(Hr)).Hint));
	}
}
