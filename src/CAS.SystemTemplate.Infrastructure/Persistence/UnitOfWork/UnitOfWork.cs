using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using CAS.SystemTemplate.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.UnitOfWork;

public sealed class UnitOfWork(CurrentApplicationDbContext db, IUserAccessRepository userAccess)
	: IUnitOfWork
{
	private readonly Dictionary<Type, object> _repositories = [];

	public IUserAccessRepository UserAccess { get; } = userAccess;

	public IGenericRepository<T> Repository<T>() where T : class
	{
		if (_repositories.TryGetValue(typeof(T), out var existing))
			return (IGenericRepository<T>)existing;

		var repository = new GenericRepository<T>(db);
		_repositories[typeof(T)] = repository;
		return repository;
	}

	public Task<int> SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

	public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken ct = default)
	{
		// The execution strategy owns the retry loop, so the transaction is opened
		// inside it — reopening on retry is the whole point.
		var strategy = db.Database.CreateExecutionStrategy();

		// The token-taking overload, so a cancelled request actually stops the retry
		// loop instead of running it to completion.
		await strategy.ExecuteAsync(async token =>
		{
			await using var transaction = await db.Database.BeginTransactionAsync(token);
			await action();
			await db.SaveChangesAsync(token);
			await transaction.CommitAsync(token);
		}, ct);
	}
}
