using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;
using System.Globalization;
using System.Text.RegularExpressions;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// The Ops Portal's email layout, copied unchanged from <c>email_template/EmailTemplate.html</c> and
/// embedded in this assembly, so no file path or content root is involved. Placeholders as the old
/// <c>ScorecardDocumentHelper</c> fills them: [EmailTo], [Subject], [EmailBody].
/// </summary>
public sealed partial class HtmlEmailTemplate(IDateTimeProvider clock) : IEmailTemplate
{
	public const string ResourceName = "CAS.CoreTrack.Infrastructure.Documents.Templates.EmailTemplate.html";

	private static readonly Lazy<string> Layout = new(Load);

	// One pass over the layout only: text a caller supplies (a body that mentions "[Year]", say) is never re-scanned.
	public string Render(string preheader, string heading, string bodyHtml) =>
		TokenRegex().Replace(Layout.Value, m => m.Groups[1].Value switch
		{
			"EmailTo" => preheader,
			"Subject" => heading,
			"EmailBody" => bodyHtml,
			// The old layout filled the year with a script, which email clients strip; fill it here instead.
			_ => clock.Now.Year.ToString(CultureInfo.InvariantCulture),
		});

	[GeneratedRegex(@"\[(EmailTo|Subject|EmailBody|Year)\]")]
	private static partial Regex TokenRegex();

	private static string Load()
	{
		using var stream = typeof(HtmlEmailTemplate).Assembly.GetManifestResourceStream(ResourceName)
			?? throw new InvalidOperationException($"Embedded email template '{ResourceName}' is missing.");
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}
}
