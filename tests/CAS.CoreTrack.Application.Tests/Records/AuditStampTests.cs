using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using CAS.CoreTrack.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Records;

public class AuditStampTests
{
	private static readonly DateTime Now = new(2026, 11, 20, 9, 30, 0);

	// Login 7 is HRIS employee 70: different numbers, so every assertion shows which one was stored.
	private const int Login = 7, Employee = 70;

	/// <summary>A context whose caller is <paramref name="userId"/> (null = nobody signed in, unless
	/// <paramref name="authenticated"/>) and resolves to <paramref name="employeeId"/> (null = not an
	/// HRIS employee). Contexts given the same <paramref name="store"/> share one database.</summary>
	private static CurrentApplicationDbContext CreateContext(int? userId, int? employeeId = Employee,
		bool authenticated = false, (InMemoryDatabaseRoot Root, string Name)? store = null)
	{
		var user = Substitute.For<ICurrentUser>();
		user.UserId.Returns(userId);
		user.IsAuthenticated.Returns(authenticated || userId is not null);
		user.GetEmployeeIdAsync(Arg.Any<CancellationToken>())
			.Returns(_ => ValueTask.FromResult(userId is null ? null : employeeId));
		var clock = Substitute.For<IDateTimeProvider>();
		clock.Now.Returns(Now);

		var (root, name) = store ?? (new InMemoryDatabaseRoot(), Guid.NewGuid().ToString());
		var options = new DbContextOptionsBuilder<CurrentApplicationDbContext>()
			.UseInMemoryDatabase(name, root)
			.AddInterceptors(new AuditableEntityInterceptor(user, clock))
			.Options;
		return new CurrentApplicationDbContext(options);
	}

	[Fact]
	public async Task Added_RosterTeam_with_no_signed_in_user_is_refused_before_SQL_runs()
	{
		await using var db = CreateContext(userId: null);
		db.RosterTeams.Add(new RosterTeam { TeamName = "Alpha" });

		var ex = await Assert.ThrowsAsync<ConflictException>(() => db.SaveChangesAsync());
		Assert.Contains("RosterTeam", ex.Message);
		Assert.Contains("CreatedBy", ex.Message);
	}

	[Fact]
	public async Task Added_EmployeeRoster_with_no_signed_in_user_is_refused()
	{
		await using var db = CreateContext(userId: null);
		db.EmployeeRosters.Add(new EmployeeRoster { EmployeeId = 1, EmployeeName = "A", TeamId = 1 });

		await Assert.ThrowsAsync<ConflictException>(() => db.SaveChangesAsync());
	}

	[Fact]
	public async Task ADR0010_Added_RosterTeam_is_stamped_with_the_callers_EmployeeId_not_the_login_id()
	{
		await using var db = CreateContext(userId: Login);
		var team = new RosterTeam { TeamName = "Alpha" };
		db.RosterTeams.Add(team);

		await db.SaveChangesAsync();

		Assert.Equal(Employee, team.CreatedBy);
		Assert.Equal(Now, team.CreatedAt);
		Assert.Null(team.UpdatedBy);
		Assert.Null(team.UpdatedAt);
	}

	[Fact]
	public async Task ADR0010_A_signed_in_login_that_is_not_an_HRIS_employee_cannot_save()
	{
		await using var db = CreateContext(userId: Login, employeeId: null);
		db.UserAccessTypes.Add(new UserAccessType { AccessTypeCode = "X", AccessTypeName = "X" });

		var ex = await Assert.ThrowsAsync<ForbiddenException>(() => db.SaveChangesAsync());
		Assert.Contains("HRIS employee", ex.Message);
		Assert.Empty(db.UserAccessTypes.AsNoTracking());
	}

	[Fact]
	public async Task ADR0010_A_non_employee_cannot_change_or_delete_a_row_that_has_no_UpdatedBy()
	{
		// app.UserAccessTypeMenus has no UpdatedBy, so nothing needs stamping: the refusal must still run.
		var store = (new InMemoryDatabaseRoot(), "menus");
		await using (var seed = CreateContext(userId: null, store: store))
		{
			seed.UserAccessTypeMenus.Add(new UserAccessTypeMenu
				{ UserAccessTypeMenuId = 1, UserAccessTypeId = 1, MenuId = 1, IsActive = true, CreatedAt = Now });
			await seed.SaveChangesAsync();
		}

		await using (var db = CreateContext(userId: Login, employeeId: null, store: store))
		{
			var grant = await db.UserAccessTypeMenus.SingleAsync();
			grant.IsActive = false;
			await Assert.ThrowsAsync<ForbiddenException>(() => db.SaveChangesAsync());
		}

		await using (var db = CreateContext(userId: Login, employeeId: null, store: store))
		{
			db.UserAccessTypeMenus.Remove(await db.UserAccessTypeMenus.SingleAsync());
			await Assert.ThrowsAsync<ForbiddenException>(() => db.SaveChangesAsync());
		}

		await using var check = CreateContext(userId: null, store: store);
		Assert.True((await check.UserAccessTypeMenus.SingleAsync()).IsActive);
	}

