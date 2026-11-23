using System.Reflection;
using System.Runtime.CompilerServices;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Dashboard;

namespace CAS.CoreTrack.Application.Tests.Dashboard;

/// <summary>
/// HomeService fails fast (500) on a mis-keyed module source; this catches the same mistake in CI.
/// It reads every real source's <c>ModuleKey</c> from the assemblies the DI scan covers
/// (<see cref="DashboardSourceRegistration"/>: Application and Infrastructure).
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

	private static IEnumerable<Type> Concrete<TContract>(IEnumerable<Assembly> assemblies) =>
		assemblies.SelectMany(a => a.GetTypes())
			.Where(t => t is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
			            && typeof(TContract).IsAssignableFrom(t));

	/// <summary>Every key problem among <paramref name="types"/> for one contract; empty when all is well.</summary>
	private static List<string> KeyProblems<TContract>(IEnumerable<Type> types, Func<TContract, string?> keyOf)
	{
		var catalog = DashboardModuleCatalog.All.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
		var problems = new List<string>();
		var seen = new Dictionary<string, Type>(StringComparer.Ordinal);

		foreach (var type in types.Where(typeof(TContract).IsAssignableFrom))
		{
			var key = keyOf((TContract)RuntimeHelpers.GetUninitializedObject(type));
			if (key is null || !catalog.Contains(key))
				problems.Add($"{type.Name}: {typeof(TContract).Name}.ModuleKey '{key}' is not in DashboardModuleCatalog.");
			else if (!seen.TryAdd(key, type))
				problems.Add($"{seen[key].Name} and {type.Name}: both are {typeof(TContract).Name} for '{key}'.");
		}

		return problems;
	}

	[Fact]
	public void Every_registered_source_has_a_unique_catalog_key()
	{
		var problems = KeyProblems<IAwaitingSignatureSource>(Concrete<IAwaitingSignatureSource>(ScannedAssemblies), s => s.ModuleKey)
			.Concat(KeyProblems<IRecentActivitySource>(Concrete<IRecentActivitySource>(ScannedAssemblies), s => s.ModuleKey))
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

	[Fact]
	public void Key_check_flags_duplicate_unknown_and_non_constant_keys()
	{
		Type[] types = [typeof(ScorecardAwaiting), typeof(SecondScorecardAwaiting), typeof(MisKeyedRecent), typeof(StatefulKeyAwaiting)];

		var awaiting = KeyProblems<IAwaitingSignatureSource>(types, s => s.ModuleKey);
		var recent = KeyProblems<IRecentActivitySource>(types, s => s.ModuleKey);

		Assert.Equal(2, awaiting.Count);
		Assert.Contains(awaiting, p => p.Contains(nameof(SecondScorecardAwaiting)) && p.Contains("both"));
		Assert.Contains(awaiting, p => p.Contains(nameof(StatefulKeyAwaiting)) && p.Contains("not in DashboardModuleCatalog"));
		Assert.Equal([$"{nameof(MisKeyedRecent)}: IRecentActivitySource.ModuleKey 'scorecards' is not in DashboardModuleCatalog."], recent);
	}

	[Fact]
	public void Key_check_passes_distinct_catalog_keys()
	{
		Assert.Empty(KeyProblems<IAwaitingSignatureSource>([typeof(ScorecardAwaiting)], s => s.ModuleKey));
	}
}
