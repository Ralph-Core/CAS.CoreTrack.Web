using System.Security.Claims;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// BR-PEV-011 (Plan 03 ruling H1/H2): an email on the live app.HrAccessEmails list (Scope SFR3_PEV)
/// makes the caller hold HR_PERSONNEL, in addition to their app.UserAccess types. Runs CurrentUser's
/// production queries on SQLite through the production service graph.
/// </summary>
public sealed class HrAccessListTests : IDisposable
{
	private const int User = 100, Employee = 7;
	private const int AdminUser = 300, AdminEmployee = 30;
	private const string ListedEmail = "hr1@onecoredevit.com";
	private const string Hr = AccessTypeCodes.HrPersonnel;

	private readonly AppSchemaDb _db = new();

	public HrAccessListTests()
	{
		_db.Type(1, AccessTypeCodes.Admin, order: 1, name: "Admin");
		_db.Type(4, Hr, order: 4, name: "HR Personnel");
		_db.Type(7, AccessTypeCodes.TeamLead, order: 7, name: "Team Lead");
		_db.Type(8, AccessTypeCodes.Agent, order: 8, name: "Agent");
		_db.Permission(1, "performanceevaluation.view");
		_db.Permission(2, "performanceevaluation.create");
		_db.Permission(3, "coaching.view");
		_db.GrantPermission(4, 1);              // HR_PERSONNEL: performanceevaluation.view only
		_db.GrantPermission(7, 1);
		_db.GrantPermission(7, 2);
		_db.GrantPermission(8, 3);              // AGENT
		_db.GrantPermission(1, 1);
		_db.GrantPermission(1, 2);
		_db.GrantPermission(1, 3);
		_db.Menu(1, "PerformanceEvaluation", 1);
		_db.Menu(2, "Coaching", 2);
		_db.GrantMenu(4, 1);
		_db.GrantMenu(8, 2);
		_db.GrantMenu(1, 1);
		_db.GrantMenu(1, 2);
		_db.EmployeeLogin(User, Employee);
		_db.EmployeeLogin(AdminUser, AdminEmployee);
		_db.Access(AdminUser, 1);
	}

	public void Dispose() => _db.Dispose();

	private async Task<(IReadOnlyCollection<string> Codes, IReadOnlyCollection<string> Permissions)> ResolveAsync(
		int userId, string? email, string claimType = "email", params string[] preview)
	{
		await using var request = email is null
			? _db.Request(userId, HttpMethods.Get, preview)
			: _db.RequestWithEmail(userId, email, claimType, HttpMethods.Get, preview);
		var user = request.ServiceProvider.GetRequiredService<ICurrentUser>();
		return (await user.GetAccessTypeCodesAsync(), (await user.GetPermissionsAsync()).Order().ToList());
	}

	[Fact]
	public async Task BR_PEV_011_ListedEmail_GrantsHrPersonnel_BesidesTheUserAccessTypes()
	{
		_db.Access(User, 7);
		_db.HrEmail(ListedEmail);

		var (codes, permissions) = await ResolveAsync(User, ListedEmail);

		Assert.Equal([AccessTypeCodes.TeamLead, Hr], codes);
		Assert.Equal(["performanceevaluation.create", "performanceevaluation.view"], permissions);
	}

	[Theory]
	[InlineData("HR1@OneCoreDevIT.com", "hr1@onecoredevit.com")]
	[InlineData("  hr1@onecoredevit.com ", "hr1@onecoredevit.com")]
	[InlineData("hr1@onecoredevit.com", " HR1@ONECOREDEVIT.COM ")]
	public async Task BR_PEV_011_ListMatch_IsCaseInsensitive_AndTrimmed(string claim, string stored)
	{
		_db.HrEmail(stored);

		var (codes, permissions) = await ResolveAsync(User, claim);

		Assert.Equal([Hr], codes);
		Assert.Equal(["performanceevaluation.view"], permissions);
	}

	[Fact]
	public async Task BR_PEV_011_DeletedListRow_GrantsNothing()
	{
		_db.HrEmail(ListedEmail, deleted: true);

		var (codes, _) = await ResolveAsync(User, ListedEmail);

		Assert.Equal([AccessTypeCodes.Agent], codes);
	}

