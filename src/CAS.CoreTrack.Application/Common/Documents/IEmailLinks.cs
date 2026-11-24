namespace CAS.CoreTrack.Application.Common.Documents;

/// <summary>
/// The links an email may carry, from configuration (<c>Email:AppUrl</c>), never hardcoded in Application.
/// </summary>
public interface IEmailLinks
{
	/// <summary>
	/// The public address of CoreTrack (an absolute http/https URL), or null when it is not configured or
	/// not a valid absolute URL. A null link means the email leaves the link out rather than send a broken one.
	/// </summary>
	string? AppUrl { get; }
}
