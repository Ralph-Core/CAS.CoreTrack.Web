using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using CAS.CoreTrack.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Records;

public class AuditStampTests
{
	private static readonly DateTime Now = new(2026, 11, 20, 9, 30, 0);

	private static CurrentApplicationDbContext CreateContext(int? userId)
	{
		var user = Substitute.For<ICurrentUser>();
		user.UserId.Returns(userId);
		var clock = Substitute.For<IDateTimeProvider>();
		clock.Now.Returns(Now);

		var options = new DbContextOptionsBuilder<CurrentApplicationDbContext>()
			.UseInMemoryDatabase(Guid.NewGuid().ToString())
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
	public async Task Added_RosterTeam_with_a_user_is_stamped_from_user_and_clock()
	{
		await using var db = CreateContext(userId: 7);
		var team = new RosterTeam { TeamName = "Alpha" };
		db.RosterTeams.Add(team);

		await db.SaveChangesAsync();

		Assert.Equal(7, team.CreatedBy);
		Assert.Equal(Now, team.CreatedAt);
		Assert.Null(team.UpdatedBy);
		Assert.Null(team.UpdatedAt);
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
		await using var db = CreateContext(userId: 7);
		var team = new RosterTeam { TeamName = "Alpha" };
		db.RosterTeams.Add(team);
		await db.SaveChangesAsync();

		team.TeamName = "Beta";
		await db.SaveChangesAsync();

		Assert.Equal(7, team.CreatedBy);
		Assert.Equal(7, team.UpdatedBy);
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
	private const int Caller = 900;
	private readonly CAS.CoreTrack.Application.Tests.Access.AppSchemaDb _db = new();

	public AuditStampImmutabilityTests()
	{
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
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM app.UserAccessTypes WHERE UserAccessTypeId = 3 AND AccessTypeName = 'Team Lead II' AND UpdatedBy = {Caller}"));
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
