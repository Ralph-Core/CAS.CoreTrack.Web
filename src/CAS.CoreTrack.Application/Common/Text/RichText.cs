using System.Text;
using System.Text.RegularExpressions;
using CAS.CoreTrack.Application.Common.Images;

namespace CAS.CoreTrack.Application.Common.Text;

/// <summary>
/// Size limits for one rich-text field. <paramref name="MaxTotalLength"/> and <paramref name="MaxNestingDepth"/> are
/// also checked on the raw value by <see cref="RichText.PreCheck"/>, before anything parses it (ruling R7).
/// </summary>
public sealed record RichTextLimits(
	int MaxTextLength,
	int MaxImages,
	int MaxImageBytes,
	int MaxImageWidth,
	int MaxImageHeight,
	int MaxTables,
	int MaxCells,
	int MaxTotalLength,
	int MaxNestingDepth);

/// <summary>The message for each failure; every module supplies its own wording.</summary>
public sealed record RichTextMessages(
	string Required,
	string TextTooLong,
	string TooManyImages,
	string BadImage,
	string ImageTooLarge,
	string TooManyTables,
	string TooLarge);

/// <summary>
/// Rich-text rules shared by the record modules: the legacy plain-text test and the limits. Server order:
/// <see cref="PreCheck"/> on the raw value, then sanitise, then <see cref="Check"/> on the sanitised content.
/// </summary>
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

	// HTML elements that never take content: their start tag does not open a level.
	private static readonly HashSet<string> VoidElements = new(StringComparer.Ordinal)
		{ "br", "img", "hr", "input", "meta", "link", "wbr", "col", "area", "base", "source", "track", "embed", "param" };

	// After one of these the parser stops reading markup the usual way: raw text and script escapes (an end tag in
	// them may be text), plaintext, or SVG/MathML (where void names nest). The scan stops trusting end tags there.
	private static readonly HashSet<string> OpaqueElements = new(StringComparer.Ordinal)
		{ "script", "style", "textarea", "title", "xmp", "iframe", "noembed", "noframes", "noscript", "plaintext", "svg", "math" };

	/// <summary>
	/// R7: the checks that must run on the raw value before it is parsed, because parsing deeply nested HTML costs
	/// time quadratic in its depth. <see cref="RichTextMessages.TooLarge"/> when the value is longer than
	/// <see cref="RichTextLimits.MaxTotalLength"/>, or when it is HTML (<see cref="IsHtml"/>) nested deeper than
	/// <see cref="RichTextLimits.MaxNestingDepth"/> (<see cref="ExceedsNesting"/>); otherwise null. Plain text is not
	/// scanned: it is escaped into paragraphs, so its '&lt;' characters never nest.
	/// </summary>
	public static string? PreCheck(string? raw, RichTextLimits limits, RichTextMessages messages)
	{
		if (string.IsNullOrEmpty(raw)) return null;
		if (raw.Length > limits.MaxTotalLength) return messages.TooLarge;
		if (IsHtml(raw) && ExceedsNesting(raw, limits.MaxNestingDepth)) return messages.TooLarge;
		return null;
	}

	/// <summary>
	/// One linear pass over <paramref name="raw"/>: true when more than <paramref name="maxDepth"/> elements would be
	/// open at once. Editor output (every element closed in order) is counted exactly; anything else may count
	/// more than the parser opens, never fewer, so no input can hide its depth:
	/// <list type="bullet">
	/// <item>a start tag opens a level unless it is an HTML void element; "/&gt;" does not close any other element
	/// (the parser ignores it there), so <c>&lt;div/&gt;</c> counts;</item>
	/// <item>an end tag closes a level only when it names the innermost open element; any other end tag is
	/// ignored, so stray <c>&lt;/x&gt;</c> tags cannot hide nesting;</item>
	/// <item>tags, comments (<c>&lt;!--&gt;</c>, <c>--!&gt;</c> included), declarations and bogus comments end where
	/// the tokenizer ends them, quoted attribute values included, so an end tag inside a comment or an attribute
	/// value is not read as markup; comments and declarations open nothing;</item>
	/// <item>names compare in ASCII only and only HTML whitespace ends them, as in the tokenizer;</item>
	/// <item>after a raw-text, script, plaintext, svg or math start tag, every later "&lt;" + letter counts as a
	/// level and nothing closes one.</item>
	/// </list>
	/// The open-element stack never holds more than <paramref name="maxDepth"/> + 1 names, and every index only
	/// moves forward, so the pass is linear in the length.
	/// </summary>
	public static bool ExceedsNesting(string raw, int maxDepth)
	{
		var open = new Stack<string>();
		var i = 0;
		while (i < raw.Length)
		{
			var lt = raw.IndexOf('<', i);
			if (lt < 0 || lt + 1 >= raw.Length) return false;

			var next = raw[lt + 1];
			if (next == '!')
			{
				i = MarkupDeclarationEnd(raw, lt);
				continue;
			}

			if (next == '?')
			{
				i = AfterGreaterThan(raw, lt + 2);
				continue;
			}

			var closing = next == '/';
			var nameStart = closing ? lt + 2 : lt + 1;
			if (nameStart >= raw.Length) return false;
			if (!char.IsAsciiLetter(raw[nameStart]))
			{
				// "<" + other is text; "</>" is dropped; "</" + other is a bogus comment up to '>'.
				i = !closing ? lt + 1 : raw[nameStart] == '>' ? nameStart + 1 : AfterGreaterThan(raw, nameStart);
				continue;
			}

			var nameEnd = nameStart;
			while (nameEnd < raw.Length && !IsHtmlSpace(raw[nameEnd]) && raw[nameEnd] is not ('/' or '>'))
				nameEnd++;
			var tagEnd = TagEnd(raw, nameEnd);
			if (tagEnd < 0) return false; // the parser drops a tag cut off by the end of the input
			var name = AsciiLower(raw, nameStart, nameEnd);

			if (closing)
			{
				if (open.Count > 0 && open.Peek() == name) open.Pop();
			}
			else if (!VoidElements.Contains(name))
			{
				open.Push(name);
				if (open.Count > maxDepth) return true;
				if (OpaqueElements.Contains(name)) return CountsPastLimit(raw, tagEnd, open.Count, maxDepth);
			}

			i = tagEnd;
		}

		return false;
	}

	// Every later "<" + ASCII letter is a level and nothing closes one.
	private static bool CountsPastLimit(string raw, int from, int depth, int maxDepth)
	{
		for (var i = raw.IndexOf('<', from); i >= 0 && i + 1 < raw.Length; i = raw.IndexOf('<', i + 1))
			if (char.IsAsciiLetter(raw[i + 1]) && ++depth > maxDepth)
				return true;
		return false;
	}

	// Index after a "<!" construct at lt. A comment ends at "<!-->", "<!--->", or the first "-->" or "--!>";
	// a declaration or bogus comment ends at the first '>'. Unterminated: the end of the input.
	private static int MarkupDeclarationEnd(string raw, int lt)
	{
		if (!raw.AsSpan(lt).StartsWith("<!--", StringComparison.Ordinal)) return AfterGreaterThan(raw, lt + 2);

		var start = lt + 4;
		if (start < raw.Length && raw[start] == '>') return start + 1;
		if (start + 1 < raw.Length && raw[start] == '-' && raw[start + 1] == '>') return start + 2;

		var dashes = raw.IndexOf("-->", start, StringComparison.Ordinal);
		var bang = raw.IndexOf("--!>", start, StringComparison.Ordinal);
		if (dashes < 0 && bang < 0) return raw.Length;
		return dashes < 0 ? bang + 4 : bang < 0 ? dashes + 3 : Math.Min(dashes + 3, bang + 4);
	}

	private static int AfterGreaterThan(string raw, int from)
	{
		var gt = raw.IndexOf('>', from);
		return gt < 0 ? raw.Length : gt + 1;
	}

	// Index after the '>' that ends a tag whose name ends at from, or -1 when the input ends first. Follows the
	// tokenizer's attribute states: a quote opens a value only straight after '=' (spaces allowed), and only a
	// quoted value can hold '>'. The after-quoted-value and self-closing states act like before-attribute-name here.
	private static int TagEnd(string raw, int from)
	{
		const int beforeName = 0, name = 1, afterName = 2, beforeValue = 3, unquoted = 4;
		var state = beforeName;
		for (var j = from; j < raw.Length; j++)
		{
			var c = raw[j];
			if (state == beforeValue && c is '"' or '\'')
			{
				j = raw.IndexOf(c, j + 1);
				if (j < 0) return -1;
				state = beforeName;
				continue;
			}

			if (c == '>') return j + 1;

			state = state switch
			{
				beforeName => IsHtmlSpace(c) || c == '/' ? beforeName : name,
				name => IsHtmlSpace(c) ? afterName : c == '/' ? beforeName : c == '=' ? beforeValue : name,
				afterName => IsHtmlSpace(c) ? afterName : c == '/' ? beforeName : c == '=' ? beforeValue : name,
				beforeValue => IsHtmlSpace(c) ? beforeValue : unquoted,
				_ => IsHtmlSpace(c) ? beforeName : unquoted,
			};
		}

		return -1;
	}

	private static bool IsHtmlSpace(char c) => c is ' ' or '\t' or '\n' or '\f' or '\r';

	// The tokenizer lower-cases ASCII only; any other letter stays as written.
	private static string AsciiLower(string raw, int start, int end) =>
		string.Create(end - start, (raw, start), static (span, state) =>
		{
			for (var k = 0; k < span.Length; k++)
			{
				var c = state.raw[state.start + k];
				span[k] = char.IsAsciiLetterUpper(c) ? (char)(c + 32) : c;
			}
		});

	/// <summary>True when there is no visible text, no image and no table.</summary>
	public static bool IsEmpty(RichTextContent content) =>
		content.TextLength == 0 && content.ImageSources.Count == 0 && content.TableCount == 0;

	/// <summary>
	/// The first failing message, or null. Order: required, visible text, image count, each image
	/// (type, bytes, pixels), tables and cells, total length (of the sanitised HTML). Runs on sanitised content,
	/// after <see cref="PreCheck"/> has passed the raw value.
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
