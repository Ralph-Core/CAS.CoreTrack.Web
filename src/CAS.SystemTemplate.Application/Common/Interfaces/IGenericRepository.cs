using System.Linq.Expressions;

namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IGenericRepository<T> where T : class
{
	/// <summary>Tracked lookup by primary key.</summary>
	Task<T?> GetByIdAsync(int id, CancellationToken ct = default);

	Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);
	Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
	Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

	/// <summary>Untracked composable query. Materialise it with IQueryExecutor.</summary>
	IQueryable<T> Query();

	Task AddAsync(T entity, CancellationToken ct = default);
	void Update(T entity);
	void Remove(T entity);
}
