using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using CAS.CoreTrack.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Infrastructure.Persistence.UnitOfWork;

public sealed class UnitOfWork(CurrentApplicationDbContext db, IUserAccessRepository userAccess)
	: IUnitOfWork
{
	/// <summary>The 409 for a save that lost a race on a concurrency token (e.g. scr.Scorecards.Status).</summary>
	public const string ConcurrencyMessage =
		"This record was changed by someone else at the same time, so your change was not saved. Reload it and try again.";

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

	public async Task<int> SaveChangesAsync(CancellationToken ct = default)
	{
		try
		{
			return await db.SaveChangesAsync(ct);
		}
		catch (DbUpdateConcurrencyException ex)
		{
			// Application never sees EF (CONVENTIONS): a lost race on a visible record is a conflict with
			// its current state, the same 409 as any other refused action on it (ADR 0006). The whole save,
			// in EF's transaction, is rolled back.
			throw new ConflictException(ConcurrencyMessage, ex);
		}
	}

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
			await SaveChangesAsync(token);
			await transaction.CommitAsync(token);
		}, ct);
	}
}
