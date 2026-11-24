using CAS.CoreTrack.Infrastructure.Documents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>SEC L3: the CoreTrack link in emails is https; plain http only in Development.</summary>
public sealed class ConfigurationEmailLinksTests
{
	private static string? AppUrl(string? configured, string environment)
	{
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { [ConfigurationEmailLinks.AppUrlKey] = configured })
			.Build();
		var host = Substitute.For<IHostEnvironment>();
		host.EnvironmentName.Returns(environment);
		return new ConfigurationEmailLinks(configuration, host).AppUrl;
	}

	[Theory]
	[InlineData("Production")]
	[InlineData("Development")]
	public void SEC_L3_https_is_the_link(string environment) =>
		Assert.Equal("https://coretrack.corp.test/cas/coretrack/", AppUrl(" https://coretrack.corp.test/cas/coretrack/ ", environment));

	[Theory]
	[InlineData("Production")]
	[InlineData("Staging")]
	public void SEC_L3_http_outside_development_is_not_configured(string environment) =>
		Assert.Null(AppUrl("http://coretrack.corp.test/", environment));

	[Fact]
	public void SEC_L3_http_is_allowed_in_development() =>
		Assert.Equal("http://localhost:5173/", AppUrl("http://localhost:5173/", "Development"));

	[Theory]
	[InlineData("javascript:alert(1)")]
	[InlineData("ftp://coretrack.corp.test/")]
	[InlineData("/relative/path")]
	[InlineData("")]
	[InlineData(null)]
	public void SEC_L3_anything_else_is_not_configured(string? configured) =>
		Assert.Null(AppUrl(configured, "Development"));
}
