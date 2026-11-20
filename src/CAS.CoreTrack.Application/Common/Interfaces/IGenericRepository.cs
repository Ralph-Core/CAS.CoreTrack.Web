using System.Linq.Expressions;

namespace CAS.CoreTrack.Application.Common.Interfaces;

public interface IGenericRepository<T> where T : class
{
	/// <summary>Tracked lookup by primary key. Navigations are NOT loaded (no lazy loading).</summary>
	Task<T?> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// Tracked load of the first row matching <paramref name="where"/>, with each navigation in
	/// <paramref name="includes"/> loaded (EF <c>Include</c>, applied in Infrastructure so Application stays
	/// EF-free). Use it when the service changes the entity together with its children: a signed record
	/// is loaded as <c>GetTrackedAsync(r =&gt; r.Id == id, ct, r =&gt; r.Signatures)</c> before
	/// <c>IRecordLifecycle</c> sees it. Null when nothing matches.
	/// </summary>
	Task<T?> GetTrackedAsync(Expression<Func<T, bool>> where, CancellationToken ct,
		params Expression<Func<T, object>>[] includes);

	Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);
	Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
	Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

	/// <summary>Untracked composable query. Materialise it with IQueryExecutor.</summary>
	IQueryable<T> Query();

	Task AddAsync(T entity, CancellationToken ct = default);
	void Update(T entity);
	void Remove(T entity);
}
