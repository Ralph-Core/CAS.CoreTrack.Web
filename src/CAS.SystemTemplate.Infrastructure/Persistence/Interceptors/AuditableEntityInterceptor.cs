using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Interceptors;

public sealed class AuditableEntityInterceptor(ICurrentUser currentUser, IDateTimeProvider clock)
	: SaveChangesInterceptor
{
	public override InterceptionResult<int> SavingChanges(
		DbContextEventData eventData, InterceptionResult<int> result)
	{
		Stamp(eventData.Context);
		return base.SavingChanges(eventData, result);
	}

	public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
		DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
	{
		Stamp(eventData.Context);
		return base.SavingChangesAsync(eventData, result, ct);
	}

	private void Stamp(DbContext? context)
	{
		if (context is null) return;

		var user = currentUser.UserId?.ToString() ?? "system";
		var now = clock.Now;

		foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
		{
			if (entry.State == EntityState.Added)
			{
				entry.Entity.CreatedAt = now;
				entry.Entity.CreatedBy = user;
			}

			// Modified only. A row that has never been updated keeps a null UpdatedAt,
			// so the DTO's nullable updatedAt actually distinguishes the two cases.
			if (entry.State == EntityState.Modified)
			{
				entry.Entity.UpdatedAt = now;
				entry.Entity.UpdatedBy = user;
			}
		}
	}
}
