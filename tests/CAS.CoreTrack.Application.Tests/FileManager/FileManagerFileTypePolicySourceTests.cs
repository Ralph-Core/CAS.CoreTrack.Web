using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Features.FileManager;
using CAS.CoreTrack.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.FileManager;

/// <summary>Ruling R14: the File Manager allow-list over fmg.AllowedFileTypes, registered in place of the deny-all default.</summary>
public sealed class FileManagerFileTypePolicySourceTests : IDisposable
{
	private readonly FileManagerDb _fmg = new();

	public void Dispose() => _fmg.Dispose();

	[Fact]
	public async Task BR_FMG_002_ActiveRows_DotStripped_Lowercase_MegabytesToBytes()
	{
		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET IsActive = 0 WHERE Extension = '.gif'");
		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET MaxSizeMb = NULL WHERE Extension = '.csv'");
		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET Extension = '.TXT' WHERE Extension = '.txt'");

		var types = await _fmg.As(sp => sp.GetRequiredService<IFileTypePolicySource>().GetFileManagerTypesAsync());

		Assert.DoesNotContain(types, t => t.Extension == "gif");
		Assert.Contains(new AllowedFileType("txt", 10L * 1024 * 1024), types);
		Assert.Contains(new AllowedFileType("pdf", 50L * 1024 * 1024), types);
		Assert.Contains(new AllowedFileType("csv", null), types);
		// The table lists mp4; the store (FileContentCheck) refuses it, not this source.
		Assert.Contains(types, t => t.Extension == "mp4");
	}

	[Fact]
	public void AddInfrastructure_registers_the_fmg_source_not_the_deny_all_default()
	{
		var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
		{
			["ConnectionStrings:DefaultConnection"] = "Server=unused;Database=unused",
			["ConnectionStrings:CoreTrack"] = "Server=unused;Database=unused",
			["Files:Root"] = Path.Combine(Path.GetTempPath(), "ct-fmg-di")
		}).Build();
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns("Development");
		var services = new ServiceCollection();
		services.AddInfrastructure(configuration, environment);

		var registration = Assert.Single(services, d => d.ServiceType == typeof(IFileTypePolicySource));
		Assert.Equal(typeof(FileManagerFileTypePolicySource), registration.ImplementationType);
		Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
	}
}
