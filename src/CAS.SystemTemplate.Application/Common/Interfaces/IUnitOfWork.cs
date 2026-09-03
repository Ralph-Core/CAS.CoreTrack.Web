namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IUnitOfWork
{
	/// <summary>A repository for any entity, with no per-entity class to write.</summary>
	IGenericRepository<T> Repository<T>() where T : class;

	/// <summary>Typed only where an entity needs queries the generic surface cannot express.</summary>
	IUserAccessRepository UserAccess { get; }

	Task<int> SaveChangesAsync(CancellationToken ct = default);

	/// <summary>Runs the action inside a retriable transaction and saves once at the end.</summary>
	Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken ct = default);
}
