using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Coaching;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Coaching;

/// <summary>
/// The REAL host (Program.cs, filters, model binding, the validation filter) with the coaching services and the caller
/// substituted: proves the multipart contract Task 4's client posts (field names, the tick list, the files part, the
/// removed attachment ids) reaches the service as intended, and that the form request is validated like a JSON one.
/// </summary>
public sealed class CoachingMultipartBindingTests : IClassFixture<CoachingMultipartBindingTests.App>
{
	private const string Png = Records.TestPngs.DataUrl;
	private readonly App _app;

	public CoachingMultipartBindingTests(App app)
	{
		_app = app;
		_app.Service.ClearReceivedCalls();
	}

	private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, MultipartFormDataContent content)
	{
		using var client = _app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
		var message = new HttpRequestMessage(method, path) { Content = content };
		message.Headers.Add(TestAuth.UserHeader, "1");
		return await client.SendAsync(message);
	}

	private static void AddPdf(MultipartFormDataContent form, string name)
	{
		var file = new ByteArrayContent("%PDF-1.7 x"u8.ToArray());
		file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
		form.Add(file, "files", name);
	}

	[Fact]
	public async Task Create_binds_the_fields_the_ticks_and_the_files()
	{
		CreateCoachingRequest? seen = null;
		var files = new List<(string Name, int Length)>();
		_app.Service.CreateAsync(Arg.Any<CreateCoachingRequest>(), Arg.Any<IReadOnlyList<FileUpload>>(), Arg.Any<CancellationToken>())
			.Returns(call =>
			{
				seen = call.Arg<CreateCoachingRequest>();
				foreach (var upload in call.Arg<IReadOnlyList<FileUpload>>())
				{
					using var stream = upload.Open();
					using var copy = new MemoryStream();
					stream.CopyTo(copy);
					files.Add((upload.FileName, (int)copy.Length));
				}
				return ApiResponses.Ok(new CoachingDetailDto { Id = 7 });
			});

		using var form = new MultipartFormDataContent
		{
			{ new StringContent("10"), "EmployeeId" },
			{ new StringContent("19"), "DepartmentId" },
			{ new StringContent("1"), "Ticks[0].CategoryId" },
			{ new StringContent("5"), "Ticks[0].ItemId" },
			{ new StringContent("Late logins"), "Ticks[0].Specifics" },
			{ new StringContent("2"), "Ticks[1].CategoryId" },
			{ new StringContent("8"), "Ticks[1].ItemId" },
			{ new StringContent("<p>Concern</p>"), "PerfConcerns" },
			{ new StringContent("<p>Notes</p>"), "SupervisorNotes" },
			{ new StringContent(Png), "SupervisorSignature" }
		};
		AddPdf(form, "a.pdf");
		AddPdf(form, "b.pdf");

		var response = await SendAsync(HttpMethod.Post, "/api/coaching", form);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.NotNull(seen);
		Assert.Equal((10, 19, "<p>Concern</p>", "<p>Notes</p>", Png),
			(seen!.EmployeeId, seen.DepartmentId, seen.PerfConcerns, seen.SupervisorNotes, seen.SupervisorSignature));
		Assert.Equal([(1, 5, "Late logins"), (2, 8, (string?)null)], seen.Ticks!.Select(t => (t.CategoryId, t.ItemId, t.Specifics)));
		Assert.Equal([("a.pdf", 10), ("b.pdf", 10)], files);
	}

	[Fact]
	public async Task Create_is_validated_like_a_json_request()
	{
		using var form = new MultipartFormDataContent
		{
			{ new StringContent("10"), "EmployeeId" },
			{ new StringContent(Png), "SupervisorSignature" }
		};

		var response = await SendAsync(HttpMethod.Post, "/api/coaching", form);

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		var body = await response.Content.ReadAsStringAsync();
		Assert.Contains(CoachingMessages.PerfConcernsRequired, body);
		Assert.Contains(CoachingMessages.SupervisorNotesRequired, body);
		await _app.Service.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!, default);
	}

	[Fact]
	public async Task Update_binds_the_removed_attachment_ids_and_new_files()
	{
		UpdateCoachingRequest? seen = null;
		var count = -1;
		_app.Service.UpdateAsync(Arg.Any<int>(), Arg.Any<UpdateCoachingRequest>(), Arg.Any<IReadOnlyList<FileUpload>>(), Arg.Any<CancellationToken>())
			.Returns(call =>
			{
				seen = call.Arg<UpdateCoachingRequest>();
				count = call.Arg<IReadOnlyList<FileUpload>>().Count;
				return ApiResponses.Ok(new CoachingDetailDto { Id = call.Arg<int>() });
			});

		using var form = new MultipartFormDataContent
		{
			{ new StringContent("<p>Concern</p>"), "PerfConcerns" },
			{ new StringContent("<p>Notes</p>"), "SupervisorNotes" },
			{ new StringContent("3"), "RemovedAttachmentIds" },
			{ new StringContent("4"), "RemovedAttachmentIds" }
		};
		AddPdf(form, "c.pdf");

		var response = await SendAsync(HttpMethod.Put, "/api/coaching/7", form);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal([3, 4], seen!.RemovedAttachmentIds!);
		Assert.Empty(seen.Ticks ?? []);
		Assert.Equal(1, count);
	}

	[Fact]
	public async Task Attachment_download_is_an_attachment_with_its_name_and_nosniff()
	{
		var content = "%PDF-1.7 evidence"u8.ToArray();
		_app.Documents.GetAttachmentAsync(7, 3, Arg.Any<CancellationToken>())
			.Returns(new CoachingAttachmentFile(new MemoryStream(content), "Week 48 audit.pdf", CoachingPdfFile.ContentType));

		using var client = _app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
		using var message = new HttpRequestMessage(HttpMethod.Get, "/api/coaching/7/attachments/3");
		message.Headers.Add(TestAuth.UserHeader, "1");
		using var response = await client.SendAsync(message);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var disposition = response.Content.Headers.ContentDisposition!;
		Assert.StartsWith("attachment; filename=", disposition.ToString());
		Assert.Equal("Week 48 audit.pdf", disposition.FileNameStar ?? disposition.FileName?.Trim('"'));
		Assert.Equal(CoachingPdfFile.ContentType, response.Content.Headers.ContentType!.MediaType);
		Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
		Assert.Equal(content, await response.Content.ReadAsByteArrayAsync());
	}

	/// <summary>The production host with the coaching service, the document service and the caller swapped.</summary>
	public sealed class App : WebApplicationFactory<Program>
	{
		private readonly string _contentRoot = Directory.CreateTempSubdirectory("coretrack-cch-binding-").FullName;

		public ICoachingService Service { get; } = Substitute.For<ICoachingService>();

		public ICoachingDocumentService Documents { get; } = Substitute.For<ICoachingDocumentService>();

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			// As PreviewPipelineSmokeTests: no appsettings files are read and no database is ever connected to.
			builder.UseContentRoot(_contentRoot);
			builder.UseEnvironment("Development");
			builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=unused.invalid;Database=unused");
			builder.UseSetting("ConnectionStrings:CoreTrack", "Server=unused.invalid;Database=unused");

			builder.ConfigureTestServices(services =>
			{
				var user = Substitute.For<ICurrentUser>();
				user.HasPermissionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(true));
				services.RemoveAll<ICurrentUser>();
				services.AddScoped(_ => user);
				services.RemoveAll<ICoachingService>();
				services.AddScoped(_ => Service);
				services.RemoveAll<ICoachingDocumentService>();
				services.AddScoped(_ => Documents);

				services.AddAuthentication(TestAuth.SchemeName)
					.AddScheme<AuthenticationSchemeOptions, TestAuth>(TestAuth.SchemeName, _ => { });
			});
		}

		protected override void Dispose(bool disposing)
		{
			base.Dispose(disposing);
			if (!disposing) return;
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
