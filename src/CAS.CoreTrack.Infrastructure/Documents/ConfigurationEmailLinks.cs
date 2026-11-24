using CAS.CoreTrack.Application.Common.Documents;
using Microsoft.Extensions.Configuration;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// <see cref="IEmailLinks"/> from configuration <c>Email:AppUrl</c> (empty in committed settings, filled per
/// environment). Anything other than an absolute http/https URL counts as not configured.
/// </summary>
public sealed class ConfigurationEmailLinks(IConfiguration configuration) : IEmailLinks
{
	public const string AppUrlKey = "Email:AppUrl";

	public string? AppUrl =>
		Uri.TryCreate(configuration[AppUrlKey]?.Trim(), UriKind.Absolute, out var uri)
		&& (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
			? uri.AbsoluteUri
			: null;
}
