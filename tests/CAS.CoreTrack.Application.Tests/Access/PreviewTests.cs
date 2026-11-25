using System.Text.Json;
using System.Text.Json.Serialization;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Authentication;
using CAS.CoreTrack.Infrastructure.Identity;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// Admin role previews (Plan 00 Task 9; ADR 0005 seam, ADR 0006 scope). The X-CoreTrack-Preview
/// header is honoured only for a caller whose REAL access types include ADMIN; it replaces the
/// effective types with the preview type, permissions become the preview grants intersected with
/// the real ones, and every write is refused with 409 "Preview is read-only". Runs the production
/// queries on SQLite through the production service graph, one scope per request.
/// </summary>
public sealed class PreviewTests : IDisposable
{
	private const int AdminUser = 100, AdminEmployee = 7;
	private const int LeadUser = 300, LeadEmployee = 30;
	private const int OtherUser = 200, OtherEmployee = 9;

	private const string Agent = AccessTypeCodes.Agent, Hr = AccessTypeCodes.HrPersonnel;

	private readonly AppSchemaDb _db = new();

	public PreviewTests()
	{
		_db.Type(1, AccessTypeCodes.Admin, order: 1, name: "Admin");
		_db.Type(4, Hr, order: 4, name: "HR Personnel");
		_db.Type(7, AccessTypeCodes.TeamLead, order: 7, name: "Team Lead");
		_db.Type(8, Agent, order: 8, name: "Agent");

		_db.Permission(1, "coaching.view");
		_db.Permission(2, "coaching.create");
		_db.Permission(3, "systemsettings.view");
		_db.Permission(4, "hr.reports");
		_db.Permission(5, "agent.extra"); // granted to AGENT only: the Admin's real set lacks it

		foreach (var p in new[] { 1, 2, 3, 4 }) _db.GrantPermission(1, p);
		_db.GrantPermission(4, 1);
		_db.GrantPermission(4, 4);
		_db.GrantPermission(7, 1);
		_db.GrantPermission(7, 2);
		_db.GrantPermission(8, 1);
		_db.GrantPermission(8, 5);

		_db.Menu(1, "Dashboard", 1);
		_db.Menu(2, "Settings", 2);
		_db.Menu(3, "MyRecords", 3);
		_db.Menu(4, "Reports", 4);
		_db.Menu(5, "Team", 5);
		_db.Menu(6, "AgentOnly", 6); // granted to AGENT only: the Admin's real menus lack it
		foreach (var type in new[] { 1, 4, 7, 8 }) _db.GrantMenu(type, 1);
		_db.GrantMenu(1, 2);
		_db.GrantMenu(1, 3); // the Admin also has MyRecords
		_db.GrantMenu(8, 3);
		_db.GrantMenu(8, 6);
		_db.GrantMenu(4, 4);
		_db.GrantMenu(7, 5);

		_db.EmployeeLogin(AdminUser, AdminEmployee);
		_db.Access(AdminUser, 1);
		_db.EmployeeLogin(LeadUser, LeadEmployee);
		_db.Access(LeadUser, 7);
		_db.EmployeeLogin(OtherUser, OtherEmployee);
	}

	public void Dispose() => _db.Dispose();

	private sealed record Resolved(
		IReadOnlyCollection<string> Codes, IReadOnlyCollection<string> Permissions, AccessPreview Preview,
		UserDto User, UserMenusDto Menus, IReadOnlyCollection<string> Paths);

	private async Task<Resolved> ResolveAsync(int userId, params string[] preview)
	{
		await using var request = _db.Request(userId, HttpMethods.Get, preview);
		var current = request.ServiceProvider.GetRequiredService<ICurrentUser>();
		var auth = request.ServiceProvider.GetRequiredService<IUserAuthenticationService>();
		return new Resolved(
			await current.GetAccessTypeCodesAsync(),
			(await current.GetPermissionsAsync()).Order().ToList(),
			await current.GetPreviewAsync(),
			(await auth.VerifyTokenAsync()).Data!,
			(await auth.GetMenusAsync()).Data!,
			(await auth.GetMenuPathsAsync()).Data!.Order().ToList());
	}

	private static List<string> MenuNames(UserMenusDto menus) => menus.Menus.Select(m => m.MenuName).ToList();

	private static ScopedRecord About(int employeeId) => new(employeeId, CreatedBy: 999, DepartmentId: 1, IsSignedByEmployee: false);

	// ---- Who may preview --------------------------------------------------------------------

