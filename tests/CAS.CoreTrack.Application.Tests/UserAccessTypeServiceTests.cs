using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.UserAccessTypes;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.CoreTrack.Application.Tests;

public class UserAccessTypeServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly IDataTableBuilder _dataTable = Substitute.For<IDataTableBuilder>();
	private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();
	private readonly IGenericRepository<UserAccess> _grants = Substitute.For<IGenericRepository<UserAccess>>();
	private readonly IGenericRepository<UserAccessTypeMenu> _menuGrants = Substitute.For<IGenericRepository<UserAccessTypeMenu>>();
	private readonly IGenericRepository<SystemMenu> _menus = Substitute.For<IGenericRepository<SystemMenu>>();

	private UserAccessTypeService CreateSut()
	{
		_uow.Repository<UserAccessType>().Returns(_types);
		_uow.Repository<UserAccess>().Returns(_grants);
		_uow.Repository<UserAccessTypeMenu>().Returns(_menuGrants);
		_uow.Repository<SystemMenu>().Returns(_menus);
		_currentUser.UserId.Returns(7);
		return new UserAccessTypeService(_uow, _executor, _currentUser, _dataTable);
	}

	private static UserAccessType Type(int id, string name) =>
		new() { UserAccessTypeId = id, AccessTypeCode = name.ToUpperInvariant(), AccessTypeName = name, IsActive = true };

	[Fact]
	public async Task CreateAsync_rejects_a_duplicate_active_name()
	{
		var sut = CreateSut();
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.CreateAsync(new CreateUserAccessTypeRequest("ADMINISTRATOR", "Administrator", null));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("Administrator", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_to_deactivate_the_callers_own_access_type()
	{
		var sut = CreateSut();
		_types.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(Type(3, "Administrator"));
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);
		// The caller (user 7) holds an active grant on type 3.
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.UpdateAsync(3, new UpdateUserAccessTypeRequest("Administrator", null, false));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own account", ex.Message);
	}

	[Fact]
	public async Task DeleteAsync_refuses_a_type_that_still_has_menus()
	{
		var sut = CreateSut();
		_types.GetByIdAsync(4, Arg.Any<CancellationToken>()).Returns(Type(4, "Auditor"));
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);
		_executor.CountAsync(Arg.Any<IQueryable<UserAccessTypeMenu>>(), Arg.Any<CancellationToken>()).Returns(2);

		var act = () => sut.DeleteAsync(4);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("menu", ex.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task DeleteAsync_soft_deletes_when_no_guard_trips()
	{
		var sut = CreateSut();
		var type = Type(5, "Auditor");
		_types.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(type);
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);
		_executor.CountAsync(Arg.Any<IQueryable<UserAccessTypeMenu>>(), Arg.Any<CancellationToken>()).Returns(0);

		var response = await sut.DeleteAsync(5);

		Assert.True(response.IsSuccess);
		Assert.False(type.IsActive);
		await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task DeleteAsync_refuses_a_type_that_still_has_active_grants()
	{
		var sut = CreateSut();
		_types.GetByIdAsync(6, Arg.Any<CancellationToken>()).Returns(Type(6, "Auditor"));
		// Own-account guard must not trip so the active-grants guard is what's exercised.
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);
		_executor.CountAsync(Arg.Any<IQueryable<UserAccess>>(), Arg.Any<CancellationToken>()).Returns(3);
		_executor.CountAsync(Arg.Any<IQueryable<UserAccessTypeMenu>>(), Arg.Any<CancellationToken>()).Returns(0);

		var act = () => sut.DeleteAsync(6);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("3", ex.Message);
	}

	[Fact]
	public async Task DeleteAsync_refuses_to_delete_the_callers_own_access_type()
	{
		var sut = CreateSut();
		_types.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(Type(3, "Administrator"));
		// The caller (user 7) holds an active grant on type 3.
		_grants.ExistsAsync(Arg.Any<Expression<Func<UserAccess, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.DeleteAsync(3);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own account", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_rejects_a_duplicate_active_name_on_rename()
	{
		var sut = CreateSut();
		_types.GetByIdAsync(8, Arg.Any<CancellationToken>()).Returns(Type(8, "Auditor"));
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.UpdateAsync(8, new UpdateUserAccessTypeRequest("Administrator", null, true));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("Administrator", ex.Message);
	}
}
