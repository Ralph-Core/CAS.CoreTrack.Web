using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>
/// Portal Home. Owns no data and no rule: BR-ACC-007 lives in <see cref="AwaitingSignatureSource{T}"/>,
/// BR-ACC-008's scoping in <see cref="RecentActivitySource{T}"/>. This only lays the module sources
/// over <see cref="DashboardModuleCatalog"/> and merges their rows.
/// </summary>
public sealed class HomeService(
	ICurrentUser currentUser,
	IEmployeeDirectory directory,
	IEnumerable<IAwaitingSignatureSource> awaitingSources,
	IEnumerable<IRecentActivitySource> recentSources) : IHomeService
{
	/// <summary>BR-ACC-008: Recent activity lists at most 8 items.</summary>
	public const int RecentLimit = 8;

	// Provisional tile labels (open question (j) in docs/BUSINESS-RULES.md).
	public const string AwaitingTile = "Awaiting your signature";
	public const string ModulesWaitingTile = "Modules with items waiting";
	public const string RecentTile = "Recent updates";

	public async Task<ApiResponse<HomeDto>> GetHomeAsync(CancellationToken ct = default)
	{
		var awaiting = ByModule(awaitingSources, s => s.ModuleKey, nameof(IAwaitingSignatureSource));
		var recent = ByModule(recentSources, s => s.ModuleKey, nameof(IRecentActivitySource));

		// Sequential on purpose: every source shares the request's DbContext, which is not thread-safe.
		var modules = new List<HomeModuleDto>(DashboardModuleCatalog.All.Count);
		foreach (var module in DashboardModuleCatalog.All)
		{
			// No source = module not built yet: null ("—"), never 0 (review focus 3).
			int? count = awaiting.TryGetValue(module.Key, out var source) ? await source.CountAsync(ct) : null;
			modules.Add(new HomeModuleDto { Key = module.Key, Title = module.Title, AwaitingCount = count, Route = module.Route });
		}

		var items = new List<(int Order, RecentActivityDto Item)>();
		for (var order = 0; order < DashboardModuleCatalog.All.Count; order++)
		{
			var module = DashboardModuleCatalog.All[order];
			if (!recent.TryGetValue(module.Key, out var source))
				continue;

			// Each module's rows are already scoped and limited by its source (BR-ACC-008); the
			// overall 8 newest are always among the per-module 8 newest.
			foreach (var row in await source.GetRecentAsync(RecentLimit, ct))
				items.Add((order, new RecentActivityDto
				{
					Module = module.Key, ModuleTitle = module.Title, RecordId = row.RecordId,
					SubjectName = row.SubjectName, Action = row.Action, At = row.At
				}));
		}

		var merged = items
			.OrderByDescending(i => i.Item.At).ThenBy(i => i.Order).ThenByDescending(i => i.Item.RecordId)
			.Take(RecentLimit)
			.Select(i => i.Item)
			.ToList();

		var awaitingTotal = modules.Sum(m => m.AwaitingCount ?? 0);
		var anyAwaiting = awaiting.Count > 0;

		return ApiResponses.Ok(new HomeDto
		{
			FirstName = await FirstNameAsync(ct),
			AwaitingTotal = awaitingTotal,
			Tiles =
			[
				new HomeTileDto { Label = AwaitingTile, Value = anyAwaiting ? awaitingTotal : null },
				new HomeTileDto { Label = ModulesWaitingTile, Value = anyAwaiting ? modules.Count(m => m.AwaitingCount > 0) : null },
				new HomeTileDto { Label = RecentTile, Value = recent.Count > 0 ? merged.Count : null }
			],
			Modules = modules,
			Recent = merged
		});
	}

	/// <summary>Empty for a non-employee login or an employee the directory cannot find; the client greets without a name.</summary>
	private async Task<string> FirstNameAsync(CancellationToken ct)
	{
		var employeeId = await currentUser.GetEmployeeIdAsync(ct);
		if (employeeId is not { } id)
			return string.Empty;

		return (await directory.GetAsync(id, ct))?.FirstName ?? string.Empty;
	}

	/// <summary>
	/// Fails fast on a programming error: two sources for one module would double-count or hide
	/// one of them, and a key outside the catalog would never be shown. Either way the employee
	/// would see a silently wrong "awaiting" number, which is worse than a loud 500 on the first
	/// Home load in development.
	/// </summary>
	private static Dictionary<string, TSource> ByModule<TSource>(
		IEnumerable<TSource> sources, Func<TSource, string> keyOf, string contract) where TSource : notnull
	{
		var byKey = new Dictionary<string, TSource>(StringComparer.Ordinal);
		foreach (var source in sources)
		{
			var key = keyOf(source);
			if (DashboardModuleCatalog.All.All(m => m.Key != key))
				throw new InvalidOperationException(
					$"{source.GetType().Name} reports {contract}.ModuleKey '{key}', which is not in DashboardModuleCatalog. Use a DashboardModuleKeys constant.");
			if (!byKey.TryAdd(key, source))
				throw new InvalidOperationException(
					$"{byKey[key].GetType().Name} and {source.GetType().Name} both register {contract} for module '{key}'. Each module registers one.");
		}

		return byKey;
	}
}
