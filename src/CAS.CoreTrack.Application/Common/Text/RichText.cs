using System.Text;
using System.Text.RegularExpressions;
using CAS.CoreTrack.Application.Common.Images;

namespace CAS.CoreTrack.Application.Common.Text;

/// <summary>Size limits for one rich-text field.</summary>
public sealed record RichTextLimits(
	int MaxTextLength,
	int MaxImages,
	int MaxImageBytes,
	int MaxImageWidth,
	int MaxImageHeight,
	int MaxTables,
	int MaxCells,
	int MaxTotalLength);

/// <summary>The message for each failure; every module supplies its own wording.</summary>
public sealed record RichTextMessages(
	string Required,
	string TextTooLong,
	string TooManyImages,
	string BadImage,
	string ImageTooLarge,
	string TooManyTables,
	string TooLarge);

/// <summary>Rich-text rules shared by the record modules: the legacy plain-text test and the limits.</summary>
public static partial class RichText
{
	private const string PngPrefix = "data:image/png;base64,";
	private const string JpegPrefix = "data:image/jpeg;base64,";

	[GeneratedRegex(@"^\s*<(p|ol|ul|table|img)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex LegacyHtml();

	[GeneratedRegex(@"\r\n|\n|\r")]
	private static partial Regex LineBreak();

	/// <summary>The legacy rule: a value is HTML when it starts (after whitespace) with p, ol, ul, table or img.</summary>
	public static bool IsHtml(string? value) => !string.IsNullOrEmpty(value) && LegacyHtml().IsMatch(value);

	/// <summary>Escapes <c>&amp; &lt; &gt; " '</c>, splits on line breaks and wraps each line in a paragraph.</summary>
	public static string PlainTextToHtml(string text)
	{
		var sb = new StringBuilder();
		foreach (var line in LineBreak().Split(text))
		{
			sb.Append("<p>");
			if (line.Length == 0)
				sb.Append("<br>");
			else
				foreach (var c in line)
					sb.Append(c switch
					{
						'&' => "&amp;",
						'<' => "&lt;",
						'>' => "&gt;",
						'"' => "&quot;",
						'\'' => "&#39;",
						_ => c.ToString(),
					});
			sb.Append("</p>");
		}

		return sb.ToString();
	}

	/// <summary>True when there is no visible text, no image and no table.</summary>
	public static bool IsEmpty(RichTextContent content) =>
		content.TextLength == 0 && content.ImageSources.Count == 0 && content.TableCount == 0;

	/// <summary>
	/// The first failing message, or null. Order: required, visible text, image count, each image
	/// (type, bytes, pixels), tables and cells, total length.
	/// </summary>
	public static string? Check(RichTextContent content, RichTextLimits limits, RichTextMessages messages)
	{
		if (IsEmpty(content)) return messages.Required;
		if (content.TextLength > limits.MaxTextLength) return messages.TextTooLong;
		if (content.ImageSources.Count > limits.MaxImages) return messages.TooManyImages;

		// Base64 length of the largest allowed image: a longer src is refused before it is decoded.
		var maxBase64 = (limits.MaxImageBytes + 2) / 3 * 4;
		foreach (var src in content.ImageSources)
		{
			var prefixLength = src.StartsWith(PngPrefix, StringComparison.Ordinal) ? PngPrefix.Length
				: src.StartsWith(JpegPrefix, StringComparison.Ordinal) ? JpegPrefix.Length
				: 0;
			if (prefixLength > 0 && src.Length > prefixLength + maxBase64) return messages.ImageTooLarge;

			if (!ImageHeaders.TryParseDataUrl(src, out var mime, out var bytes) || bytes.Length == 0)
				return messages.BadImage;
			if (bytes.Length > limits.MaxImageBytes) return messages.ImageTooLarge;

			var read = mime == ImageHeaders.PngMime
				? ImageHeaders.TryReadPngSize(bytes, out var width, out var height)
				: ImageHeaders.TryReadJpegSize(bytes, out width, out height);
			if (!read) return messages.BadImage;
			if (width > limits.MaxImageWidth || height > limits.MaxImageHeight) return messages.ImageTooLarge;
		}

		if (content.TableCount > limits.MaxTables || content.CellCount > limits.MaxCells) return messages.TooManyTables;
		if (content.Html.Length > limits.MaxTotalLength) return messages.TooLarge;
		return null;
	}
}