	[Fact]
	public async Task ADR0010_Signed_in_without_a_usable_login_id_is_refused_not_treated_as_a_background_job()
	{
		await using var db = CreateContext(userId: null, authenticated: true);
		db.UserAccessTypes.Add(new UserAccessType { AccessTypeCode = "X", AccessTypeName = "X" });

		await Assert.ThrowsAsync<ForbiddenException>(() => db.SaveChangesAsync());
	}

	[Fact]
	public async Task An_added_row_never_carries_an_updated_stamp()
	{
		await using var db = CreateContext(userId: Login);
		var team = new RosterTeam { TeamName = "Alpha", UpdatedBy = 5, UpdatedAt = new DateTime(2030, 1, 1) };
		db.RosterTeams.Add(team);

		await db.SaveChangesAsync();

		Assert.Null(team.UpdatedBy);
		Assert.Null(team.UpdatedAt);
	}

	[Fact]
	public async Task ADR0010_A_table_that_is_not_IAuditableRecord_gets_the_EmployeeId_in_CreatedBy()
	{
		// app.UserAccessTypeMenus has CreatedBy/CreatedAt only; its service stamps CreatedAt.
		await using var db = CreateContext(userId: Login);
		var grant = new UserAccessTypeMenu { UserAccessTypeId = 1, MenuId = 1, IsActive = true, CreatedAt = Now };
		db.UserAccessTypeMenus.Add(grant);

		await db.SaveChangesAsync();

		Assert.Equal(Employee, grant.CreatedBy);
	}

	[Fact]
	public void ADR0010_Synchronous_SaveChanges_with_a_signed_in_user_is_refused()
	{
		// Resolving the EmployeeId queries the database; blocking on it deadlocks the retry strategy.
		using var db = CreateContext(userId: Login);
		db.RosterTeams.Add(new RosterTeam { TeamName = "Alpha" });

		var ex = Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
		Assert.Contains("SaveChangesAsync", ex.Message);
	}

	[Fact]
	public void Synchronous_SaveChanges_with_nobody_signed_in_stamps_null()
	{
		using var db = CreateContext(userId: null);
		var type = new UserAccessType { AccessTypeCode = "ADMIN", AccessTypeName = "Admin" };
		db.UserAccessTypes.Add(type);

		db.SaveChanges();

		Assert.Null(type.CreatedBy);
		Assert.Equal(Now, type.CreatedAt);
	}

	[Fact]
	public async Task Added_row_with_nullable_CreatedBy_and_no_user_is_saved_with_null()
	{
		await using var db = CreateContext(userId: null);
		var type = new UserAccessType { AccessTypeCode = "ADMIN", AccessTypeName = "Admin" };
		db.UserAccessTypes.Add(type);

		await db.SaveChangesAsync();

		Assert.Null(type.CreatedBy);
		Assert.Equal(Now, type.CreatedAt);
	}

	[Fact]
	public async Task Modified_RosterTeam_is_stamped_with_UpdatedBy_and_UpdatedAt()
	{
		await using var db = CreateContext(userId: Login);
		var team = new RosterTeam { TeamName = "Alpha" };
		db.RosterTeams.Add(team);
		await db.SaveChangesAsync();

		team.TeamName = "Beta";
		await db.SaveChangesAsync();

		Assert.Equal(Employee, team.CreatedBy);
		Assert.Equal(Employee, team.UpdatedBy);
		Assert.Equal(Now, team.UpdatedAt);
	}
}

/// <summary>
/// Security audit L6: "own" (BR-SIG-002) compares CreatedBy with the caller, so CreatedBy and
/// CreatedAt must never change after insert. <c>Repository.Update(entity)</c> marks every property
/// modified, so the interceptor must take them back out. Real SQLite through the production unit of work.
/// </summary>
public sealed class AuditStampImmutabilityTests : IDisposable
{
	private const int Caller = 900;          // login id
	private const int CallerEmployee = 60;   // what UpdatedBy holds (ADR 0010)
	private readonly CAS.CoreTrack.Application.Tests.Access.AppSchemaDb _db = new();

