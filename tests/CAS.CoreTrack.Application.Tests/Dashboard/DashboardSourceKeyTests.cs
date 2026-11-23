using System.Reflection;
using System.Runtime.CompilerServices;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Dashboard;

namespace CAS.CoreTrack.Application.Tests.Dashboard;

/// <summary>
/// HomeService fails fast (500) on a mis-keyed module or tile source; this catches the same mistake
/// in CI. It reads every real source's <c>ModuleKey</c> / <c>TileKey</c> from the assemblies the DI
/// scan covers (<see cref="DashboardSourceRegistration"/>: Application and Infrastructure).
/// </summary>
/// <remarks>
/// Keys are read from an uninitialised instance (no constructor runs, so no dependencies are
/// needed). That works because a source's key is a constant
/// (<c>public override string ModuleKey =&gt; DashboardModuleKeys.Scorecard;</c>); a key computed
/// from constructor state reads as null here and is reported, which is the intent.
/// </remarks>
public class DashboardSourceKeyTests
{
	private static readonly Assembly[] ScannedAssemblies =
	[
		typeof(DashboardSourceRegistration).Assembly,                       // Application
		typeof(CAS.CoreTrack.Infrastructure.DependencyInjection).Assembly   // Infrastructure
	];

	private static readonly IReadOnlySet<string> ModuleKeys =
		DashboardModuleCatalog.All.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);

	private static IEnumerable<Type> Concrete<TContract>(IEnumerable<Assembly> assemblies) =>
		assemblies.SelectMany(a => a.GetTypes())
			.Where(t => t is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
			            && typeof(TContract).IsAssignableFrom(t));

	/// <summary>Every key problem among <paramref name="types"/> for one contract; empty when all is well.</summary>
	private static List<string> KeyProblems<TContract>(
		IEnumerable<Type> types, Func<TContract, string?> keyOf,
		IReadOnlySet<string> validKeys, string keyName, string catalogName)
	{
		var problems = new List<string>();
		var seen = new Dictionary<string, Type>(StringComparer.Ordinal);

		foreach (var type in types.Where(typeof(TContract).IsAssignableFrom))
		{
			var key = keyOf((TContract)RuntimeHelpers.GetUninitializedObject(type));
			if (key is null || !validKeys.Contains(key))
				problems.Add($"{type.Name}: {typeof(TContract).Name}.{keyName} '{key}' is not in {catalogName}.");
			else if (!seen.TryAdd(key, type))
				problems.Add($"{seen[key].Name} and {type.Name}: both are {typeof(TContract).Name} for '{key}'.");
		}

		return problems;
	}

	private static List<string> ModuleKeyProblems<TContract>(IEnumerable<Type> types, Func<TContract, string?> keyOf) =>
		KeyProblems(types, keyOf, ModuleKeys, "ModuleKey", nameof(DashboardModuleCatalog));

	private static List<string> TileKeyProblems(IEnumerable<Type> types) =>
		KeyProblems<IHomeTileSource>(types, s => s.TileKey, DashboardTileCatalog.SourceKeys, "TileKey", $"{nameof(DashboardTileCatalog)}.{nameof(DashboardTileCatalog.SourceKeys)}");

	[Fact]
	public void Every_registered_source_has_a_unique_catalog_key()
	{
		var problems = ModuleKeyProblems<IAwaitingSignatureSource>(Concrete<IAwaitingSignatureSource>(ScannedAssemblies), s => s.ModuleKey)
			.Concat(ModuleKeyProblems<IRecentActivitySource>(Concrete<IRecentActivitySource>(ScannedAssemblies), s => s.ModuleKey))
			.Concat(TileKeyProblems(Concrete<IHomeTileSource>(ScannedAssemblies)))
			.ToList();

		Assert.Empty(problems);
	}

	// ---- Self-check: the helper above really fails for a bad key ------------------------------
	// Stubs never instantiated through a constructor; they implement the interfaces directly so they
	// need no dependencies. They live here, not in Application, so the check above stays clean.

	private sealed class ScorecardAwaiting : IAwaitingSignatureSource
	{
		public string ModuleKey => DashboardModuleKeys.Scorecard;
		public Task<int> CountAsync(CancellationToken ct = default) => Task.FromResult(0);
	}

	private sealed class SecondScorecardAwaiting : IAwaitingSignatureSource
	{
		public string ModuleKey => DashboardModuleKeys.Scorecard;
		public Task<int> CountAsync(CancellationToken ct = default) => Task.FromResult(0);
	}

	private sealed class MisKeyedRecent : IRecentActivitySource
	{
		public string ModuleKey => "scorecards"; // typo: not a DashboardModuleKeys constant
		public Task<IReadOnlyList<RecentActivityRow>> GetRecentAsync(int take, CancellationToken ct = default) =>
			Task.FromResult<IReadOnlyList<RecentActivityRow>>([]);
	}

	private sealed class StatefulKeyAwaiting(string key) : IAwaitingSignatureSource
	{
		public string ModuleKey => key;
		public Task<int> CountAsync(CancellationToken ct = default) => Task.FromResult(0);
	}

	private sealed class OpenPipsTile : IHomeTileSource
	{
		public string TileKey => DashboardTileKeys.OpenPips;
		public Task<HomeTileValue> GetAsync(CancellationToken ct = default) => Task.FromResult(new HomeTileValue(0, null));
	}

	private sealed class SecondOpenPipsTile : IHomeTileSource
	{
		public string TileKey => DashboardTileKeys.OpenPips;
		public Task<HomeTileValue> GetAsync(CancellationToken ct = default) => Task.FromResult(new HomeTileValue(0, null));
	}

	private sealed class MisKeyedTile : IHomeTileSource
	{
		public string TileKey => "open-pip"; // typo: not a DashboardTileKeys constant
		public Task<HomeTileValue> GetAsync(CancellationToken ct = default) => Task.FromResult(new HomeTileValue(0, null));
	}

	private sealed class AwaitingTile : IHomeTileSource
	{
		public string TileKey => DashboardTileKeys.Awaiting; // HomeService computes this tile itself
		public Task<HomeTileValue> GetAsync(CancellationToken ct = default) => Task.FromResult(new HomeTileValue(0, null));
	}

	private sealed class StatefulKeyTile(string key) : IHomeTileSource
	{
		public string TileKey => key;
		public Task<HomeTileValue> GetAsync(CancellationToken ct = default) => Task.FromResult(new HomeTileValue(0, null));
	}

	[Fact]
	public void Key_check_flags_duplicate_unknown_and_non_constant_keys()
	{
		Type[] types = [typeof(ScorecardAwaiting), typeof(SecondScorecardAwaiting), typeof(MisKeyedRecent), typeof(StatefulKeyAwaiting)];

		var awaiting = ModuleKeyProblems<IAwaitingSignatureSource>(types, s => s.ModuleKey);
		var recent = ModuleKeyProblems<IRecentActivitySource>(types, s => s.ModuleKey);

		Assert.Equal(2, awaiting.Count);
		Assert.Contains(awaiting, p => p.Contains(nameof(SecondScorecardAwaiting)) && p.Contains("both"));
		Assert.Contains(awaiting, p => p.Contains(nameof(StatefulKeyAwaiting)) && p.Contains("not in DashboardModuleCatalog"));
		Assert.Equal([$"{nameof(MisKeyedRecent)}: IRecentActivitySource.ModuleKey 'scorecards' is not in DashboardModuleCatalog."], recent);
	}

	[Fact]
	public void Key_check_flags_duplicate_unknown_awaiting_and_non_constant_tile_keys()
	{
		Type[] types =
		[
			typeof(OpenPipsTile), typeof(SecondOpenPipsTile), typeof(MisKeyedTile), typeof(AwaitingTile), typeof(StatefulKeyTile),
			typeof(ScorecardAwaiting) // another contract: ignored by the tile check
		];

		var problems = TileKeyProblems(types);

		Assert.Equal(4, problems.Count);
		Assert.Contains(problems, p => p.Contains(nameof(SecondOpenPipsTile)) && p.Contains("both"));
		Assert.Contains($"{nameof(MisKeyedTile)}: IHomeTileSource.TileKey 'open-pip' is not in DashboardTileCatalog.SourceKeys.", problems);
		Assert.Contains($"{nameof(AwaitingTile)}: IHomeTileSource.TileKey 'awaiting' is not in DashboardTileCatalog.SourceKeys.", problems);
		Assert.Contains(problems, p => p.Contains(nameof(StatefulKeyTile)) && p.Contains("not in DashboardTileCatalog.SourceKeys"));
	}

	[Fact]
	public void Key_check_passes_distinct_catalog_keys()
	{
		Assert.Empty(ModuleKeyProblems<IAwaitingSignatureSource>([typeof(ScorecardAwaiting)], s => s.ModuleKey));
		Assert.Empty(TileKeyProblems([typeof(OpenPipsTile)]));
	}
}
