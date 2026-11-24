using CAS.CoreTrack.Application.Common.Documents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// <see cref="IEmailLinks"/> from configuration <c>Email:AppUrl</c> (empty in committed settings, filled per
/// environment). SEC L3: only an absolute https URL counts; plain http only in Development (a local
/// client). Anything else counts as not configured, so the email leaves the link out.
/// </summary>
public sealed class ConfigurationEmailLinks(IConfiguration configuration, IHostEnvironment environment) : IEmailLinks
{
	public const string AppUrlKey = "Email:AppUrl";

	public string? AppUrl =>
		Uri.TryCreate(configuration[AppUrlKey]?.Trim(), UriKind.Absolute, out var uri)
		&& (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && environment.IsDevelopment()))
			? uri.AbsoluteUri
			: null;
}
