using System.Linq.Expressions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Repositories;

public class GenericRepository<T>(DbContext context) : IGenericRepository<T> where T : class
{
	private readonly DbSet<T> _dbSet = context.Set<T>();

	public async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
		await _dbSet.FindAsync([id], ct);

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
