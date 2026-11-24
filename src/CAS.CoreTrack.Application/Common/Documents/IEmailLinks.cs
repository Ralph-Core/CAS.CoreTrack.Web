namespace CAS.CoreTrack.Application.Common.Documents;

/// <summary>
/// The links an email may carry, from configuration (<c>Email:AppUrl</c>), never hardcoded in Application.
/// </summary>
public interface IEmailLinks
{
	/// <summary>
	/// The public address of CoreTrack (an absolute https URL; http only in Development), or null when it is
	/// not configured or not such a URL. A null link means the email leaves the link out rather than send a
	/// broken or insecure one.
	/// </summary>
	string? AppUrl { get; }
}