	[Theory]
	[InlineData(Agent)]
	[InlineData(Hr)]
	public async Task Preview_HeaderFromANonAdmin_IsIgnored_CodesPermissionsAndMenusUnchanged(string code)
	{
		var plain = await ResolveAsync(LeadUser);
		var withHeader = await ResolveAsync(LeadUser, code);

		Assert.Equal([AccessTypeCodes.TeamLead], withHeader.Codes);
		Assert.Equal(plain.Permissions, withHeader.Permissions);
		Assert.Equal(["coaching.create", "coaching.view"], withHeader.Permissions);
		Assert.Equal(["Dashboard", "Team"], MenuNames(withHeader.Menus));
		Assert.Equal(new AccessPreview(null, false), withHeader.Preview);
	}

	[Theory]
	[InlineData("agent")]              // codes are case-sensitive
	[InlineData("Hr_Personnel")]
	[InlineData("ADMIN")]              // not previewable
	[InlineData("OPERATIONS_MANAGER")] // a real code, but not previewable
	[InlineData("AGENT,HR_PERSONNEL")]
	[InlineData("garbage")]
	[InlineData("")]
	[InlineData("   ")]
	public async Task Preview_UnknownValue_IsIgnored(string value)
	{
		var resolved = await ResolveAsync(AdminUser, value);

		Assert.Equal([AccessTypeCodes.Admin], resolved.Codes);
		Assert.Equal(["coaching.create", "coaching.view", "hr.reports", "systemsettings.view"], resolved.Permissions);
		Assert.Equal(["Dashboard", "Settings", "MyRecords"], MenuNames(resolved.Menus));
		Assert.Equal(new AccessPreview(null, true), resolved.Preview);
	}

	[Fact]
	public async Task Preview_HeaderSentTwice_IsIgnored()
	{
		var resolved = await ResolveAsync(AdminUser, Agent, Agent);

		Assert.Equal([AccessTypeCodes.Admin], resolved.Codes);
		Assert.Null(resolved.Preview.Code);
	}

	[Fact]
	public async Task Preview_SurroundingWhitespace_IsTrimmed()
	{
		var resolved = await ResolveAsync(AdminUser, "  AGENT \t");

		Assert.Equal([Agent], resolved.Codes);
		Assert.Equal(Agent, resolved.Preview.Code);
	}

	// ---- Admin as Agent ---------------------------------------------------------------------

	[Fact]
	public async Task Preview_AdminAsAgent_ActsAsAgent_WithAgentGrantsWithinReal_AndAgentMenus()
	{
		var resolved = await ResolveAsync(AdminUser, Agent);

		Assert.Equal([Agent], resolved.Codes);
		// AGENT holds coaching.view and agent.extra; the Admin's real set lacks agent.extra.
		Assert.Equal(["coaching.view"], resolved.Permissions);
		Assert.Equal(["Dashboard", "MyRecords"], MenuNames(resolved.Menus));
		Assert.Equal(new AccessPreview(Agent, true), resolved.Preview);
	}

	[Fact]
	public async Task Preview_Menus_AreThePreviewTypesMenusWithinTheRealOnes()
	{
		var agent = await ResolveAsync(AdminUser, Agent);
		// AGENT has Dashboard, MyRecords and AgentOnly; the Admin's real menus lack AgentOnly.
		Assert.Equal(["Dashboard", "MyRecords"], MenuNames(agent.Menus));
		Assert.Equal(["/dashboard", "/myrecords"], agent.Paths);

		var hr = await ResolveAsync(AdminUser, Hr);
		// HR has Dashboard and Reports; the Admin's real menus lack Reports.
		Assert.Equal(["Dashboard"], MenuNames(hr.Menus));
		Assert.Equal(["/dashboard"], hr.Paths);

		// ...and never the Admin's own extras: Settings is the Admin's, not the preview type's.
		Assert.DoesNotContain("/settings", agent.Paths);
		Assert.DoesNotContain("/settings", hr.Paths);
	}

	[Fact]
	public async Task Preview_Menus_WithoutAPreview_AreNotIntersected()
	{
		var lead = await ResolveAsync(LeadUser, Agent);
		Assert.Equal(["/dashboard", "/team"], lead.Paths);

		var admin = await ResolveAsync(AdminUser);
		Assert.Equal(["/dashboard", "/myrecords", "/settings"], admin.Paths);
	}

