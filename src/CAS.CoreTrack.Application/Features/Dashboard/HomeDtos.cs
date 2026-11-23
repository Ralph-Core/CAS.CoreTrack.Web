namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>GET /api/dashboard/home: everything the Portal Home shows.</summary>
public sealed record HomeDto
{
	/// <summary>The caller's first name from the employee directory; empty for a non-employee login.</summary>
	public string FirstName { get; init; } = string.Empty;

	/// <summary>Documents waiting for the caller's signature: the sum of the registered modules' counts (0 when none is registered).</summary>
	public int AwaitingTotal { get; init; }

	/// <summary>
	/// The four summary tiles in <see cref="DashboardTileCatalog"/> order (open question (j)).
	/// BR-ACC-009: empty unless the caller is Team Lead and above or HR.
	/// </summary>
	public IReadOnlyList<HomeTileDto> Tiles { get; init; } = [];

	/// <summary>The seven module rows, prototype order.</summary>
	public IReadOnlyList<HomeModuleDto> Modules { get; init; } = [];

	/// <summary>BR-ACC-008: at most 8 items, newest first. BR-ACC-009: empty unless the caller is Team Lead and above or HR.</summary>
	public IReadOnlyList<RecentActivityDto> Recent { get; init; } = [];
}

/// <summary>
/// One summary tile. Value null = no module feeds it yet (the client shows "—", never 0 or 0%).
/// </summary>
public sealed record HomeTileDto
{
	/// <summary>One of <see cref="DashboardTileKeys"/>.</summary>
	public string Key { get; init; } = string.Empty;

	public string Label { get; init; } = string.Empty;

	/// <summary>A count, or 0–100 when <see cref="Unit"/> is <c>percent</c>; null = not available yet.</summary>
	public int? Value { get; init; }

	/// <summary><see cref="DashboardTileUnits"/>: <c>count</c> or <c>percent</c>.</summary>
	public string Unit { get; init; } = string.Empty;

	/// <summary>The sub-line under the figure, or null for none.</summary>
	public string? Hint { get; init; }
}

/// <summary>
/// One module row. AwaitingCount null = the module has no source registered yet (not built): the
/// client shows "—" and no link. 0 means nothing is waiting.
/// </summary>
public sealed record HomeModuleDto
{
	public string Key { get; init; } = string.Empty;

	/// <summary>The short module name (e.g. "Coaching"), as Recent activity's ModuleTitle.</summary>
	public string Title { get; init; } = string.Empty;

	/// <summary>The row's heading, the module's "My records" page title (e.g. "Coaching Records").</summary>
	public string RecordsTitle { get; init; } = string.Empty;

	public int? AwaitingCount { get; init; }

	/// <summary>The module's "My records" page (open question (k), option 3).</summary>
	public string Route { get; init; } = string.Empty;
}

/// <summary>One Recent activity item.</summary>
public sealed record RecentActivityDto
{
	/// <summary>The module key (<see cref="DashboardModuleKeys"/>), matching <see cref="HomeModuleDto.Key"/>.</summary>
	public string Module { get; init; } = string.Empty;

	/// <summary>The module's display title, so the client needs no lookup.</summary>
	public string ModuleTitle { get; init; } = string.Empty;

	public int RecordId { get; init; }
	public string SubjectName { get; init; } = string.Empty;

	/// <summary>A past-tense verb the client lower-cases: "created", "signed", "acknowledged", "submitted".</summary>
	public string Action { get; init; } = string.Empty;

	/// <summary>
	/// Who performed <see cref="Action"/> (an HRIS employee name); null when the subject performed
	/// it or the actor is unknown (open question (n)).
	/// </summary>
	public string? ActorName { get; init; }

	/// <summary>Manila time (ADR 0009).</summary>
	public DateTime At { get; init; }
}
