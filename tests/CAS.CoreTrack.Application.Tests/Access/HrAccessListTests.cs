using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Authentication;
using CAS.CoreTrack.Infrastructure.Identity;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// BR-PEV-011 (Plan 03 rulings H1/H2, review Minor 1): an EMPLOYEE login whose canonical email (the
/// super app's user record, CombinedUserInformationView.user_email, never the token claim) is on the
/// live app.HrAccessEmails list (Scope SFR3_PEV) holds HR_PERSONNEL besides its app.UserAccess types.
/// Runs CurrentUser's production queries on SQLite through the production service graph.
/// </summary>
public sealed class HrAccessListTests : IDisposable
{
	private const int User = 100, Employee = 7;
	private const int AdminUser = 300, AdminEmployee = 30;
	private const int ClientUser = 400;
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
		_db.LoginEmail(User, ListedEmail);
		_db.EmployeeLogin(AdminUser, AdminEmployee);
		_db.LoginEmail(AdminUser, "admin@onecoredevit.com");
		_db.Access(AdminUser, 1);
	}

	public void Dispose() => _db.Dispose();

	private async Task<(IReadOnlyCollection<string> Codes, IReadOnlyCollection<string> Permissions)> ResolveAsync(
		int userId, params string[] preview)
	{
		await using var request = _db.Request(userId, HttpMethods.Get, preview);
		var user = request.ServiceProvider.GetRequiredService<ICurrentUser>();
		return (await user.GetAccessTypeCodesAsync(), (await user.GetPermissionsAsync()).Order().ToList());
	}

	[Fact]
	public async Task BR_PEV_011_ListedEmail_GrantsHrPersonnel_BesidesTheUserAccessTypes()
	{
		_db.Access(User, 7);
		_db.HrEmail(ListedEmail);

		var (codes, permissions) = await ResolveAsync(User);

		Assert.Equal([AccessTypeCodes.TeamLead, Hr], codes);
		Assert.Equal(["performanceevaluation.create", "performanceevaluation.view"], permissions);
	}

	[Theory]
	[InlineData("HR1@OneCoreDevIT.com", "hr1@onecoredevit.com")]
	[InlineData("  hr1@onecoredevit.com ", "hr1@onecoredevit.com")]
	[InlineData("hr1@onecoredevit.com", " HR1@ONECOREDEVIT.COM ")]
	public async Task BR_PEV_011_ListMatch_IsCaseInsensitive_AndTrimmed(string canonical, string stored)
	{
		_db.LoginEmail(User, canonical);
		_db.HrEmail(stored);

		var (codes, permissions) = await ResolveAsync(User);

		Assert.Equal([Hr], codes);
		Assert.Equal(["performanceevaluation.view"], permissions);
	}

	[Fact]
	public async Task BR_PEV_011_DeletedListRow_GrantsNothing()
	{
		_db.HrEmail(ListedEmail, deleted: true);

		Assert.Equal([AccessTypeCodes.Agent], (await ResolveAsync(User)).Codes);
	}

	[Fact]
	public async Task BR_PEV_011_ListRowOfAnotherScope_GrantsNothing()
	{
		_db.HrEmail(ListedEmail, scope: "OTHER");

		Assert.Equal([AccessTypeCodes.Agent], (await ResolveAsync(User)).Codes);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public async Task BR_PEV_011_BlankCanonicalEmail_NeverMatches(string canonical)
	{
		_db.LoginEmail(User, canonical);
		_db.HrEmail("");
		_db.HrEmail("   ");

		Assert.Equal([AccessTypeCodes.Agent], (await ResolveAsync(User)).Codes);
	}

	[Fact]
	public async Task BR_PEV_011_TheTokenEmailClaimIsNeverTrusted()
	{
		// The token says the listed email; the login's own record says otherwise: not HR.
		_db.LoginEmail(User, "someone.else@onecoredevit.com");
		_db.HrEmail(ListedEmail);

		await using (var request = _db.RequestWithEmail(User, ListedEmail))
			Assert.Equal([AccessTypeCodes.Agent],
				await request.ServiceProvider.GetRequiredService<ICurrentUser>().GetAccessTypeCodesAsync());

		// The login's own record is listed; the token's claim says something else: HR.
		_db.LoginEmail(User, ListedEmail);
		await using (var request = _db.RequestWithEmail(User, "not.listed@onecoredevit.com"))
			Assert.Equal([Hr], await request.ServiceProvider.GetRequiredService<ICurrentUser>().GetAccessTypeCodesAsync());
	}

	[Fact]
	public async Task BR_PEV_011_AListedClientLogin_IsNeverHr()
	{
		_db.ClientLogin(ClientUser, referenceId: Employee); // reference id that is also a real employee id
		_db.LoginEmail(ClientUser, ListedEmail);
		_db.HrEmail(ListedEmail);

		var (codes, permissions) = await ResolveAsync(ClientUser);

		Assert.Empty(codes);
		Assert.Empty(permissions);
	}

	[Fact]
	public async Task BR_PEV_011_InactiveHrType_IsNotGrantedByTheList()
	{
		_db.Exec("UPDATE app.UserAccessTypes SET IsActive = 0 WHERE AccessTypeCode = 'HR_PERSONNEL'");
		_db.HrEmail(ListedEmail);

		var (codes, permissions) = await ResolveAsync(User);

		// ADR 0005: codes come from active types only; with HR inactive the Agent fallback applies.
		Assert.Equal([AccessTypeCodes.Agent], codes);
		Assert.Equal(["coaching.view"], permissions);
	}

	[Fact]
	public async Task BR_PEV_011_ListOnlyEmployee_IsHrOnly_TheAgentFallbackIsNotAdded()
	{
		_db.HrEmail(ListedEmail);

		await using var request = _db.Request(User);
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

		Assert.Equal([Hr], (await ResolveAsync(User)).Codes);
	}

	[Fact]
	public async Task BR_PEV_011_ListedNonAdmin_PreviewHeaderIsIgnored()
	{
		_db.HrEmail(ListedEmail);

		await using var request = _db.Request(User, HttpMethods.Get, AccessTypeCodes.Agent);
		var user = request.ServiceProvider.GetRequiredService<ICurrentUser>();

		Assert.Equal([Hr], await user.GetAccessTypeCodesAsync());
		Assert.Equal(new AccessPreview(null, false), await user.GetPreviewAsync());
	}

	[Fact]
	public async Task ADR0007_AdminPreviewAsHr_StillWorks_WhetherOrNotTheAdminIsListed()
	{
		var unlisted = await ResolveAsync(AdminUser, Hr);
		Assert.Equal([Hr], unlisted.Codes);
		Assert.Equal(["performanceevaluation.view"], unlisted.Permissions);

		_db.HrEmail("admin@onecoredevit.com");
		var listed = await ResolveAsync(AdminUser, Hr);
		Assert.Equal([Hr], listed.Codes);
		Assert.Equal(["performanceevaluation.view"], listed.Permissions);

		// Without the header the listed Admin is Admin plus HR.
		Assert.Equal([AccessTypeCodes.Admin, Hr], (await ResolveAsync(AdminUser)).Codes);
	}

	[Fact]
	public void SEC_H1_HrListMatch_OnSqlServer_ComparesBothSidesInOneExplicitCollation()
	{
		// No connection is opened: ToQueryString only generates the SQL Server text.
		using var db = new CurrentApplicationDbContext(new DbContextOptionsBuilder<CurrentApplicationDbContext>()
			.UseSqlServer("Server=sql.invalid;Database=none;Integrated Security=true").Options);

		var sql = CurrentUser.HrAccessListMatch(db, User).ToQueryString();
		var match = sql.Split('\n').Single(line => line.Contains("[Email]")).Trim();

		// SQL Server error 468: both sides of the email comparison carry the SAME explicit collation.
		Assert.Matches(@"^.*\[Email\]\)\) COLLATE Latin1_General_CI_AS = .*\[user_email\]\)\) COLLATE Latin1_General_CI_AS\)*$", match);
		Assert.DoesNotContain("LOWER(", sql);
	}
}