	[Fact]
	public async Task Preview_Intersection_NeverGrantsWhatTheAdminLacks()
	{
		await using var request = _db.Request(AdminUser, HttpMethods.Get, Agent);
		var user = request.ServiceProvider.GetRequiredService<ICurrentUser>();

		// agent.extra is an active AGENT grant, so a union or a plain swap would include it.
		Assert.False(await user.HasPermissionAsync("agent.extra"));
		Assert.DoesNotContain("agent.extra", await user.GetPermissionsAsync());
		// ...and the Admin's own extras are gone too: a preview narrows from both sides.
		Assert.False(await user.HasPermissionAsync("systemsettings.view"));
		Assert.True(await user.HasPermissionAsync("coaching.view"));
	}

	[Fact]
	public async Task Preview_IntersectionFollowsTheRealSet_WhenTheAdminLosesAGrant()
	{
		_db.Exec("UPDATE app.UserAccessTypePermissions SET IsActive = 0 WHERE UserAccessTypeId = 1 AND PermissionId = 1");

		var resolved = await ResolveAsync(AdminUser, Agent);

		Assert.Empty(resolved.Permissions);
	}

	[Fact]
	public async Task ADR0006_Preview_AdminAsAgent_RecordScopeReachesOnlySelf()
	{
		await using (var control = _db.Request(AdminUser))
		{
			var scope = control.ServiceProvider.GetRequiredService<IRecordScope>();
			await scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, new RecordRef("Row", 1), About(OtherEmployee));
		}

		await using var request = _db.Request(AdminUser, HttpMethods.Get, Agent);
		var preview = request.ServiceProvider.GetRequiredService<IRecordScope>();

