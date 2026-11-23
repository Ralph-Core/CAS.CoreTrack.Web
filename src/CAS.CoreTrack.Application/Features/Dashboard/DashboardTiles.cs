namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>
/// The Home summary tile keys (open question (j), decided 2026-11-24; BR-ACC-009). An
/// <see cref="IHomeTileSource"/> reports one of these as its <c>TileKey</c>; the client receives the
/// same strings in <see cref="HomeTileDto.Key"/>.
/// </summary>
public static class DashboardTileKeys
{
	/// <summary>Computed by <see cref="HomeService"/> from the awaiting sources (BR-ACC-007); no tile source may claim it.</summary>
	public const string Awaiting = "awaiting";

	/// <summary>PIPs in the caller's scope that are not Completed (Plan 05).</summary>
	public const string OpenPips = "open-pips";

	/// <summary>OVRs in the caller's scope dated within the last 30 days (Plan 07).</summary>
	public const string Violations30Days = "violations-30-days";

	/// <summary>Policy acknowledgement, provisional (open question (m), Plan 06).</summary>
	public const string PolicyAcknowledgement = "policy-acknowledgement";
}

/// <summary>How the client formats <see cref="HomeTileDto.Value"/>.</summary>
public static class DashboardTileUnits
{
	/// <summary>A whole number of records.</summary>
	public const string Count = "count";

	/// <summary>0–100; the client appends "%".</summary>
	public const string Percent = "percent";
}

/// <summary>One Home summary tile before its figure: key, display label and unit.</summary>
public sealed record DashboardTile(string Key, string Label, string Unit);

/// <summary>The four Home summary tiles, in prototype screenshot order (left to right).</summary>
public static class DashboardTileCatalog
{
	public static readonly IReadOnlyList<DashboardTile> All =
	[
		new(DashboardTileKeys.Awaiting, "Awaiting your signature", DashboardTileUnits.Count),
		new(DashboardTileKeys.OpenPips, "Open PIPs", DashboardTileUnits.Count),
		new(DashboardTileKeys.Violations30Days, "Violations, 30 days", DashboardTileUnits.Count),
		new(DashboardTileKeys.PolicyAcknowledgement, "Policy acknowledgement", DashboardTileUnits.Percent)
	];

	/// <summary>
	/// The keys an <see cref="IHomeTileSource"/> may report: every catalog key except
	/// <see cref="DashboardTileKeys.Awaiting"/>, which <see cref="HomeService"/> computes itself.
	/// </summary>
	public static readonly IReadOnlySet<string> SourceKeys = All
		.Select(t => t.Key)
		.Where(k => k != DashboardTileKeys.Awaiting)
		.ToHashSet(StringComparer.Ordinal);
}
