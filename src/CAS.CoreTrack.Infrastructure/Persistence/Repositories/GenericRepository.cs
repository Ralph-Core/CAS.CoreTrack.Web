using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Infrastructure.Persistence.Repositories;

public class GenericRepository<T>(DbContext context) : IGenericRepository<T> where T : class
{
	private readonly DbSet<T> _dbSet = context.Set<T>();

	public async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
		await _dbSet.FindAsync([id], ct);

	public async Task<T?> GetTrackedAsync(Expression<Func<T, bool>> where, CancellationToken ct,
		params Expression<Func<T, object>>[] includes)
	{
		IQueryable<T> query = _dbSet;
		foreach (var include in includes)
			query = query.Include(include);
		return await query.FirstOrDefaultAsync(where, ct);
	}

	public async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) =>
		await _dbSet.AsNoTracking().ToListAsync(ct);

	public async Task<IReadOnlyList<T>> FindAsync(
		Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
		await _dbSet.AsNoTracking().Where(predicate).ToListAsync(ct);

	public Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
		_dbSet.AsNoTracking().AnyAsync(predicate, ct);

	public IQueryable<T> Query() => _dbSet.AsNoTracking();

	public async Task AddAsync(T entity, CancellationToken ct = default) =>
		await _dbSet.AddAsync(entity, ct);

	public void Update(T entity) => _dbSet.Update(entity);

	public void Remove(T entity) => _dbSet.Remove(entity);
}
