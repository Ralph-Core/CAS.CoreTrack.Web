using System.Globalization;
using System.Text;
using System.Xml;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>
/// Stamps a stored policy .docx in memory (ruling R7, BR-POL-003; Infrastructure, OpenXML in Task 3b). It never writes
/// to disk and never decides who sees what: the service has checked access and built the <see cref="PolicyStampModel"/>.
/// </summary>
public interface IPolicyDocumentStamper
{
	/// <summary>
	/// Each <see cref="PolicyStampModel.Fills"/> placeholder becomes its signature image (150 x 50 px box, aspect kept;
	/// PNG / JPEG data URLs only, else that slot is blanked, never an error) followed by its caption; each
	/// <see cref="PolicyStampModel.Blanks"/> placeholder is removed; any other text is left as it is.
	/// </summary>
	/// <returns>The stamped .docx bytes.</returns>
	Task<byte[]> StampAsync(Stream template, PolicyStampModel model, CancellationToken ct = default);
}

/// <summary>
/// The package check a policy .docx passes before it is kept (upload) and before every stamp (security audit H1, H2, M1,
/// L1; final review I2). Infrastructure reads the ZIP and its XML with hard limits and never through the OpenXML SDK, so
/// a hostile file is refused instead of exhausting memory or the stack. Refused at upload = 400 keyed <c>File</c>;
/// refused at stamp = 409 <see cref="PolicyMessages.CannotDisplay"/>.
/// </summary>
public interface IPolicyDocumentInspector
{
	/// <summary>Reads <paramref name="package"/> (not rewound afterwards) and says whether it may be stored and stamped.</summary>
	Task<PolicyPackageVerdict> InspectAsync(Stream package, CancellationToken ct = default);
}

/// <param name="Usable">The package may be stored and stamped.</param>
/// <param name="Reason">Why not, as a fixed phrase for the logs (never content, names or paths); null when usable.</param>
public sealed record PolicyPackageVerdict(bool Usable, string? Reason)
{
	public static readonly PolicyPackageVerdict Accepted = new(true, null);

	public static PolicyPackageVerdict Refused(string reason) => new(false, reason);
}

/// <summary>What to put where in one copy of a document (ruling R7).</summary>
/// <param name="Fills">Placeholder (e.g. <c>{EmployeeSignature}</c>) → signature and caption.</param>
/// <param name="Blanks">Known placeholders with nothing to put in them.</param>
public sealed record PolicyStampModel(IReadOnlyList<PolicyStampFill> Fills, IReadOnlyList<string> Blanks);

/// <param name="Caption">"First Last / MMMM dd, yyyy hh:mm:ss tt" (old PolicyDocumentHelper.cs:78,175).</param>
public sealed record PolicyStampFill(string Placeholder, string SignatureDataUrl, string Caption);

/// <summary>One signature as the fill model needs it: the image, whose it is (a name snapshot or the HRIS name), and when.</summary>
public sealed record PolicyStampSignature(string SignatureDataUrl, string? SignerName, DateTime SignedAt);

/// <summary>One required signer role of the document and its active signature, if any (BR-POL-006).</summary>
public sealed record PolicyStampSigner(string TemplatePlaceholder, PolicyStampSignature? Signature);

/// <summary>
/// Ruling R7 as a pure function (the rules live here, so they are unit-tested without a document):
/// <list type="bullet">
/// <item><c>{EmployeeSignature}</c> = the copy owner's acknowledgement;</item>
/// <item>each required role's <c>TemplatePlaceholder</c> = its active management signature;</item>
/// <item><c>{ManagementSignature}</c> = the copy owner's active copy signature when there is one (it replaces the
/// Management role's signature in that employee's copy only; old PolicyDocumentHelper.cs:44-57);</item>
/// <item>every other known placeholder (every management role's, <c>{EmployeeSignature}</c> and
/// <c>{ManagementSignature}</c>) is blanked.</item>
/// </list>
/// </summary>
public static class PolicyStampModelBuilder
{
	public const string EmployeeSignature = "{EmployeeSignature}";
	public const string ManagementSignature = "{ManagementSignature}";

	/// <summary>Old PolicyDocumentHelper.cs:78,175.</summary>
	public const string CaptionDateFormat = "MMMM dd, yyyy hh:mm:ss tt";

	/// <param name="knownPlaceholders">Every management role's placeholder, active or not.</param>
	/// <param name="signers">The document's required signers (BR-POL-006).</param>
	/// <param name="acknowledgement">The copy owner's acknowledgement; null for no owner or not signed yet.</param>
	/// <param name="copySignature">The copy owner's active copy signature, or null.</param>
	public static PolicyStampModel Build(IEnumerable<string> knownPlaceholders, IEnumerable<PolicyStampSigner> signers,
		PolicyStampSignature? acknowledgement, PolicyStampSignature? copySignature)
	{
		var fills = new Dictionary<string, PolicyStampFill>(StringComparer.Ordinal);

		foreach (var signer in signers)
			if (signer.Signature is { } signature)
				fills[signer.TemplatePlaceholder] = Fill(signer.TemplatePlaceholder, signature);

		if (copySignature is not null)
			fills[ManagementSignature] = Fill(ManagementSignature, copySignature);

		if (acknowledgement is not null)
			fills[EmployeeSignature] = Fill(EmployeeSignature, acknowledgement);

		var blanks = knownPlaceholders.Append(EmployeeSignature).Append(ManagementSignature)
			.Where(p => !string.IsNullOrWhiteSpace(p) && !fills.ContainsKey(p))
			.Distinct(StringComparer.Ordinal)
			.OrderBy(p => p, StringComparer.Ordinal)
			.ToList();

		return new PolicyStampModel(fills.Values.OrderBy(f => f.Placeholder, StringComparer.Ordinal).ToList(), blanks);
	}

	/// <summary>
	/// "First Last / December 03, 2026 10:00:00 AM"; the date alone when no name is known. The name is made
	/// <see cref="XmlSafe"/> first (security audit L2): an HRIS name holding a control character or a lone surrogate
	/// would otherwise make the stamped part unwritable (a 500 on every copy carrying it).
	/// </summary>
	public static string Caption(string? name, DateTime signedAt)
	{
		var date = signedAt.ToString(CaptionDateFormat, CultureInfo.InvariantCulture);
		var safe = name is null ? null : XmlSafe(name).Trim();
		return string.IsNullOrWhiteSpace(safe) ? date : $"{safe} / {date}";
	}

	/// <summary>
	/// Security audit L2 / 3b M1: <paramref name="value"/> without the characters XML 1.0 cannot carry
	/// (<see cref="XmlConvert.IsXmlChar"/> false, e.g. U+0001) and without unpaired surrogates (e.g. a lone U+D800). A
	/// valid surrogate pair (an emoji) is kept.
	/// </summary>
	public static string XmlSafe(string value)
	{
		ArgumentNullException.ThrowIfNull(value);
		var builder = new StringBuilder(value.Length);
		for (var i = 0; i < value.Length; i++)
		{
			var c = value[i];
			if (XmlConvert.IsXmlChar(c))
				builder.Append(c);
			else if (char.IsHighSurrogate(c) && i + 1 < value.Length && XmlConvert.IsXmlSurrogatePair(value[i + 1], c))
				builder.Append(c).Append(value[++i]);
		}

		return builder.Length == value.Length ? value : builder.ToString();
	}

	private static PolicyStampFill Fill(string placeholder, PolicyStampSignature signature) =>
		new(placeholder, signature.SignatureDataUrl, Caption(signature.SignerName, signature.SignedAt));
}
