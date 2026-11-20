using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// ADR 0005: permissions, access type codes and menus come from the app tables, through one set of
/// effective access types per request (CurrentUser). Runs the production queries on SQLite.
/// </summary>
public sealed class EffectiveAccessTests : IDisposable
{
	private const int User = 100;
	private const int Employee = 7;

	private readonly AppSchemaDb _db = new();

	public EffectiveAccessTests()
	{
		_db.Type(1, AccessTypeCodes.Admin, order: 1, name: "Admin");
		_db.Type(7, AccessTypeCodes.TeamLead, order: 7, name: "Team Lead");
		_db.Type(8, AccessTypeCodes.Agent, order: 8, name: "Agent");
		_db.Permission(1, "coaching.view");
		_db.Permission(2, "coaching.create");
		_db.Permission(3, "systemsettings.view");
	}

	public void Dispose() => _db.Dispose();

	private async Task<(IReadOnlyCollection<string> Codes, IReadOnlyCollection<string> Permissions)> ResolveAsync(int? userId)
	{
		await using var request = _db.Request(userId);
		var user = request.ServiceProvider.GetRequiredService<ICurrentUser>();
		return (await user.GetAccessTypeCodesAsync(), await user.GetPermissionsAsync());
	}

	[Fact]
	public async Task ADR0005_Permissions_AreTheActiveGrantsOfTheCallersActiveAccessTypes()
	{
		_db.EmployeeLogin(User, Employee);
		_db.Access(User, 7);
		_db.GrantPermission(7, 1);
		_db.GrantPermission(7, 2);
		_db.GrantPermission(1, 3); // granted to Admin, which the caller does not hold

		var (codes, permissions) = await ResolveAsync(User);

		Assert.Equal([AccessTypeCodes.TeamLead], codes);
		Assert.Equal(["coaching.create", "coaching.view"], permissions.Order());
	}

	public enum Inactive { UserAccess, Grant, Permission, AccessType }

	[Theory]
	[InlineData(Inactive.UserAccess)]
	[InlineData(Inactive.Grant)]
	[InlineData(Inactive.Permission)]
	[InlineData(Inactive.AccessType)]
	public async Task ADR0005_PermissionJoin_HonoursIsActiveOnEveryTable(Inactive which)
	{
		// A client login: no Agent fallback, so an inactive link leaves nothing at all.
		_db.ClientLogin(User, referenceId: 55);
		_db.Exec("DELETE FROM app.Permissions");
		_db.Permission(1, "coaching.view", active: which != Inactive.Permission);
		_db.Exec($"UPDATE app.UserAccessTypes SET IsActive = {(which == Inactive.AccessType ? 0 : 1)} WHERE UserAccessTypeId = 7");
		_db.Access(User, 7, active: which != Inactive.UserAccess);
		_db.GrantPermission(7, 1, active: which != Inactive.Grant);

		var (_, permissions) = await ResolveAsync(User);

		Assert.Empty(permissions);
	}

	[Fact]
	public async Task ADR0005_AccessTypeCodes_AreCodesNotDisplayNames_FromActiveRowsOfActiveTypes()
	{
		_db.Type(2, AccessTypeCodes.HrPersonnel, order: 4, active: false, name: "HR Personnel");
		_db.EmployeeLogin(User, Employee);
		_db.Access(User, 1);
		_db.Access(User, 7, active: false);
		_db.Access(User, 2); // type inactive

		var (codes, _) = await ResolveAsync(User);

		Assert.Equal([AccessTypeCodes.Admin], codes);
	}

	[Fact]
	public async Task ADR0005_AgentFallback_AppliesToAnEmployeeLoginWithNoAccessRow()
	{
		_db.EmployeeLogin(User, Employee);
		_db.GrantPermission(8, 1);

		var (codes, permissions) = await ResolveAsync(User);

		Assert.Equal([AccessTypeCodes.Agent], codes);
		Assert.Equal(["coaching.view"], permissions);
	}

	[Fact]
	public async Task ADR0005_AgentFallback_AppliesWhenTheEmployeesOnlyGrantIsRevoked()
	{
		_db.EmployeeLogin(User, Employee);
		_db.Access(User, 1, active: false);

		var (codes, _) = await ResolveAsync(User);

		Assert.Equal([AccessTypeCodes.Agent], codes);
	}

	[Fact]
	public async Task ADR0005_AgentFallback_DoesNotApplyToAClientLogin()
	{
		_db.EmployeeLogin(200, Employee); // the reference id matches a real employee
		_db.ClientLogin(User, referenceId: Employee);
		_db.GrantPermission(8, 1);

		var (codes, permissions) = await ResolveAsync(User);

		Assert.Empty(codes);
		Assert.Empty(permissions);
	}

	[Fact]
	public async Task ADR0005_AgentFallback_DoesNotApplyWithoutAUserIdClaim()
	{
		var (codes, permissions) = await ResolveAsync(userId: null);

		Assert.Empty(codes);
		Assert.Empty(permissions);
	}

	[Fact]
	public async Task ADR0005_AgentFallback_DoesNotAddAgentToAnEmployeeWithGrants()
	{
		_db.EmployeeLogin(User, Employee);
		_db.Access(User, 7);

		var (codes, _) = await ResolveAsync(User);

		Assert.Equal([AccessTypeCodes.TeamLead], codes);
	}

