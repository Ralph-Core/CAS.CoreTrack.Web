using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Infrastructure.Identity;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using CAS.CoreTrack.Infrastructure.Persistence.Interceptors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// The REAL host: Program.cs, AddApplication/AddInfrastructure/AddWebServer and UseWebServerPipeline,
/// with only three things swapped: the CoreTrack DbContext points at the SQLite app tables, the
/// bearer scheme is replaced by a header-driven test scheme, and the content root is an empty
/// folder (no appsettings files, so no developer connection string or log sink is ever read).
/// Proves the preview write block is wired into the production pipeline in the right place.
/// </summary>
public sealed class PreviewPipelineSmokeTests : IClassFixture<PreviewPipelineSmokeTests.App>, IDisposable
{
	private const int AdminUser = 100, LeadUser = 300;
	private const string Agent = AccessTypeCodes.Agent, Hr = AccessTypeCodes.HrPersonnel;

	private readonly App _app;
	private readonly HttpClient _client;

	public PreviewPipelineSmokeTests(App app)
	{
		_app = app;
		_client = app.CreateClient(new WebApplicationFactoryClientOptions
		{
			BaseAddress = new Uri("https://localhost"),
			AllowAutoRedirect = false
		});
	}

	public void Dispose() => _client.Dispose();

	private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, int userId, string? preview,
		object? body = null)
	{
		var message = new HttpRequestMessage(method, path);
		message.Headers.Add(TestAuth.UserHeader, userId.ToString());
		if (preview is not null) message.Headers.Add(PreviewContext.HeaderName, preview);
		if (body is not null) message.Content = JsonContent.Create(body);
		return await _client.SendAsync(message);
	}

	private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
		JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

	[Theory]
	[InlineData(Agent)]
	[InlineData(Hr)]
	public async Task Preview_RealPipeline_PostToAWriteEndpoint_Is409ReadOnly(string preview)
	{
		// An invalid body on purpose: the 409 must come before model binding and validation.
		var response = await SendAsync(HttpMethod.Post, "/api/system-menus", AdminUser, preview, new { });

		Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
		var json = await JsonAsync(response);
		Assert.False(json.GetProperty("isSuccess").GetBoolean());
		Assert.Equal("Preview is read-only", json.GetProperty("message").GetString());
	}

	[Theory]
	[InlineData("PUT", "/api/system-menus/1")]
	[InlineData("DELETE", "/api/system-menus/1")]
	public async Task Preview_RealPipeline_PutAndDelete_Are409ReadOnly(string method, string path)
	{
		var response = await SendAsync(new HttpMethod(method), path, AdminUser, Agent, method == "PUT" ? new { } : null);

		Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
		Assert.Equal("Preview is read-only", (await JsonAsync(response)).GetProperty("message").GetString());
	}

	[Theory]
	[InlineData(Agent)]
	[InlineData(Hr)]
	public async Task Preview_RealPipeline_PostToATableEndpoint_IsNotBlocked(string preview)
	{
		var response = await SendAsync(HttpMethod.Post, "/api/system-menus/table", AdminUser, preview,
			new { draw = 1, start = 0, length = 10 });

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.True((await JsonAsync(response)).GetProperty("isSuccess").GetBoolean());
	}

	[Fact]
	public async Task Preview_RealPipeline_WithoutAPreview_TheWriteReachesTheAction()
	{
		// Same invalid body, no preview: validation answers, so the request got past the block.
		var response = await SendAsync(HttpMethod.Post, "/api/system-menus", AdminUser, preview: null, new { });

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
	}

	[Fact]
	public async Task Preview_RealPipeline_HeaderFromANonAdmin_NeverTriggersTheWriteBlock()
	{
		// The Team Lead lacks systemsettings.create: the permission filter answers, not the preview block.
		var response = await SendAsync(HttpMethod.Post, "/api/system-menus", LeadUser, Agent, new { });

		Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
	}

	[Fact]
	public async Task Preview_RealPipeline_UserMenusCarriesThePreview()
	{
		var previewing = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/authentication/user_menus", AdminUser, Agent));
		Assert.Equal(Agent, previewing.GetProperty("data").GetProperty("preview").GetString());
		Assert.True(previewing.GetProperty("data").GetProperty("canPreview").GetBoolean());
		Assert.Equal(Agent, previewing.GetProperty("data").GetProperty("accessTypes")[0].GetString());

		var plain = await JsonAsync(await SendAsync(HttpMethod.Get, "/api/authentication/user_menus", AdminUser, null));
		Assert.Equal(JsonValueKind.Null, plain.GetProperty("data").GetProperty("preview").ValueKind);
	}

	[Fact]
	public async Task Preview_RealPipeline_AnonymousWriteIs401_NotTheBlock()
	{
		var response = await _client.PostAsJsonAsync("/api/system-menus", new { });

		Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
	}

	/// <summary>The production host with the database and the bearer scheme swapped.</summary>
	public sealed class App : WebApplicationFactory<Program>
	{
		private readonly string _contentRoot = Directory.CreateTempSubdirectory("coretrack-smoke-").FullName;

		public AppSchemaDb Db { get; } = new();

		public App()
		{
			Db.Type(1, AccessTypeCodes.Admin, order: 1, name: "Admin");
			Db.Type(4, Hr, order: 4, name: "HR Personnel");
			Db.Type(7, AccessTypeCodes.TeamLead, order: 7, name: "Team Lead");
			Db.Type(8, Agent, order: 8, name: "Agent");
			Db.Permission(1, "systemsettings.view");
			Db.Permission(2, "systemsettings.create");
			Db.Permission(3, "systemsettings.edit");
			Db.Permission(4, "systemsettings.delete");
			foreach (var p in new[] { 1, 2, 3, 4 }) Db.GrantPermission(1, p);
			// The previewed types may view (so the table read is reachable) and, to prove the block
			// does not depend on missing permissions, may even write.
			foreach (var type in new[] { 4, 8 })
				foreach (var p in new[] { 1, 2, 3, 4 }) Db.GrantPermission(type, p);
			Db.GrantPermission(7, 1);
			Db.Menu(1, "Dashboard", 1);
			foreach (var type in new[] { 1, 4, 7, 8 }) Db.GrantMenu(type, 1);
			Db.ClientLogin(AdminUser, referenceId: 55);
			Db.Access(AdminUser, 1);
			Db.ClientLogin(LeadUser, referenceId: 56);
			Db.Access(LeadUser, 7);
		}

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			// Empty content root: no appsettings*.json is read, so neither a developer's connection
			// string nor the Serilog file sink is used. Development keeps the encrypted
			// connection lookup away (ConnectionStrings:CoreTrack override); neither value is ever
			// connected to, because the CoreTrack DbContext is replaced below.
			builder.UseContentRoot(_contentRoot);
			builder.UseEnvironment("Development");
			builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=unused.invalid;Database=unused");
			builder.UseSetting("ConnectionStrings:CoreTrack", "Server=unused.invalid;Database=unused");

			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<CurrentApplicationDbContext>>();
				services.RemoveAll<IDbContextOptionsConfiguration<CurrentApplicationDbContext>>();
				services.AddDbContext<CurrentApplicationDbContext>((sp, options) => options
					.UseSqlite(Db.Connection)
					.AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>()));

				services.AddAuthentication(TestAuth.SchemeName)
					.AddScheme<AuthenticationSchemeOptions, TestAuth>(TestAuth.SchemeName, _ => { });
			});
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			if (!disposing) return;
			Db.Dispose();
			try { Directory.Delete(_contentRoot, recursive: true); } catch (IOException) { }
		}
	}

	/// <summary>Signs the request in as the user id in <see cref="UserHeader"/>; no header = anonymous.</summary>
	private sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
		: AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
	{
		public const string SchemeName = "Test";
		public const string UserHeader = "X-Test-User";

		protected override Task<AuthenticateResult> HandleAuthenticateAsync()
		{
			if (!Request.Headers.TryGetValue(UserHeader, out var id)) return Task.FromResult(AuthenticateResult.NoResult());

			var identity = new ClaimsIdentity([new Claim("user_id", id.ToString())], SchemeName);
			return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
		}
	}
}
