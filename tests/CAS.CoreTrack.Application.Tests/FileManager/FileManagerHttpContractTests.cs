using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.FileManager;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.FileManager;

/// <summary>
/// The REAL host (Program.cs, filters, model binding, the validation filter) with the File Manager services and the
/// caller substituted: the response headers of view / download (BR-FMG-004, ruling R15), the multipart upload contract,
/// and the 403 of a missing permission (BR-FMG-001).
/// </summary>
public sealed class FileManagerHttpContractTests : IClassFixture<FileManagerHttpContractTests.App>
{
	private readonly App _app;

	public FileManagerHttpContractTests(App app)
	{
		_app = app;
		_app.Service.ClearReceivedCalls();
		_app.Granted = null;
	}

	private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? content = null)
	{
		using var client = _app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
		var message = new HttpRequestMessage(method, path) { Content = content };
		message.Headers.Add(TestAuth.UserHeader, "1");
		return await client.SendAsync(message);
	}

	[Fact]
	public async Task BR_FMG_004_inline_view_is_sandboxed_and_nosniff()
	{
		_app.Files.ViewAsync(7, Arg.Any<CancellationToken>())
			.Returns(_ => new FileManagerFileContent(new MemoryStream(FileManagerDb.PdfBytes), "application/pdf", "report.pdf", Inline: true));

		using var response = await SendAsync(HttpMethod.Get, "/api/file-manager/files/7/view");

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal("inline", response.Content.Headers.ContentDisposition!.DispositionType);
		Assert.Equal("report.pdf", response.Content.Headers.ContentDisposition.FileNameStar);
		Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
		Assert.Equal("sandbox", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
		Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
		Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
	}

	[Fact]
	public async Task BR_FMG_004_a_non_inline_view_is_an_attachment()
	{
		_app.Files.ViewAsync(8, Arg.Any<CancellationToken>())
			.Returns(_ => new FileManagerFileContent(new MemoryStream("<svg/>"u8.ToArray()), "image/svg+xml", "logo.svg", Inline: false));

		using var response = await SendAsync(HttpMethod.Get, "/api/file-manager/files/8/view");

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
		Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
		Assert.False(response.Headers.Contains("Content-Security-Policy"));
	}

	[Fact]
	public async Task BR_FMG_004_download_is_an_attachment_under_the_cleaned_name()
	{
		_app.Files.DownloadAsync(9, Arg.Any<CancellationToken>())
			.Returns(_ => new FileManagerFileContent(new MemoryStream(FileManagerDb.PdfBytes), "application/pdf", "Hand book.pdf", Inline: false));

		using var response = await SendAsync(HttpMethod.Get, "/api/file-manager/files/9/download");

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		var disposition = response.Content.Headers.ContentDisposition!;
		Assert.Equal("attachment", disposition.DispositionType);
		Assert.Equal("Hand book.pdf", disposition.FileNameStar ?? disposition.FileName?.Trim('"'));
		Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
		Assert.Equal(FileManagerDb.PdfBytes, await response.Content.ReadAsByteArrayAsync());
	}

	[Fact]
	public async Task Upload_binds_the_folder_and_every_file()
	{
		UploadFileManagerFilesRequest? seen = null;
		List<(string Name, int Length)> files = [];
		_app.Service.UploadAsync(Arg.Any<UploadFileManagerFilesRequest>(), Arg.Any<IReadOnlyList<FileUpload>>(), Arg.Any<CancellationToken>())
			.Returns(call =>
			{
				seen = call.Arg<UploadFileManagerFilesRequest>();
				foreach (var upload in call.Arg<IReadOnlyList<FileUpload>>())
				{
					using var stream = upload.Open();
					using var copy = new MemoryStream();
					stream.CopyTo(copy);
					files.Add((upload.FileName, (int)copy.Length));
				}
				return ApiResponses.Ok(new List<FileManagerFileItemDto>());
			});

		using var form = new MultipartFormDataContent { { new StringContent("12"), "FolderId" } };
		var pdf = new ByteArrayContent(FileManagerDb.PdfBytes);
		pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
		form.Add(pdf, "files", "a.pdf");
		var png = new ByteArrayContent(FileManagerDb.PngBytes);
		png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
		form.Add(png, "files", "b.png");

		using var response = await SendAsync(HttpMethod.Post, "/api/file-manager/files", form);

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		Assert.Equal(12, seen!.FolderId);
		Assert.Equal([("a.pdf", FileManagerDb.PdfBytes.Length), ("b.png", FileManagerDb.PngBytes.Length)], files);
	}

	[Fact]
	public async Task BR_FMG_002_invalid_folder_name_is_400_before_the_service()
	{
		using var response = await SendAsync(HttpMethod.Post, "/api/file-manager/folders",
			JsonContent.Create(new { name = "a/b" }));

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		await _app.Service.DidNotReceiveWithAnyArgs().CreateFolderAsync(default!, default);
	}

	[Fact]
	public async Task BR_FMG_001_missing_permission_is_403()
	{
		_app.Granted = ["filemanager.view"];

		using var response = await SendAsync(HttpMethod.Delete, "/api/file-manager/files/3");

		Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
		await _app.Service.DidNotReceiveWithAnyArgs().DeleteFileAsync(default, default);
	}

	/// <summary>The production host with the File Manager services and the caller swapped.</summary>
	public sealed class App : WebApplicationFactory<Program>
	{
		private readonly string _contentRoot = Directory.CreateTempSubdirectory("coretrack-fmg-binding-").FullName;

		public IFileManagerService Service { get; } = Substitute.For<IFileManagerService>();

		public IFileManagerFileService Files { get; } = Substitute.For<IFileManagerFileService>();

		/// <summary>Null = every permission.</summary>
		public string[]? Granted { get; set; }

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			// As PolicyHttpContractTests: no appsettings files are read and no database is ever connected to.
			builder.UseContentRoot(_contentRoot);
			builder.UseEnvironment("Development");
			builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=unused.invalid;Database=unused");
			builder.UseSetting("ConnectionStrings:CoreTrack", "Server=unused.invalid;Database=unused");

			builder.ConfigureTestServices(services =>
			{
				var user = Substitute.For<ICurrentUser>();
				user.HasPermissionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
					.Returns(c => ValueTask.FromResult(Granted is null || Granted.Contains(c.Arg<string>())));
				services.RemoveAll<ICurrentUser>();
				services.AddScoped(_ => user);
				services.RemoveAll<IFileManagerService>();
				services.AddScoped(_ => Service);
				services.RemoveAll<IFileManagerFileService>();
				services.AddScoped(_ => Files);
				services.RemoveAll<IFileManagerTrashService>();
				services.AddScoped(_ => Substitute.For<IFileManagerTrashService>());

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
