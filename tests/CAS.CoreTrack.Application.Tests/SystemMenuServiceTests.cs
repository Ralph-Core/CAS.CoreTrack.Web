using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.SystemMenus;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using NSubstitute;
using System.Linq.Expressions;

namespace CAS.CoreTrack.Application.Tests;

public class SystemMenuServiceTests
{
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IQueryExecutor _executor = Substitute.For<IQueryExecutor>();
	private readonly IDataTableBuilder _dataTable = Substitute.For<IDataTableBuilder>();
	private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
	private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
	private readonly IGenericRepository<SystemMenu> _menus = Substitute.For<IGenericRepository<SystemMenu>>();
	private readonly IGenericRepository<UserAccessType> _types = Substitute.For<IGenericRepository<UserAccessType>>();
	private readonly IGenericRepository<UserAccessTypeMenu> _grants = Substitute.For<IGenericRepository<UserAccessTypeMenu>>();

	private SystemMenuService CreateSut(bool realAdmin = true)
	{
		_uow.Repository<SystemMenu>().Returns(_menus);
		_uow.Repository<UserAccessType>().Returns(_types);
		_uow.Repository<UserAccessTypeMenu>().Returns(_grants);
		_currentUser.UserId.Returns(7);
		_currentUser.IsRealAdminAsync(Arg.Any<CancellationToken>()).Returns(realAdmin);
		return new SystemMenuService(_uow, _executor, _dataTable, _currentUser, _clock);
	}

	public enum Write { Create, Update, Delete }

	[Theory]
	[InlineData(Write.Create)]
	[InlineData(Write.Update)]
	[InlineData(Write.Delete)]
	public async Task M2_EveryWrite_RequiresARealAdmin(Write write)
	{
		var sut = CreateSut(realAdmin: false);
		_menus.GetByIdAsync(9, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { MenuId = 9, MenuName = "Leaf", MenuPath = "/leaf", IsActive = true });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		Func<Task> act = write switch
		{
			Write.Create => () => sut.CreateAsync(new CreateSystemMenuRequest("Leaf", "/leaf", null, null, false, false, null, [3])),
			Write.Update => () => sut.UpdateAsync(9, Update("Leaf", "/leaf", null)),
			_ => () => sut.DeleteAsync(9)
		};

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Equal(CAS.CoreTrack.Application.Common.Access.SystemConfigurationAccess.RealAdminOnlyMessage, ex.Message);
		await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	private static UpdateSystemMenuRequest Update(string name, string path, int? parentMenuId) =>
		new(name, path, null, parentMenuId, false, false, null, [3], IsActive: true);

	[Fact]
	public async Task DeleteAsync_refuses_a_menu_that_still_has_children()
	{
		var sut = CreateSut();
		_menus.GetByIdAsync(1, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { MenuId = 1, MenuName = "Admin", MenuPath = "/admin" });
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
			.Returns(new SystemMenu { MenuId = 1, MenuName = "Admin", MenuPath = "/admin" });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);

		var act = () => sut.UpdateAsync(1, Update("Admin", "/admin", parentMenuId: 1));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("its own parent", ex.Message);
	}

	[Fact]
	public async Task UpdateAsync_refuses_a_parent_cycle()
	{
		var sut = CreateSut();
		// 1 -> parent 2, and the request tries to make 2's parent 1.
		_menus.GetByIdAsync(2, Arg.Any<CancellationToken>())
			.Returns(new SystemMenu { MenuId = 2, MenuName = "Reports", MenuPath = "/reports" });
		_types.ExistsAsync(Arg.Any<Expression<Func<UserAccessType, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(true);
		_executor.ToListAsync(Arg.Any<IQueryable<SystemMenu>>(), Arg.Any<CancellationToken>())
			.Returns([
				new SystemMenu { MenuId = 1, ParentMenuId = 2, MenuName = "A", MenuPath = "/a" },
				new SystemMenu { MenuId = 2, ParentMenuId = null, MenuName = "B", MenuPath = "/b" }
			]);

		var act = () => sut.UpdateAsync(2, Update("Reports", "/reports", parentMenuId: 1));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("cycle", ex.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task DeleteAsync_soft_deletes_a_leaf_menu()
	{
		var sut = CreateSut();
		var menu = new SystemMenu { MenuId = 9, MenuName = "Leaf", MenuPath = "/leaf", IsActive = true };
		_menus.GetByIdAsync(9, Arg.Any<CancellationToken>()).Returns(menu);
		_menus.ExistsAsync(Arg.Any<Expression<Func<SystemMenu, bool>>>(), Arg.Any<CancellationToken>())
			.Returns(false);

		var response = await sut.DeleteAsync(9);

		Assert.True(response.IsSuccess);
		// app.SystemMenus has IsActive (ADR 0002): delete makes the row unavailable, never removes it.
		Assert.False(menu.IsActive);
		_menus.DidNotReceive().Remove(Arg.Any<SystemMenu>());
		await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}
}
