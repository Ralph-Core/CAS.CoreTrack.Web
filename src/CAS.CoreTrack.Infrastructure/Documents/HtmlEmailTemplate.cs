using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;
using System.Globalization;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// The Ops Portal's email layout, copied unchanged from <c>email_template/EmailTemplate.html</c> and
/// embedded in this assembly, so no file path or content root is involved. Placeholders as the old
/// <c>ScorecardDocumentHelper</c> fills them: [EmailTo], [Subject], [EmailBody].
/// </summary>
public sealed class HtmlEmailTemplate(IDateTimeProvider clock) : IEmailTemplate
{
	public const string ResourceName = "CAS.CoreTrack.Infrastructure.Documents.Templates.EmailTemplate.html";

	private static readonly Lazy<string> Layout = new(Load);

	public string Render(string preheader, string heading, string bodyHtml) =>
		Layout.Value
			.Replace("[EmailTo]", preheader, StringComparison.Ordinal)
			.Replace("[Subject]", heading, StringComparison.Ordinal)
			.Replace("[EmailBody]", bodyHtml, StringComparison.Ordinal)
			// The old layout filled the year with a script, which email clients strip; fill it here instead.
			.Replace("[Year]", clock.Now.Year.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

	private static string Load()
	{
		using var stream = typeof(HtmlEmailTemplate).Assembly.GetManifestResourceStream(ResourceName)
			?? throw new InvalidOperationException($"Embedded email template '{ResourceName}' is missing.");
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}
}
