using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CAS.CoreTrack.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Guards and stamps every save of the CoreTrack database.
/// <list type="bullet">
/// <item><b>Only HRIS employees write</b> (ADR 0010): when a signed-in caller adds, changes or deletes
/// anything, the caller must resolve to an HRIS EmployeeId, or the save is refused (403) before any row
/// is written. A caller signed in without a usable login id is refused the same way. With nobody signed
/// in (a background job) the save goes ahead and the "who" columns are NULL.</item>
/// <item><b>Who</b> (ADR 0010): that EmployeeId goes into every INT <c>CreatedBy</c> (added rows) and
/// <c>UpdatedBy</c> (modified rows), IAuditableRecord or not (e.g. <c>app.UserAccessTypeMenus</c>).
/// Never the login id.</item>
/// <item><b>When</b> (ADR 0009): <c>CreatedAt</c> / <c>UpdatedAt</c> of IAuditableRecord rows from
/// <see cref="IDateTimeProvider.Now"/> (Manila).</item>
/// <item><b>Immutable</b> (security audit L6): <c>CreatedBy</c> / <c>CreatedAt</c> never change after
/// insert, and an added row never carries an "updated" stamp.</item>
/// </list>
/// </summary>
public sealed class AuditableEntityInterceptor(ICurrentUser currentUser, IDateTimeProvider clock)
	: SaveChangesInterceptor
{
	private const string CreatedBy = nameof(IAuditableRecord.CreatedBy);
	private const string UpdatedBy = nameof(IAuditableRecord.UpdatedBy);
	private static readonly string[] CreationColumns = [CreatedBy, nameof(IAuditableRecord.CreatedAt)];

	/// <summary>A caller is signed in: a login id, or an authenticated principal without one.</summary>
	private bool SignedIn => currentUser.UserId is not null || currentUser.IsAuthenticated;

	public override InterceptionResult<int> SavingChanges(
		DbContextEventData eventData, InterceptionResult<int> result)
	{
		if (eventData.Context is { } context)
		{
			// Checking the caller is an HRIS employee needs a database lookup, and blocking on it
			// deadlocks against the retry-on-failure execution strategy. With nobody signed in there
			// is nothing to check.
			if (SignedIn && HasWrites(context))
				throw new InvalidOperationException(
					"Use SaveChangesAsync: a signed-in caller's save checks their HRIS EmployeeId " +
					"against the database (ADR 0010).");
			Stamp(context, actor: null);
		}

		return base.SavingChanges(eventData, result);
	}

	public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
		DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
	{
		if (eventData.Context is { } context)
			Stamp(context, SignedIn && HasWrites(context) ? await ResolveActorAsync(ct) : null);

		return await base.SavingChangesAsync(eventData, result, ct);
	}

	/// <summary>
	/// The signed-in caller's EmployeeId, or a 403 when there is none - before any row is written.
	/// The lookup runs before the save starts (and is memoised for the request), so it does not
	/// overlap the save on this DbContext.
	/// </summary>
	private async ValueTask<int> ResolveActorAsync(CancellationToken ct)
	{
		var employeeId = currentUser.UserId is null ? null : await currentUser.GetEmployeeIdAsync(ct);
		return employeeId ?? throw new ForbiddenException(
			"Only HRIS employees can change CoreTrack data, and this login is not linked to one.");
	}

	private static bool HasWrites(DbContext context) =>
		context.ChangeTracker.Entries().Any(e =>
			e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);

	/// <summary>An INT "who" column by that name. The super application's string CreatedBy
	/// columns are not ours to stamp.</summary>
	private static bool HasActorColumn(EntityEntry entry, string name) =>
		entry.Metadata.FindProperty(name) is { } property
		&& (property.ClrType == typeof(int?) || property.ClrType == typeof(int));

	private void Stamp(DbContext context, int? actor)
	{
		var now = clock.Now;

		foreach (var entry in context.ChangeTracker.Entries().ToList())
		{
			if (entry.State == EntityState.Added)
			{
				if (HasActorColumn(entry, CreatedBy))
				{
					// A table whose CreatedBy is NOT NULL (RosterTeams, EmployeeRosters) cannot take a
					// null: refuse with a clear error instead of letting SQL Server reject it.
					// "Required" comes from the mapping, not from a hard-coded list of types.
					if (actor is null && !entry.Property(CreatedBy).Metadata.IsNullable)
						throw new ConflictException(
							$"Cannot save {entry.Metadata.ClrType.Name}: its CreatedBy is required " +
							"and no user is signed in.");

					entry.Property(CreatedBy).CurrentValue = actor;
				}

				// A new row has never been updated, whatever a Mapster Adapt carried in.
				if (HasActorColumn(entry, UpdatedBy)) entry.Property(UpdatedBy).CurrentValue = null;
			}

			if (entry.State == EntityState.Modified && HasActorColumn(entry, UpdatedBy))
				entry.Property(UpdatedBy).CurrentValue = actor;

			// When, for IAuditableRecord. Modified only for UpdatedAt: a row that has never been
			// updated keeps a null UpdatedAt, so the DTO's nullable updatedAt tells the two apart.
			if (entry.Entity is IAuditableRecord record)
			{
				if (entry.State == EntityState.Added)
				{
					record.CreatedAt = now;
					record.UpdatedAt = null;
				}
				if (entry.State == EntityState.Modified) record.UpdatedAt = now;
			}

			// Security audit L6: CreatedBy is what "own" (BR-SIG-002) compares, so it and CreatedAt
			// are immutable after insert. Repository.Update(entity) marks EVERY property modified, and
			// a Mapster Adapt or a careless assignment could carry a new value. On every Modified
			// entry that has the columns, the stored value wins: the current value is reset and the
			// column is left out of the UPDATE.
			if (entry.State == EntityState.Modified)
				foreach (var name in CreationColumns)
					if (entry.Metadata.FindProperty(name) is not null)
					{
						var property = entry.Property(name);
						property.CurrentValue = property.OriginalValue;
						property.IsModified = false;
					}
		}
	}
}
