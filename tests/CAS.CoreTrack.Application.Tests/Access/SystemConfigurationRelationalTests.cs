using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.SystemMenus;
using CAS.CoreTrack.Application.Features.UserAccesses;
using CAS.CoreTrack.Application.Features.UserAccessTypes;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// The System Configuration services on the app tables, end to end through the real unit of work,
/// interceptor and query translation (SQLite).
/// </summary>
public sealed class SystemConfigurationRelationalTests : IDisposable
{
	private const int Caller = 900;          // login id: the key of the caller's own grants
	private const int CallerEmployee = 60;   // HRIS EmployeeId: what CreatedBy / UpdatedBy hold (ADR 0010)

	private readonly AppSchemaDb _db = new();

	public SystemConfigurationRelationalTests()
	{
		_db.Type(1, "ADMIN", order: 1, name: "Admin");
		_db.Type(7, "TEAM_LEAD", order: 7, name: "Team Lead");
		_db.Type(8, "AGENT", order: 8, name: "Agent");
		_db.Type(9, "RETIRED", order: 9, active: false, name: "Retired");
		// Only HRIS employees change CoreTrack data (ADR 0010), so the caller is an employee login.
		_db.EmployeeLogin(Caller, CallerEmployee);
		// M2: System Configuration writes need a REAL Admin, so the caller holds ADMIN.
		_db.Access(Caller, 1);
	}

	// ---- M2: only a real Admin writes System Configuration -----------------------------------

	private const int TeamLeadCaller = 901;

	[Fact]
	public async Task M2_NonAdminHoldingTheWriteCodes_CannotGrantThemselvesAdmin()
	{
		// The audit's scenario: someone other than an Admin holds systemsettings.create (e.g. a
		// Plan 10 settings page reused the code) and posts a grant of ADMIN to their own user id.
		_db.EmployeeLogin(TeamLeadCaller, 61);
		_db.Access(TeamLeadCaller, 7);

		await using var request = _db.Request(TeamLeadCaller, "POST");
		var act = () => Service<IUserAccessService>(request).CreateAsync(new CreateUserAccessRequest(TeamLeadCaller, 1));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Equal(SystemConfigurationAccess.RealAdminOnlyMessage, ex.Message);
		Assert.Equal(0, _db.Scalar($"SELECT COUNT(*) FROM app.UserAccess WHERE UserId = {TeamLeadCaller} AND UserAccessTypeId = 1"));
	}