	public AuditStampImmutabilityTests()
	{
		_db.EmployeeLogin(Caller, CallerEmployee);
		_db.Exec("INSERT INTO app.UserAccessTypes (UserAccessTypeId, AccessTypeCode, AccessTypeName, DisplayOrder, IsActive, CreatedBy, CreatedAt) " +
			"VALUES (3, 'TEAM_LEAD', 'Team Lead', 7, 1, 5, '2020-01-01 08:00:00')");
		_db.Exec("INSERT INTO app.SystemMenus (MenuId, MenuName, MenuPath, IsActive) VALUES (1, 'Home', '/home', 1)");
		_db.Exec("INSERT INTO app.UserAccessTypeMenus (UserAccessTypeMenuId, UserAccessTypeId, MenuId, IsActive, CreatedBy, CreatedAt) " +
			"VALUES (1, 3, 1, 1, 5, '2020-01-01 08:00:00')");
	}

	public void Dispose() => _db.Dispose();

	private static Microsoft.Extensions.DependencyInjection.AsyncServiceScope Scope(CAS.CoreTrack.Application.Tests.Access.AppSchemaDb db) =>
		db.Request(Caller, "PUT");

	[Fact]
	public async Task BR_SIG_002_CreatedByAndCreatedAt_ChangedOnADetachedEntity_AreNotPersistedByUpdate()
	{
		await using (var request = Scope(_db))
		{
			var uow = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IUnitOfWork>(request.ServiceProvider);
			var repo = uow.Repository<UserAccessType>();
			var type = (await repo.FindAsync(t => t.UserAccessTypeId == 3)).Single(); // untracked
			type.CreatedBy = 999;
			type.CreatedAt = new DateTime(2030, 1, 1);
			type.AccessTypeName = "Team Lead II";
			repo.Update(type);
			await uow.SaveChangesAsync();
		}

		Assert.Equal(5, _db.Scalar("SELECT CreatedBy FROM app.UserAccessTypes WHERE UserAccessTypeId = 3"));
		Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM app.UserAccessTypes WHERE UserAccessTypeId = 3 AND CreatedAt LIKE '2020-01-01 08:00:00%'"));
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM app.UserAccessTypes WHERE UserAccessTypeId = 3 AND AccessTypeName = 'Team Lead II' AND UpdatedBy = {CallerEmployee}"));
	}

	[Fact]
	public async Task BR_SIG_002_CreatedBy_ChangedOnATrackedEntity_IsNotPersisted()
	{
		await using (var request = Scope(_db))
		{
			var uow = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IUnitOfWork>(request.ServiceProvider);
			var type = (await uow.Repository<UserAccessType>().GetByIdAsync(3))!;
			type.CreatedBy = 999;
			type.DisplayOrder = 8;
			await uow.SaveChangesAsync();
		}

		Assert.Equal(5, _db.Scalar("SELECT CreatedBy FROM app.UserAccessTypes WHERE UserAccessTypeId = 3"));
		Assert.Equal(8, _db.Scalar("SELECT DisplayOrder FROM app.UserAccessTypes WHERE UserAccessTypeId = 3"));
	}

	[Fact]
	public async Task BR_SIG_002_CreatedBy_OfANonAuditableTable_IsNotPersistedByUpdate()
	{
		// app.UserAccessTypeMenus has CreatedBy/CreatedAt but no UpdatedBy, so it is not an IAuditableRecord.
		await using (var request = Scope(_db))
		{
			var uow = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IUnitOfWork>(request.ServiceProvider);
			var repo = uow.Repository<UserAccessTypeMenu>();
			var grant = (await repo.FindAsync(g => g.UserAccessTypeMenuId == 1)).Single();
			grant.CreatedBy = 999;
			grant.CreatedAt = new DateTime(2030, 1, 1);
			grant.IsActive = false;
			repo.Update(grant);
			await uow.SaveChangesAsync();
		}

		Assert.Equal(5, _db.Scalar("SELECT CreatedBy FROM app.UserAccessTypeMenus WHERE UserAccessTypeMenuId = 1"));
		Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM app.UserAccessTypeMenus WHERE UserAccessTypeMenuId = 1 AND CreatedAt LIKE '2020-01-01 08:00:00%'"));
		Assert.Equal(0, _db.Scalar("SELECT IsActive FROM app.UserAccessTypeMenus WHERE UserAccessTypeMenuId = 1"));
	}
}