	[Fact]
	public async Task BR_PEV_011_ListRowOfAnotherScope_GrantsNothing()
	{
		_db.HrEmail(ListedEmail, scope: "OTHER");

		var (codes, _) = await ResolveAsync(User, ListedEmail);

		Assert.Equal([AccessTypeCodes.Agent], codes);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public async Task BR_PEV_011_MissingOrBlankEmail_NeverMatches(string? claim)
	{
		_db.HrEmail("");
		_db.HrEmail("   ");

		var (codes, _) = await ResolveAsync(User, claim);

		Assert.Equal([AccessTypeCodes.Agent], codes);
	}

	[Fact]
	public async Task BR_PEV_011_InactiveHrType_IsNotGrantedByTheList()
	{
		_db.Exec("UPDATE app.UserAccessTypes SET IsActive = 0 WHERE AccessTypeCode = 'HR_PERSONNEL'");
		_db.HrEmail(ListedEmail);

		var (codes, permissions) = await ResolveAsync(User, ListedEmail);

		// ADR 0005: codes come from active types only; with HR inactive the Agent fallback applies.
		Assert.Equal([AccessTypeCodes.Agent], codes);
		Assert.Equal(["coaching.view"], permissions);
	}

	[Fact]
	public async Task BR_PEV_011_ListOnlyEmployee_IsHrOnly_TheAgentFallbackIsNotAdded()
	{
		_db.HrEmail(ListedEmail);

		await using var request = _db.RequestWithEmail(User, ListedEmail);
		var auth = request.ServiceProvider.GetRequiredService<IUserAuthenticationService>();
		var user = (await auth.VerifyTokenAsync()).Data!;
		var menus = (await auth.GetMenusAsync()).Data!;

		// H2: the fallback applies only when UserAccess ∪ list is empty, so the client's HR mode switches on.
		Assert.Equal([Hr], user.AccessTypes);
		Assert.Equal(["performanceevaluation.view"], user.Permissions);
		Assert.Equal("HR Personnel", user.AccessType);
		Assert.Equal(["PerformanceEvaluation"], menus.Menus.Select(m => m.MenuName));
	}

	[Fact]
	public async Task BR_PEV_011_ListedUserWithAnHrRow_HoldsHrOnce()
	{
		_db.Access(User, 4);
		_db.HrEmail(ListedEmail);

		var (codes, _) = await ResolveAsync(User, ListedEmail);

		Assert.Equal([Hr], codes);
	}

	[Fact]
	public async Task BR_PEV_011_TheEmailClaimIsReadUnderTheNameJwtBearerMapsItTo()
	{
		// JwtBearer's MapInboundClaims (default true) renames the token's "email" to ClaimTypes.Email.
		_db.HrEmail(ListedEmail);

		var (codes, _) = await ResolveAsync(User, ListedEmail, ClaimTypes.Email);

		Assert.Equal([Hr], codes);
	}

	[Fact]
	public async Task BR_PEV_011_ListedNonAdmin_PreviewHeaderIsIgnored()
	{
		_db.HrEmail(ListedEmail);

		await using var request = _db.RequestWithEmail(User, ListedEmail, "email", HttpMethods.Get, AccessTypeCodes.Agent);
		var user = request.ServiceProvider.GetRequiredService<ICurrentUser>();

		Assert.Equal([Hr], await user.GetAccessTypeCodesAsync());
		Assert.Equal(new AccessPreview(null, false), await user.GetPreviewAsync());
	}

	[Fact]
	public async Task ADR0007_AdminPreviewAsHr_StillWorks_WhetherOrNotTheAdminIsListed()
	{
		var unlisted = await ResolveAsync(AdminUser, "admin@onecoredevit.com", "email", Hr);
		Assert.Equal([Hr], unlisted.Codes);
		Assert.Equal(["performanceevaluation.view"], unlisted.Permissions);

		_db.HrEmail("admin@onecoredevit.com");
		var listed = await ResolveAsync(AdminUser, "admin@onecoredevit.com", "email", Hr);
		Assert.Equal([Hr], listed.Codes);
		Assert.Equal(["performanceevaluation.view"], listed.Permissions);

		// Without the header the listed Admin is Admin plus HR.
		var real = await ResolveAsync(AdminUser, "admin@onecoredevit.com");
		Assert.Equal([AccessTypeCodes.Admin, Hr], real.Codes);
	}
}
