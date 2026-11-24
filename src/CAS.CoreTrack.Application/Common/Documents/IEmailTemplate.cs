namespace CAS.CoreTrack.Application.Common.Documents;

/// <summary>
/// The shared HTML email layout (the Ops Portal's <c>email_template/EmailTemplate.html</c>, copied into
/// Infrastructure). A module composes the body; the layout wraps it. Interface here so Application
/// never reads files and tests can fake it.
/// </summary>
public interface IEmailTemplate
{
	/// <param name="preheader">The hidden preview text ([EmailTo]); the old portal always used "Hi ".</param>
	/// <param name="heading">The heading under the logo ([Subject]), e.g. "SCORECARD ACKNOWLEDGEMENT".</param>
	/// <param name="bodyHtml">The body ([EmailBody]); the caller HTML-encodes any data it puts in it.</param>
	string Render(string preheader, string heading, string bodyHtml);
}
