using System.Globalization;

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

	/// <summary>"First Last / December 03, 2026 10:00:00 AM"; the date alone when no name is known.</summary>
	public static string Caption(string? name, DateTime signedAt)
	{
		var date = signedAt.ToString(CaptionDateFormat, CultureInfo.InvariantCulture);
		return string.IsNullOrWhiteSpace(name) ? date : $"{name.Trim()} / {date}";
	}

	private static PolicyStampFill Fill(string placeholder, PolicyStampSignature signature) =>
		new(placeholder, signature.SignatureDataUrl, Caption(signature.SignerName, signature.SignedAt));
}
