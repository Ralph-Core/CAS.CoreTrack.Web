using QuestPDF.Infrastructure;
using SignatureRules = CAS.CoreTrack.Application.Common.Records.SignatureImage;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// Decodes a stored signature (D5: the old portal's <c>data:image/png;base64,...</c> string) into an image
/// QuestPDF can draw. Empty, malformed or undecodable input gives null, which the document draws as a
/// blank signature line; a bad signature must never fail the whole PDF. The PNG and size check is
/// Application's <see cref="SignatureRules.IsAcceptablePng"/>, the same one the validator uses (SEC H1).
/// </summary>
internal static class SignatureImage
{
	public static Image? Decode(string? stored) => Decode(stored, Image.FromBinaryData);

	/// <summary><paramref name="load"/> is the image decoder; tests pass one that records whether it ran.</summary>
	internal static Image? Decode(string? stored, Func<byte[], Image> load)
	{
		if (string.IsNullOrWhiteSpace(stored))
			return null;

		// Same as the old helper: drop the data-URL prefix, the rest is base64.
		var comma = stored.IndexOf(',');
		var base64 = stored.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0
			? stored[(comma + 1)..]
			: stored;

		try
		{
			var bytes = Convert.FromBase64String(base64.Trim());

			// SEC H1: migrated rows never passed the validator. Only a PNG whose header declares at most
			// 2000 x 1000 reaches the decoder; anything else (another format, a decompression bomb) is blank.
			return SignatureRules.IsAcceptablePng(bytes) ? load(bytes) : null;
		}
		catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException
			or QuestPDF.Drawing.Exceptions.DocumentComposeException)
		{
			return null;
		}
	}
}
