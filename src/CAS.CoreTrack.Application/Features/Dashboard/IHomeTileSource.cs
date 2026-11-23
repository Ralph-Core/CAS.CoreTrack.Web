using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>A tile figure as a module computes it. Home adds the key, label and unit from <see cref="DashboardTileCatalog"/>.</summary>
/// <param name="Value">The figure: a count, or 0–100 for a <see cref="DashboardTileUnits.Percent"/> tile.</param>
/// <param name="Hint">The sub-line under the figure (e.g. "1 waiting on employee signature"), or null for none.</param>
public sealed record HomeTileValue(int Value, string? Hint);

/// <summary>
/// A module's Home summary tile (BR-ACC-009). One per tile; found by the assembly scan
/// (<see cref="DashboardSourceRegistration"/>), so a module plan (05 Open PIPs, 06 Policy
/// acknowledgement, 07 Violations) adds one class and edits nothing else. Until a tile's source is
/// registered, Home sends it with a null value and the client shows "—".
/// <para>Contract every implementation MUST keep (HomeService cannot check it):</para>
/// <list type="bullet">
/// <item>BR-ACC-009 / BR-ACC-005: every figure, the hint's figures included, comes from queries
/// passed through <see cref="IRecordScope.ApplyAsync{T}"/> under the module's
/// <see cref="ScopePolicy"/>, so a tile never counts a record the caller cannot open.</item>
/// <item>ADR 0002: available rows only (<c>!IsDeleted</c>, and <c>IsActive</c> where the table has it).</item>
/// <item>Dates (e.g. "last 30 days") come from <see cref="IDateTimeProvider"/>, never the system clock.</item>
/// <item>A <see cref="DashboardTileUnits.Percent"/> tile returns 0–100 (HomeService clamps anything outside).</item>
/// </list>
/// HomeService calls sources only for Team Lead and above and HR (BR-ACC-009), and one at a time
/// (they share the request's DbContext).
/// </summary>
public interface IHomeTileSource
{
	/// <summary>One of <see cref="DashboardTileKeys"/>, never <see cref="DashboardTileKeys.Awaiting"/>.</summary>
	string TileKey { get; }

	/// <summary>The caller's in-scope figure and hint for this tile.</summary>
	Task<HomeTileValue> GetAsync(CancellationToken ct = default);
}
