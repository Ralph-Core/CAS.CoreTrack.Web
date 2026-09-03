using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence;

public sealed class QueryExecutor : IQueryExecutor
{
	public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default) =>
		query.ToListAsync(ct);

	public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default) =>
		query.CountAsync(ct);

	public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default) =>
		query.FirstOrDefaultAsync(ct);
}
