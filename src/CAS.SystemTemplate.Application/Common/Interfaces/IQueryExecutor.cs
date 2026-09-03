namespace CAS.SystemTemplate.Application.Common.Interfaces;

/// <summary>Async materialisation of an IQueryable. Exists so Application can compose
/// queries without referencing Entity Framework.</summary>
public interface IQueryExecutor
{
	Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default);
	Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default);
	Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default);
}