	[Fact]
	public async Task ADR0005_RevokedGrant_StaysForTheRestOfTheRequest_AndDropsOnTheNextRequest()
	{
		_db.EmployeeLogin(User, Employee);
		_db.Access(User, 7);
		_db.GrantPermission(7, 1);

		await using (var first = _db.Request(User))
		{
			var user = first.ServiceProvider.GetRequiredService<ICurrentUser>();
			Assert.True(await user.HasPermissionAsync("coaching.view"));

			_db.Exec("UPDATE app.UserAccessTypePermissions SET IsActive = 0 WHERE UserAccessTypeId = 7 AND PermissionId = 1");

			// Memoised for the request: one resolution, whatever is asked afterwards.
			Assert.True(await user.HasPermissionAsync("coaching.view"));
		}

		await using var second = _db.Request(User);
		Assert.False(await second.ServiceProvider.GetRequiredService<ICurrentUser>().HasPermissionAsync("coaching.view"));
	}

	[Fact]
	public async Task ADR0005_RevokedUserAccess_DropsCodesAndMenusOnTheNextRequest()
	{
		_db.ClientLogin(User, referenceId: 55);
		_db.Access(User, 1);
		_db.Menu(1, "Settings", 1);
		_db.GrantMenu(1, 1);

		var (codes, _) = await ResolveAsync(User);
		Assert.Equal([AccessTypeCodes.Admin], codes);

		_db.Exec($"UPDATE app.UserAccess SET IsActive = 0 WHERE UserId = {User}");

		await using var next = _db.Request(User);
		var service = next.ServiceProvider.GetRequiredService<IUserAuthenticationService>();
		var menus = (await service.GetMenusAsync()).Data!;
		Assert.Empty(menus.AccessTypes);
		Assert.Empty(menus.Menus);
	}

	[Fact]
	public async Task ADR0005_MenuTree_IsDistinctAcrossTwoAccessTypes_ActiveOnly_AndOrderedByDisplayOrder()
	{
		_db.EmployeeLogin(User, Employee);
		_db.Access(User, 1);
		_db.Access(User, 7);
		_db.Menu(1, "Records", order: 2);
		_db.Menu(2, "Dashboard", order: 1);
		_db.Menu(3, "Coaching", order: 2, parentId: 1);
		_db.Menu(4, "Pip", order: 1, parentId: 1);
		_db.Menu(5, "Hidden", order: 0, active: false);
		_db.Menu(6, "Unordered", order: null);
		_db.Menu(7, "Revoked", order: 0);
		// Granted to both types: must appear once.
		foreach (var menu in new[] { 1, 2, 3, 4, 5, 6 })
		{
			_db.GrantMenu(1, menu);
			_db.GrantMenu(7, menu);
		}
		_db.GrantMenu(7, 7, active: false);

		await using var request = _db.Request(User);
		var service = request.ServiceProvider.GetRequiredService<IUserAuthenticationService>();
		var payload = (await service.GetMenusAsync()).Data!;

		Assert.Equal([AccessTypeCodes.Admin, AccessTypeCodes.TeamLead], payload.AccessTypes);
		Assert.Equal(["Dashboard", "Records", "Unordered"], payload.Menus.Select(m => m.MenuName));
		var records = payload.Menus.Single(m => m.MenuName == "Records");
		Assert.Equal(["Pip", "Coaching"], records.SubMenus.Select(m => m.MenuName));

		var paths = (await service.GetMenuPathsAsync()).Data!;
		Assert.Equal(["/coaching", "/dashboard", "/pip", "/records", "/unordered"], paths.Order());
	}

	[Fact]
	public async Task ADR0005_MenuTree_FollowsTheAgentFallback()
	{
		_db.EmployeeLogin(User, Employee);
		_db.Menu(1, "MyRecords", order: 1);
		_db.Menu(2, "Admin", order: 2);
		_db.GrantMenu(8, 1);
		_db.GrantMenu(1, 2);

		await using var request = _db.Request(User);
		var payload = (await request.ServiceProvider.GetRequiredService<IUserAuthenticationService>().GetMenusAsync()).Data!;

		Assert.Equal([AccessTypeCodes.Agent], payload.AccessTypes);
		Assert.Equal(["MyRecords"], payload.Menus.Select(m => m.MenuName));
	}

	[Fact]
	public async Task ADR0005_VerifyToken_CarriesTheEffectiveCodesAndPermissions()
	{
		_db.EmployeeLogin(User, Employee);
		_db.Access(User, 7);
		_db.Access(User, 1);
		_db.GrantPermission(7, 1);

		await using var request = _db.Request(User);
		var user = (await request.ServiceProvider.GetRequiredService<IUserAuthenticationService>().VerifyTokenAsync()).Data!;

		Assert.Equal(User, user.UserId);
		Assert.Equal(Employee, user.ReferenceId);
		Assert.Equal([AccessTypeCodes.Admin, AccessTypeCodes.TeamLead], user.AccessTypes);
		Assert.Equal(["coaching.view"], user.Permissions);
		// The display fields name the highest-ranked type (lowest DisplayOrder).
		Assert.Equal(1, user.UserAccessId);
		Assert.Equal("Admin", user.AccessType);
	}

	[Fact]
	public async Task ADR0005_VerifyToken_AnEmployeeWithNoAccessRowSignsInAsAgent()
	{
		_db.EmployeeLogin(User, Employee);

		await using var request = _db.Request(User);
		var user = (await request.ServiceProvider.GetRequiredService<IUserAuthenticationService>().VerifyTokenAsync()).Data!;

		Assert.Equal([AccessTypeCodes.Agent], user.AccessTypes);
		Assert.Equal("Agent", user.AccessType);
	}

	[Fact]
	public async Task ADR0005_VerifyToken_AClientLoginWithNoAccessIsNotFound()
	{
		_db.ClientLogin(User, referenceId: 55);

		await using var request = _db.Request(User);
		var service = request.ServiceProvider.GetRequiredService<IUserAuthenticationService>();

		await Assert.ThrowsAsync<NotFoundException>(() => service.VerifyTokenAsync());
	}
}
