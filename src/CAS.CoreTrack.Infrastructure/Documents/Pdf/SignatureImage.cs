using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// Decodes a stored signature (D5: the old portal's <c>data:image/png;base64,...</c> string) into an image
/// QuestPDF can draw. Empty, malformed or undecodable input gives null, which the document draws as a
/// blank signature line; a bad signature must never fail the whole PDF.
/// </summary>
internal static class SignatureImage
{
	public static Image? Decode(string? stored)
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
			return bytes.Length == 0 ? null : Image.FromBinaryData(bytes);
		}
		catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException
			or QuestPDF.Drawing.Exceptions.DocumentComposeException)
		{
			return null;
		}
	}
}
