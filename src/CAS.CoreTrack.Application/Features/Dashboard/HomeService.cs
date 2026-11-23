using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>
/// Portal Home. Owns no data: BR-ACC-007 lives in <see cref="AwaitingSignatureSource{T}"/>,
/// BR-ACC-008's scoping in <see cref="RecentActivitySource{T}"/>, and each tile's scoping in its
/// <see cref="IHomeTileSource"/> (BR-ACC-009). This lays the module sources over
/// <see cref="DashboardModuleCatalog"/> and <see cref="DashboardTileCatalog"/>, merges their rows,
/// and decides BR-ACC-009's audience: agent-only callers get no tiles and no Recent activity.
/// </summary>
public sealed class HomeService(
	ICurrentUser currentUser,
	IEmployeeDirectory directory,
	IEnumerable<IAwaitingSignatureSource> awaitingSources,
	IEnumerable<IRecentActivitySource> recentSources,
	IEnumerable<IHomeTileSource> tileSources) : IHomeService
{
	/// <summary>BR-ACC-008: Recent activity lists at most 8 items.</summary>
	public const int RecentLimit = 8;

	private static readonly IReadOnlySet<string> ModuleKeys =
		DashboardModuleCatalog.All.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);

	public async Task<ApiResponse<HomeDto>> GetHomeAsync(CancellationToken ct = default)
	{
		// Validated on every load, agent or not, so a mis-keyed source fails loudly for whoever opens Home first.
		var awaiting = ByKey(awaitingSources, s => s.ModuleKey, ModuleKeys,
			$"{nameof(IAwaitingSignatureSource)}.ModuleKey", nameof(DashboardModuleCatalog),
			$"Use a {nameof(DashboardModuleKeys)} constant.", "module");
		var recent = ByKey(recentSources, s => s.ModuleKey, ModuleKeys,
			$"{nameof(IRecentActivitySource)}.ModuleKey", nameof(DashboardModuleCatalog),
			$"Use a {nameof(DashboardModuleKeys)} constant.", "module");
		var tiles = ByKey(tileSources, s => s.TileKey, DashboardTileCatalog.SourceKeys,
			$"{nameof(IHomeTileSource)}.TileKey", $"{nameof(DashboardTileCatalog)}.{nameof(DashboardTileCatalog.SourceKeys)}",
			$"Use a {nameof(DashboardTileKeys)} constant other than {nameof(DashboardTileKeys.Awaiting)}, which HomeService computes.", "tile");

		// Sequential on purpose: every source shares the request's DbContext, which is not thread-safe.
		var modules = new List<HomeModuleDto>(DashboardModuleCatalog.All.Count);
		foreach (var module in DashboardModuleCatalog.All)
		{
			// No source = module not built yet: null ("—"), never 0 (review focus 3).
			int? count = awaiting.TryGetValue(module.Key, out var source) ? await source.CountAsync(ct) : null;
			modules.Add(new HomeModuleDto
			{
				Key = module.Key, Title = module.Title, RecordsTitle = module.RecordsTitle,
				AwaitingCount = count, Route = module.Route
			});
		}

		var awaitingTotal = modules.Sum(m => m.AwaitingCount ?? 0);

		// BR-ACC-009: an agent-only caller (a real agent, or an Admin previewing as Agent) gets no
		// team-level figures. Their tile and recent sources are not even called, so nothing is
		// computed that could leak; their own module rows and awaiting counts (BR-ACC-007) stay.
		var agentOnly = await IsAgentOnlyAsync(ct);

		return ApiResponses.Ok(new HomeDto
		{
			FirstName = await FirstNameAsync(ct),
			AwaitingTotal = awaitingTotal,
			Tiles = agentOnly ? [] : await TilesAsync(awaiting.Count > 0, awaitingTotal, modules, tiles, ct),
			Modules = modules,
			Recent = agentOnly ? [] : await RecentAsync(recent, ct)
		});
	}

	/// <summary>
	/// BR-ACC-009: true when every effective access type code is AGENT. Effective codes already
	/// reflect an honoured Admin role preview, so "Preview as Agent" is agent-only too. HR_PERSONNEL
	/// alone is NOT agent-only (open question (l): HR sees the tiles). A caller with no code at all
	/// fails closed: <c>All</c> over an empty list is true, so they are treated as agent-only and
	/// see no team figures.
	/// </summary>
	private async Task<bool> IsAgentOnlyAsync(CancellationToken ct)
	{
		var codes = await currentUser.GetAccessTypeCodesAsync(ct);
		return codes.All(code => string.Equals(code, AccessTypeCodes.Agent, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// The four tiles in catalog order. "Awaiting your signature" is the BR-ACC-007 total (not
	/// scope-filtered: it is the caller's own records); the others come from their sources, which
	/// scope every figure (BR-ACC-009, see <see cref="IHomeTileSource"/>). No source = null value
	/// and hint ("—", never 0 or 0%: review focus 2).
	/// </summary>
	private static async Task<IReadOnlyList<HomeTileDto>> TilesAsync(
		bool anyAwaitingSource, int awaitingTotal, IReadOnlyList<HomeModuleDto> modules,
		IReadOnlyDictionary<string, IHomeTileSource> sources, CancellationToken ct)
	{
		var result = new List<HomeTileDto>(DashboardTileCatalog.All.Count);
		foreach (var tile in DashboardTileCatalog.All)
		{
			int? value = null;
			string? hint = null;

			if (tile.Key == DashboardTileKeys.Awaiting)
			{
				if (anyAwaitingSource)
				{
					value = awaitingTotal;
					hint = AcrossModulesHint(modules.Count(m => m.AwaitingCount > 0));
				}
			}
			else if (sources.TryGetValue(tile.Key, out var source))
			{
				// Sequential: tile sources share the request's DbContext.
				var figure = await source.GetAsync(ct);
				value = figure.Value;
				hint = figure.Hint;
			}

			result.Add(new HomeTileDto { Key = tile.Key, Label = tile.Label, Value = value, Unit = tile.Unit, Hint = hint });
		}

		return result;
	}

	/// <summary>"Across 2 modules" / "Across 1 module"; null when nothing is waiting anywhere.</summary>
	private static string? AcrossModulesHint(int modulesWithItems) => modulesWithItems switch
	{
		0 => null,
		1 => "Across 1 module",
		_ => $"Across {modulesWithItems} modules"
	};

	/// <summary>BR-ACC-008: the caller's 8 newest in-scope items across modules.</summary>
	private static async Task<IReadOnlyList<RecentActivityDto>> RecentAsync(
		IReadOnlyDictionary<string, IRecentActivitySource> recent, CancellationToken ct)
	{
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

		return items
			.OrderByDescending(i => i.Item.At).ThenBy(i => i.Order).ThenByDescending(i => i.Item.RecordId)
			.Take(RecentLimit)
			.Select(i => i.Item)
			.ToList();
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
	/// Fails fast on a programming error: two sources for one module or tile would double-count or
	/// hide one of them, and a key outside the catalog would never be shown. Either way the employee
	/// would see a silently wrong number, which is worse than a loud 500 on the first Home load in
	/// development. <c>DashboardSourceKeyTests</c> catches the same mistakes in CI.
	/// </summary>
	private static Dictionary<string, TSource> ByKey<TSource>(
		IEnumerable<TSource> sources, Func<TSource, string> keyOf, IReadOnlySet<string> validKeys,
		string keyName, string catalog, string fix, string owner) where TSource : notnull
	{
		var byKey = new Dictionary<string, TSource>(StringComparer.Ordinal);
		foreach (var source in sources)
		{
			var key = keyOf(source);
			if (key is null || !validKeys.Contains(key))
				throw new InvalidOperationException(
					$"{source.GetType().Name} reports {keyName} '{key}', which is not in {catalog}. {fix}");
			if (!byKey.TryAdd(key, source))
				throw new InvalidOperationException(
					$"{byKey[key].GetType().Name} and {source.GetType().Name} both register {keyName} '{key}'. Each {owner} registers one source.");
		}

		return byKey;
	}
}
