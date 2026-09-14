using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Features.UserAccesses;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.SystemTemplate.Application.Tests;

public class UserAccessServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly IDataTableBuilder _dataTable = Substitute.For<IDataTableBuilder>();
	private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
	private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
	private readonly IGenericRepository<UserAccess> _grants = Substitute.For<IGenericRepository<UserAccess>>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();

	private UserAccessService CreateSut()
	{
		_uow.Repository<UserAccess>().Returns(_grants);
		_uow.Repository<UserAccessType>().Returns(_types);
		_currentUser.UserId.Returns(7);
		_clock.Now.Returns(new DateTime(2026, 9, 11, 8, 0, 0));
		return new UserAccessService(_uow, _executor, _currentUser, _clock, _dataTable);
	}

	[Fact]
	public async Task DeleteAsync_refuses_to_remove_the_callers_own_grant()
	{
		var sut = CreateSut();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { Id = 1, UserId = 7, UserAccessId = 3, IsActive = true });

		var act = () => sut.DeleteAsync(1);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_to_deactivate_the_callers_own_grant()
	{
		var sut = CreateSut();
		_grants.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new UserAccess { Id = 1, UserId = 7, UserAccessId = 3, IsActive = true });

		var act = () => sut.UpdateAsync(1, new UpdateUserAccessRequest(3, false));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
	}

	[Fact]
	public async Task CreateAsync_rejects_an_inactive_access_type()
	{
		var sut = CreateSut();
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(99, 4));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("does not exist or is inactive", ex.Message);
	}

	[Fact]
	public async Task CreateAsync_rejects_a_second_active_grant_for_the_same_user()
	{
		var sut = CreateSut();
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.CreateAsync(new CreateUserAccessRequest(99, 3));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("already has an active", ex.Message);
	}
}
