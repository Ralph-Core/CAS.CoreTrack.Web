using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Features.SystemMenus;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.SystemTemplate.Application.Tests;

public class SystemMenuServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly IDataTableBuilder _dataTable = Substitute.For<IDataTableBuilder>();
	private readonly IGenericRepository<SystemMenu> _menus = Substitute.For<IGenericRepository<SystemMenu>>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();

	private SystemMenuService CreateSut()
	{
		_uow.Repository<SystemMenu>().Returns(_menus);
		_uow.Repository<UserAccessType>().Returns(_types);
		return new SystemMenuService(_uow, _executor, _dataTable);
	}

	[Fact]
	public async Task DeleteAsync_refuses_a_menu_that_still_has_children()
	{
		var sut = CreateSut();
		_menus.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { Id = 1, MenuName = "Admin", MenuPath = "/admin", UserAccessTypeId = 3 });
		_menus.ExistsAsync(Arg.Any<Expression<Func<SystemMenu, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.DeleteAsync(1);

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("child", ex.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task UpdateAsync_refuses_a_menu_that_is_its_own_parent()
	{
		var sut = CreateSut();
		_menus.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { Id = 1, MenuName = "Admin", MenuPath = "/admin", UserAccessTypeId = 3 });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.UpdateAsync(1, new UpdateSystemMenuRequest(
			3, "Admin", "/admin", null, ParentId: 1, null, null, null));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("its own parent", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_a_parent_cycle()
	{
		var sut = CreateSut();
		// 1 -> parent 2, and the request tries to make 2's parent 1.
		_menus.GetByIdAsync(2, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { Id = 2, MenuName = "Reports", MenuPath = "/reports", UserAccessTypeId = 3 });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);
		_executor.ToListAsync(Arg.Any<IQueryable<SystemMenu>>(), Arg.Any<CancellationToken>())
			.Returns([
				new SystemMenu { Id = 1, ParentId = 2, MenuName = "A", MenuPath = "/a", UserAccessTypeId = 3 },
				new SystemMenu { Id = 2, ParentId = null, MenuName = "B", MenuPath = "/b", UserAccessTypeId = 3 }
			]);

		var act = () => sut.UpdateAsync(2, new UpdateSystemMenuRequest(
			3, "Reports", "/reports", null, ParentId: 1, null, null, null));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("cycle", ex.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task DeleteAsync_hard_deletes_a_leaf_menu()
	{
		var sut = CreateSut();
		var menu = new SystemMenu { Id = 9, MenuName = "Leaf", MenuPath = "/leaf", UserAccessTypeId = 3 };
		_menus.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(menu);
		_menus.ExistsAsync(Arg.Any<Expression<Func<SystemMenu, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);

		var response = await sut.DeleteAsync(9);

		Assert.True(response.IsSuccess);
		// system_menus has no is_active column, so delete must be hard.
		_menus.Received(1).Remove(menu);
		await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}
}