	[Fact]
	public async Task M2_NonAdmin_CannotWriteMenusOrAccessTypes()
	{
		_db.EmployeeLogin(TeamLeadCaller, 61);
		_db.Access(TeamLeadCaller, 7);

		await using var request = _db.Request(TeamLeadCaller, "POST");
		await Assert.ThrowsAsync<ConflictException>(() => Service<ISystemMenuService>(request).CreateAsync(
			new CreateSystemMenuRequest("Sneaky", "/sneaky", null, null, false, false, 1, [7])));
		await Assert.ThrowsAsync<ConflictException>(() => Service<IUserAccessTypeService>(request).CreateAsync(
			new CreateUserAccessTypeRequest("SNEAKY", "Sneaky", null)));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM app.SystemMenus"));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM app.UserAccessTypes WHERE AccessTypeCode = 'SNEAKY'"));
	}

	[Fact]
	public async Task M2_AdminCannotGrantThemselvesAnything()
	{
		await using var request = _db.Request(Caller, "POST");
		var act = () => Service<IUserAccessService>(request).CreateAsync(new CreateUserAccessRequest(Caller, 7));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("your own", ex.Message);
	}

	[Fact]
	public async Task M2_AdminCannotReactivateTheirOwnInactiveGrant()
	{
		_db.Access(Caller, 7, active: false);
		var grantId = _db.Scalar($"SELECT UserAccessId FROM app.UserAccess WHERE UserId = {Caller} AND UserAccessTypeId = 7");

		await using var request = _db.Request(Caller, "PUT");
		var act = () => Service<IUserAccessService>(request).UpdateAsync((int)grantId, new UpdateUserAccessRequest(7, true));

		await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Equal(0, _db.Scalar($"SELECT IsActive FROM app.UserAccess WHERE UserAccessId = {grantId}"));
	}

	[Fact]
	public async Task M2_GrantForAUserIdThatIsNotALogin_Is409()
	{
		await using var request = _db.Request(Caller, "POST");
		var act = () => Service<IUserAccessService>(request).CreateAsync(new CreateUserAccessRequest(12345, 7));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("12345", ex.Message);
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM app.UserAccess WHERE UserId = 12345"));
	}

	[Fact]
	public async Task M2_IsRealAdmin_ReadsTheRealTypes_EvenDuringAPreview()
	{
		await using (var preview = _db.Request(Caller, "GET", AccessTypeCodes.Agent))
		{
			var user = Service<ICurrentUser>(preview);
			Assert.Equal([AccessTypeCodes.Agent], await user.GetAccessTypeCodesAsync());
			Assert.True(await user.IsRealAdminAsync());
		}

		_db.EmployeeLogin(TeamLeadCaller, 61);
		_db.Access(TeamLeadCaller, 7);
		await using var teamLead = _db.Request(TeamLeadCaller);
		Assert.False(await Service<ICurrentUser>(teamLead).IsRealAdminAsync());
	}

	[Fact]
	public async Task ADR0010_AClientLoginWithAnAdminGrant_CannotWrite_EvenWhenItsReferenceIdIsAnEmployeeId()
	{
		// A client login (user_type 2) whose client_informations id happens to equal an HRIS
		// EmployeeId: it holds ADMIN, so the service lets it through, and the interceptor must refuse
		// it before anything is written - it is not an HRIS employee.
		const int client = 950;
		_db.ClientLogin(client, referenceId: CallerEmployee);
		_db.Access(client, 1);

		await using var request = _db.Request(client, "POST");
		await Assert.ThrowsAsync<ForbiddenException>(() => Service<ISystemMenuService>(request).CreateAsync(
			new CreateSystemMenuRequest("Coaching", "/coaching", "icon", null, false, false, 3, [7])));

		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM app.SystemMenus WHERE MenuPath = '/coaching'"));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM app.UserAccessTypeMenus"));
	}

	public void Dispose() => _db.Dispose();

	private T Service<T>(AsyncServiceScope scope) where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

	// ---- Menus -------------------------------------------------------------------------------

	[Fact]
	public async Task ADR0005_CreateMenu_GrantsEachSelectedAccessType_AndStampsTheGrantRows()
	{
		await using var request = _db.Request(Caller);
		var menu = (await Service<ISystemMenuService>(request).CreateAsync(new CreateSystemMenuRequest(
			"Coaching", "/coaching", "icon", null, false, false, 3, [7, 1, 7]))).Data!;

		Assert.Equal([1, 7], menu.UserAccessTypeIds);
		Assert.Equal(["Admin", "Team Lead"], menu.AccessTypeNames);
		Assert.True(menu.IsActive);
		Assert.Equal(2, _db.Scalar($"SELECT COUNT(*) FROM app.UserAccessTypeMenus WHERE MenuId = {menu.Id} AND IsActive = 1 AND CreatedBy = {CallerEmployee} AND CreatedAt LIKE '2026-11-20 09:30:00%'"));
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM app.SystemMenus WHERE MenuId = {menu.Id} AND CreatedBy = {CallerEmployee}"));
	}

	[Fact]
	public async Task ADR0005_UpdateMenu_ReplacesTheGrantedSet_DeactivatingReactivatingAndAdding()
	{
		_db.Menu(1, "Coaching", 1);
		_db.GrantMenu(1, 1);
		_db.GrantMenu(7, 1, active: false);
		_db.GrantMenu(9, 1); // inactive type: not shown, not touched

		await using var request = _db.Request(Caller);
		var menu = (await Service<ISystemMenuService>(request).UpdateAsync(1, new UpdateSystemMenuRequest(
			"Coaching", "/coaching", null, null, false, false, 1, [7, 8], IsActive: true))).Data!;

		Assert.Equal([7, 8], menu.UserAccessTypeIds);
		Assert.Equal(0, _db.Scalar("SELECT IsActive FROM app.UserAccessTypeMenus WHERE MenuId = 1 AND UserAccessTypeId = 1"));
		Assert.Equal(1, _db.Scalar("SELECT IsActive FROM app.UserAccessTypeMenus WHERE MenuId = 1 AND UserAccessTypeId = 7"));
		Assert.Equal(1, _db.Scalar("SELECT IsActive FROM app.UserAccessTypeMenus WHERE MenuId = 1 AND UserAccessTypeId = 8"));
		Assert.Equal(1, _db.Scalar("SELECT IsActive FROM app.UserAccessTypeMenus WHERE MenuId = 1 AND UserAccessTypeId = 9"));
		// Reactivated, not duplicated: (UserAccessTypeId, MenuId) is unique whatever IsActive says.
		Assert.Equal(4, _db.Scalar("SELECT COUNT(*) FROM app.UserAccessTypeMenus WHERE MenuId = 1"));
	}

	[Fact]
	public async Task CreateMenu_rejects_an_inactive_access_type()
	{
		await using var request = _db.Request(Caller);
		var act = () => Service<ISystemMenuService>(request).CreateAsync(new CreateSystemMenuRequest(
			"Old", "/old", null, null, false, false, 1, [1, 9]));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("9", ex.Message);
	}

	[Fact]
	public async Task CreateMenu_rejects_an_inactive_parent()
	{
		_db.Menu(1, "Gone", 1, active: false);

		await using var request = _db.Request(Caller);
		var act = () => Service<ISystemMenuService>(request).CreateAsync(new CreateSystemMenuRequest(
			"Child", "/child", null, 1, false, false, 1, [1]));

		await Assert.ThrowsAsync<ConflictException>(act);
	}

	[Fact]
	public async Task MenuTable_sorts_searches_and_pages_on_the_server()
	{
		_db.Menu(1, "Beta", 2);
		_db.Menu(2, "Alpha", 1);
		_db.Menu(3, "Child", 1, parentId: 1);
		_db.GrantMenu(1, 3);
		_db.GrantMenu(7, 3);

		await using var request = _db.Request(Caller);
		var table = (await Service<ISystemMenuService>(request).GetTableAsync(new DataTableRequest
		{
			Search = "h", SortColumn = "MenuName", SortDirection = "desc", Length = 10
		})).Data!;

		Assert.Equal(3, table.RecordsTotal);
		Assert.Equal(["Child", "Alpha"], table.Data.Select(m => m.MenuName));
		var child = table.Data[0];
		Assert.Equal("Beta", child.ParentMenuName);
		Assert.Equal([1, 7], child.UserAccessTypeIds);
	}

	// ---- Access types ------------------------------------------------------------------------

	[Fact]
	public async Task ADR0005_AccessTypeCode_CannotChangeAfterCreate()
	{
		// The update contract has no code at all, so no request can carry one.
		Assert.Null(typeof(UpdateUserAccessTypeRequest).GetProperty("AccessTypeCode"));

		await using var request = _db.Request(Caller);
		var service = Service<IUserAccessTypeService>(request);
		var created = (await service.CreateAsync(new CreateUserAccessTypeRequest(" quality_lead ", "Quality Lead", 10))).Data!;
		Assert.Equal("QUALITY_LEAD", created.AccessTypeCode);

		var updated = (await service.UpdateAsync(created.Id, new UpdateUserAccessTypeRequest("Quality Lead II", 11, true))).Data!;

		Assert.Equal("QUALITY_LEAD", updated.AccessTypeCode);
		Assert.Equal("Quality Lead II", updated.AccessTypeName);
		Assert.Equal(11, updated.DisplayOrder);
	}

	[Fact]
	public async Task ADR0005_AccessTypeCode_IsUniqueAmongActiveTypes_IgnoringCase()
	{
		await using var request = _db.Request(Caller);
		var act = () => Service<IUserAccessTypeService>(request).CreateAsync(
			new CreateUserAccessTypeRequest("team_lead", "Another Team Lead", null));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("TEAM_LEAD", ex.Message);
	}

	[Fact]
	public async Task ADR0005_AccessTypeCode_OfADeactivatedTypeAnswers409_NotASqlError()
	{
		await using var request = _db.Request(Caller);
		var act = () => Service<IUserAccessTypeService>(request).CreateAsync(
			new CreateUserAccessTypeRequest("RETIRED", "Retired Again", null));

		var ex = await Assert.ThrowsAsync<ConflictException>(act);
		Assert.Contains("deactivated", ex.Message);
	}

	[Fact]
	public async Task AccessTypeTable_and_counts_translate()
	{
		_db.Menu(1, "A", 1);
		_db.Menu(2, "B", 2, active: false);
		_db.GrantMenu(7, 1);
		_db.GrantMenu(7, 2);
		_db.Access(50, 7);
		_db.Access(51, 7, active: false);

		await using var request = _db.Request(Caller);
		var table = (await Service<IUserAccessTypeService>(request).GetTableAsync(new DataTableRequest
		{
			Search = "Team", SortColumn = "AccessTypeCode", Length = 10
		})).Data!;

		var row = Assert.Single(table.Data);
		Assert.Equal("TEAM_LEAD", row.AccessTypeCode);
		Assert.Equal(1, row.MenuCount);
		Assert.Equal(1, row.ActiveGrantCount);
	}

	// ---- User access -------------------------------------------------------------------------

	[Fact]
	public async Task UserAccess_create_lets_a_user_hold_a_second_type_and_stamps_the_grant()
	{
		_db.EmployeeLogin(50, 5);
		_db.Access(50, 7);

		await using var request = _db.Request(Caller);
		var grant = (await Service<IUserAccessService>(request).CreateAsync(new CreateUserAccessRequest(50, 1))).Data!;

		Assert.Equal(1, grant.UserAccessTypeId);
		Assert.Equal("ADMIN", grant.AccessTypeCode);
		Assert.Equal("Admin", grant.AccessTypeName);
		Assert.Equal("First50 Last50", grant.UserFullName);
		Assert.Equal(AppSchemaDb.Now, grant.CreatedAt);
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM app.UserAccess WHERE UserId = 50 AND UserAccessTypeId = 1 AND CreatedBy = {CallerEmployee}"));
	}

	[Fact]
	public async Task UserAccess_table_translates()
	{
		_db.EmployeeLogin(50, 5);
		_db.Access(50, 7);

		await using var request = _db.Request(Caller);
		var table = (await Service<IUserAccessService>(request).GetTableAsync(new DataTableRequest
		{
			Search = "Team", SortColumn = "AccessTypeName", Length = 10
		})).Data!;

		var row = Assert.Single(table.Data);
		Assert.Equal("u50@x", row.UserEmail);
	}
}
