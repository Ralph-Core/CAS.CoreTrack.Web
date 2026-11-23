using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>One recent record as a module projects it. Home adds the module key and title.</summary>
public sealed record RecentActivityRow
{
	public int RecordId { get; init; }
	public string SubjectName { get; init; } = string.Empty;

	/// <summary>What happened, e.g. "Created", "Signed".</summary>
	public string Action { get; init; } = string.Empty;

	/// <summary>Manila time (ADR 0009). Must be the same value the source orders by.</summary>
	public DateTime At { get; init; }
}

/// <summary>
/// A module's Recent activity rows (BR-ACC-008). One per module; found by the assembly scan
/// (<see cref="DashboardSourceRegistration"/>). Subclass <see cref="RecentActivitySource{T}"/>
/// rather than implementing this directly: the base is where the record scope is applied.
/// </summary>
public interface IRecentActivitySource
{
	/// <summary>One of <see cref="DashboardModuleKeys"/>.</summary>
	string ModuleKey { get; }

	/// <summary>The caller's <paramref name="take"/> most recent in-scope rows, newest first.</summary>
	Task<IReadOnlyList<RecentActivityRow>> GetRecentAsync(int take, CancellationToken ct = default);
}

/// <summary>
/// BR-ACC-008 for one module: the module's query passes through <see cref="IRecordScope.ApplyAsync{T}"/>
/// under the module's <see cref="ScopePolicy"/> BEFORE it is ordered and limited, so no
/// out-of-scope record is ever listed and hidden rows never take one of the slots.
/// </summary>
/// <typeparam name="T">The module's entity (or projection) the query is over.</typeparam>
public abstract class RecentActivitySource<T>(IRecordScope scope, IQueryExecutor executor) : IRecentActivitySource
{
	public abstract string ModuleKey { get; }

	/// <summary>The module's policy from <see cref="ScopePolicies"/>.</summary>
	protected abstract ScopePolicy Policy { get; }

	/// <summary>The module's AVAILABLE records (ADR 0002: <c>!IsDeleted</c>).</summary>
	protected abstract IQueryable<T> Query();

	/// <summary>The mapped column holding the subject's HRIS EmployeeId.</summary>
	protected abstract Expression<Func<T, int>> SubjectEmployeeId { get; }

	/// <summary>When the activity happened; the rows are ordered by it, newest first.</summary>
	protected abstract Expression<Func<T, DateTime>> At { get; }

	/// <summary>Translatable projection to the row; its <see cref="RecentActivityRow.At"/> is the same value as <see cref="At"/>.</summary>
	protected abstract Expression<Func<T, RecentActivityRow>> Project { get; }

	public async Task<IReadOnlyList<RecentActivityRow>> GetRecentAsync(int take, CancellationToken ct = default)
	{
		if (take <= 0)
			return [];

		// BR-ACC-008: scope first (ADR 0006), then order and limit, so hidden rows take no slot.
		var scoped = await scope.ApplyAsync(Query(), Policy, SubjectEmployeeId, ct);
		return await executor.ToListAsync(scoped.OrderByDescending(At).Take(take).Select(Project), ct);
	}
}