		await preview.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, new RecordRef("Row", 1), About(AdminEmployee));
		await Assert.ThrowsAsync<NotFoundException>(() =>
			preview.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, new RecordRef("Row", 2), About(OtherEmployee)));

		var rows = new[] { About(AdminEmployee), About(OtherEmployee), About(LeadEmployee) }.AsQueryable();
		var visible = await preview.ApplyAsync(rows, ScopePolicies.EmployeeRecord, r => r.SubjectEmployeeId);
		Assert.Equal([AdminEmployee], visible.Select(r => r.SubjectEmployeeId));
	}

	// ---- Admin as HR ------------------------------------------------------------------------

	[Fact]
	public async Task Preview_AdminAsHr_GetsHrGrants_AndHrMenusWithinReal()
	{
		var resolved = await ResolveAsync(AdminUser, Hr);

		Assert.Equal([Hr], resolved.Codes);
		Assert.Equal(["coaching.view", "hr.reports"], resolved.Permissions);
		Assert.Equal(["Dashboard"], MenuNames(resolved.Menus));
		Assert.Equal(new AccessPreview(Hr, true), resolved.Preview);
	}

	[Fact]
	public async Task ADR0006_Preview_AdminAsHr_ReachesNothingInEmployeeRecord_WhileDecision2IsD2()
	{
		// BR-PEV-011 / decision #2 = D2: HR sees SFR3 Performance Evaluation only, so the HR preview of
		// another module shows only the Admin's own records. (HR's view-only SFR3 reach is pinned in
		// PerformanceEvaluationScopeTests: an Admin previewing HR holds exactly [HR_PERSONNEL] there too.)
		await using var request = _db.Request(AdminUser, HttpMethods.Get, Hr);
		var scope = request.ServiceProvider.GetRequiredService<IRecordScope>();
		var policy = ScopePolicies.EmployeeRecord;
		var other = About(OtherEmployee);

		var hidden = await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanViewAsync(policy, new RecordRef("Row", 2), other));
		Assert.Equal(new RecordRef("Row", 2).NotFound().Message, hidden.Message);
		await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanEditAsync(policy, new RecordRef("Row", 2), other));
		await Assert.ThrowsAsync<NotFoundException>(() => scope.EnsureCanCreateAboutAsync(policy, OtherEmployee));
		await scope.EnsureCanViewAsync(policy, new RecordRef("Row", 1), About(AdminEmployee));

		var rows = new[] { About(AdminEmployee), About(OtherEmployee), About(LeadEmployee) }.AsQueryable();
		var visible = await scope.ApplyAsync(rows, policy, r => r.SubjectEmployeeId);
		Assert.Equal([AdminEmployee], visible.Select(r => r.SubjectEmployeeId));
	}

	// ---- Payload ----------------------------------------------------------------------------

	[Fact]
	public async Task Preview_Payload_WithoutAPreview()
	{
		var admin = await ResolveAsync(AdminUser);
		Assert.Null(admin.User.Preview);
		Assert.True(admin.User.CanPreview);
		Assert.Equal([AccessTypeCodes.Admin], admin.User.AccessTypes);
		Assert.Null(admin.Menus.Preview);
		Assert.True(admin.Menus.CanPreview);

		var lead = await ResolveAsync(LeadUser, Agent);
		Assert.Null(lead.User.Preview);
		Assert.False(lead.User.CanPreview);
		Assert.Null(lead.Menus.Preview);
		Assert.False(lead.Menus.CanPreview);
	}

	[Fact]
	public async Task Preview_Payload_WithAPreview_IdentityUnchanged_AccessIsTheEffectiveOne()
	{
		var resolved = await ResolveAsync(AdminUser, Agent);

		Assert.Equal(Agent, resolved.User.Preview);
		Assert.True(resolved.User.CanPreview);
		Assert.Equal([Agent], resolved.User.AccessTypes);
		Assert.Equal(["coaching.view"], resolved.User.Permissions);
		Assert.Equal("Agent", resolved.User.AccessType); // the header shows the previewed role
		Assert.Equal(AdminUser, resolved.User.UserId);
		Assert.Equal(AdminEmployee, resolved.User.ReferenceId);
		Assert.Equal(Agent, resolved.Menus.Preview);
		Assert.True(resolved.Menus.CanPreview);
		Assert.Equal([Agent], resolved.Menus.AccessTypes);
	}

	[Fact]
	public void Preview_Payload_SerialisesPreviewNullExplicitly_UnderTheApiJsonOptions()
	{
		// The options AddWebServer configures for MVC: camelCase and WhenWritingNull.
		var options = new JsonSerializerOptions
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
		};

		var user = JsonSerializer.Serialize(new UserDto(), options);
		Assert.Contains("\"preview\":null", user);
		Assert.Contains("\"canPreview\":false", user);

		var menus = JsonSerializer.Serialize(new UserMenusDto([], [], null, false), options);
		Assert.Contains("\"preview\":null", menus);
		Assert.Contains("\"canPreview\":false", menus);

		var previewing = JsonSerializer.Serialize(new UserMenusDto([Agent], [], Agent, true), options);
		Assert.Contains("\"preview\":\"AGENT\"", previewing);
		Assert.Contains("\"canPreview\":true", previewing);
	}

	// ---- Logging ----------------------------------------------------------------------------

	private IReadOnlyList<LogEntry> PreviewLogs() =>
		_db.Logs.Entries.Where(e => e.Category == typeof(PreviewContext).FullName).ToList();

	[Fact]
	public async Task Preview_UnknownValueFromAnAdmin_IsLoggedAtInformation_LengthOnly()
	{
		var hostile = "EVIL\r\nFAKE LOG LINE " + new string('x', 500);

		await ResolveAsync(AdminUser, hostile);

		var entry = Assert.Single(PreviewLogs(), e => e.Level == LogLevel.Information);
		// Nothing of the value is echoed, only its length.
		Assert.DoesNotContain("EVIL", entry.Message);
		Assert.DoesNotContain("FAKE", entry.Message);
		Assert.DoesNotContain("xx", entry.Message);
		Assert.DoesNotContain("\n", entry.Message);
		Assert.Contains(hostile.Length.ToString(), entry.Message);
		Assert.True(entry.Message.Length < 120, entry.Message);
		Assert.DoesNotContain(PreviewLogs(), e => e.Level > LogLevel.Information);
	}

	[Fact]
	public async Task Preview_HeaderFromANonAdmin_LogsNothingAboveDebug()
	{
		await ResolveAsync(LeadUser, "garbage" + new string('x', 300));
		await ResolveAsync(LeadUser, Agent);

		Assert.DoesNotContain(PreviewLogs(), e => e.Level > LogLevel.Debug);
	}

	// ---- Read-only --------------------------------------------------------------------------

	private sealed record Sent(bool ActionRan, int Status, string Body);

	/// <summary>The real ExceptionHandlingMiddleware around the real PreviewReadOnlyMiddleware.</summary>
	private async Task<Sent> SendAsync(int userId, string method, string[] preview, RequestDelegate? action = null,
		params object[] endpointMetadata)
	{
		await using var request = _db.Request(userId, method, preview);
		var context = AppSchemaDb.HttpContextOf(request);
		context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(endpointMetadata), "test endpoint"));
		var ran = false;
		var terminal = action ?? (c => { c.Response.StatusCode = StatusCodes.Status200OK; return Task.CompletedTask; });

		var readOnly = new PreviewReadOnlyMiddleware(c => { ran = true; return terminal(c); });
		var pipeline = new ExceptionHandlingMiddleware(
			c => readOnly.InvokeAsync(c, request.ServiceProvider.GetRequiredService<ICurrentUser>()),
			NullLogger<ExceptionHandlingMiddleware>.Instance);

		await pipeline.InvokeAsync(context);

		context.Response.Body.Position = 0;
		return new Sent(ran, context.Response.StatusCode, await new StreamReader(context.Response.Body).ReadToEndAsync());
	}

	[Theory]
	[InlineData("POST", Agent)]
	[InlineData("PUT", Agent)]
	[InlineData("PATCH", Agent)]
	[InlineData("DELETE", Agent)]
	[InlineData("POST", Hr)]
	[InlineData("DELETE", Hr)]
	public async Task Preview_Writes_Are409ReadOnly_AndTheActionNeverRuns(string method, string code)
	{
		var sent = await SendAsync(AdminUser, method, [code]);

		Assert.False(sent.ActionRan);
		Assert.Equal(StatusCodes.Status409Conflict, sent.Status);
		using var json = JsonDocument.Parse(sent.Body);
		Assert.False(json.RootElement.GetProperty("isSuccess").GetBoolean());
		Assert.Equal("Preview is read-only", json.RootElement.GetProperty("message").GetString());
	}

	[Fact]
	public async Task Preview_WriteBlock_EnvelopeMatchesAnyOther409()
	{
		var blocked = await SendAsync(AdminUser, HttpMethods.Post, [Agent]);
		var ordinary = await SendAsync(AdminUser, HttpMethods.Post, [],
			_ => throw new ConflictException(AccessPreview.ReadOnlyMessage));

		Assert.Equal(ordinary.Status, blocked.Status);
		Assert.Equal(ordinary.Body, blocked.Body);
	}

	[Theory]
	[InlineData("GET")]
	[InlineData("HEAD")]
	[InlineData("OPTIONS")]
	[InlineData("get")]
	public async Task Preview_Reads_PassThrough(string method)
	{
		var sent = await SendAsync(AdminUser, method, [Agent]);

		Assert.True(sent.ActionRan);
		Assert.Equal(StatusCodes.Status200OK, sent.Status);
	}

	[Theory]
	[InlineData("POST")]
	[InlineData("PUT")]
	[InlineData("DELETE")]
	public async Task Preview_HeaderFromANonAdmin_NeverTriggersTheWriteBlock(string method)
	{
		var sent = await SendAsync(LeadUser, method, [Agent]);

		Assert.True(sent.ActionRan);
		Assert.Equal(StatusCodes.Status200OK, sent.Status);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("agent")]
	[InlineData("ADMIN")]
	public async Task Preview_AdminWritesWithoutAnHonouredPreview_PassThrough(string? preview)
	{
		var sent = await SendAsync(AdminUser, HttpMethods.Post, preview is null ? [] : [preview]);

		Assert.True(sent.ActionRan);
		Assert.Equal(StatusCodes.Status200OK, sent.Status);
	}

	[Theory]
	[InlineData(Agent)]
	[InlineData(Hr)]
	public async Task Preview_PostToAReadDuringPreviewEndpoint_PassesThrough(string code)
	{
		var sent = await SendAsync(AdminUser, HttpMethods.Post, [code], null, new ReadDuringPreviewAttribute());

		Assert.True(sent.ActionRan);
		Assert.Equal(StatusCodes.Status200OK, sent.Status);
	}

	[Theory]
	[InlineData("POST")]
	[InlineData("PUT")]
	[InlineData("DELETE")]
	public async Task Preview_WriteToAnEndpointWithoutTheMarker_Is409_WhateverElseItCarries(string method)
	{
		// Endpoint metadata other than the marker (route, permission, HttpPost...) never opens a write.
		var sent = await SendAsync(AdminUser, method, [Agent], null,
			new HasPermissionAttribute("systemsettings.view"), new Microsoft.AspNetCore.Mvc.HttpPostAttribute("table"));

		Assert.False(sent.ActionRan);
		Assert.Equal(StatusCodes.Status409Conflict, sent.Status);
	}

	[Fact]
	public async Task Preview_WriteWithNoEndpointMatched_Is409()
	{
		await using var request = _db.Request(AdminUser, HttpMethods.Post, Agent);
		var context = AppSchemaDb.HttpContextOf(request);
		var ran = false;
		var readOnly = new PreviewReadOnlyMiddleware(_ => { ran = true; return Task.CompletedTask; });

		var thrown = await Assert.ThrowsAsync<ConflictException>(() =>
			readOnly.InvokeAsync(context, request.ServiceProvider.GetRequiredService<ICurrentUser>()));

		Assert.Equal(AccessPreview.ReadOnlyMessage, thrown.Message);
		Assert.False(ran);
	}
}
