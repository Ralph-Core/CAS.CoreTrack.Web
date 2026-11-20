using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.UserAccesses;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.CoreTrack.Application.Tests;

public class UserAccessServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly IDataTableBuilder _dataTable = Substitute.For<IDataTableBuilder>();
	private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
	private readonly IGenericRepository<UserAccess> _grants = Substitute.For<IGenericRepository<UserAccess>>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();
	private readonly IGenericRepository<VwCombinedUserInformation> _logins = Substitute.For<IGenericRepository<VwCombinedUserInformation>>();

	private UserAccessService CreateSut(bool realAdmin = true)
	{
		_uow.Repository<UserAccess>().Returns(_grants);
		_uow.Repository<UserAccessType>().Returns(_types);
		_uow.Repository<VwCombinedUserInformation>().Returns(_logins);
		_logins.ExistsAsync(Arg.Any<Expression<Func<VwCombinedUserInformation, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);
		_currentUser.UserId.Returns(7);
		_currentUser.IsRealAdminAsync(Arg.Any<CancellationToken>()).Returns(realAdmin);
		return new UserAccessService(_uow, _executor, _currentUser, _dataTable);
	}

	private void TypeIsActive(bool active = true) =>
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(active);

	[Fact]
	public async Task DeleteAsync_refuses_to_remove_the_callers_own_grant()
	{
		var sut = CreateSut();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { UserAccessId = 1, UserId = 7, UserAccessTypeId = 3, IsActive = true });

		var act = () => sut.DeleteAsync(1);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_to_deactivate_the_callers_own_grant()
	{
		var sut = CreateSut();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { UserAccessId = 1, UserId = 7, UserAccessTypeId = 3, IsActive = true });

		var act = () => sut.UpdateAsync(1, new UpdateUserAccessRequest(3, false));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_to_change_the_type_of_the_callers_own_grant()
	{
		var sut = CreateSut();
		TypeIsActive();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { UserAccessId = 1, UserId = 7, UserAccessTypeId = 3, IsActive = true });

		var act = () => sut.UpdateAsync(1, new UpdateUserAccessRequest(1, true));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
		_grants.DidNotReceive().Update(Arg.Any<UserAccess>());
	}

	[Fact]
	public async Task M2_UpdateAsync_refuses_to_reactivate_the_callers_own_inactive_grant()
	{
		var sut = CreateSut();
		var grant = new UserAccess { UserAccessId = 1, UserId = 7, UserAccessTypeId = 1, IsActive = false };
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(grant);

		var act = () => sut.UpdateAsync(1, new UpdateUserAccessRequest(1, true));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
		Assert.False(grant.IsActive);
		await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task M2_CreateAsync_refuses_a_grant_for_the_caller_themselves()
	{
		var sut = CreateSut();
		TypeIsActive();

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(7, 1));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
		await _grants.DidNotReceive().AddAsync(Arg.Any<UserAccess>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task M2_CreateAsync_refuses_a_user_id_that_is_not_an_existing_login()
	{
		var sut = CreateSut();
		TypeIsActive();
		_logins.ExistsAsync(Arg.Any<Expression<Func<VwCombinedUserInformation, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(99, 3));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("99", ex.Message);
		await _grants.DidNotReceive().AddAsync(Arg.Any<UserAccess>(), Arg.Any<CancellationToken>());
	}

	public enum Write { Create, Update, Delete }

	[Theory]
	[InlineData(Write.Create)]
	[InlineData(Write.Update)]
	[InlineData(Write.Delete)]
	public async Task M2_EveryWrite_RequiresARealAdmin(Write write)
	{
		var sut = CreateSut(realAdmin: false);
		TypeIsActive();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { UserAccessId = 1, UserId = 50, UserAccessTypeId = 3, IsActive = true });

		Func<Task> act = write switch
		{
			Write.Create => () => sut.CreateAsync(new CreateUserAccessRequest(50, 1)),
			Write.Update => () => sut.UpdateAsync(1, new UpdateUserAccessRequest(1, true)),
			_ => () => sut.DeleteAsync(1)
		};

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Equal(SystemConfigurationAccess.RealAdminOnlyMessage, ex.Message);
		await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task CreateAsync_rejects_an_inactive_access_type()
	{
		var sut = CreateSut();
		TypeIsActive(false);

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(99, 4));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("does not exist or is inactive", ex.Message);
	}

	[Fact]
	public async Task CreateAsync_rejects_a_second_grant_of_the_same_type_for_the_same_user()
	{
		var sut = CreateSut();
		TypeIsActive();
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(99, 3));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("already holds", ex.Message);
		await _grants.DidNotReceive().AddAsync(Arg.Any<UserAccess>(), Arg.Any<CancellationToken>());
	}
}
