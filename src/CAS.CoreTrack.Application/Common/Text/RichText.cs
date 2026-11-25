using System.Text;
using System.Text.RegularExpressions;
using CAS.CoreTrack.Application.Common.Images;

namespace CAS.CoreTrack.Application.Common.Text;

/// <summary>
/// Size limits for one rich-text field. <paramref name="MaxTotalLength"/>, <paramref name="MaxNestingDepth"/> and
/// <paramref name="MaxTags"/> (start tags, void ones included) are also checked on the raw value by <see cref="RichText.PreCheck"/>,
/// before anything parses it (rulings R7, R8).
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
	int MaxNestingDepth,
	int MaxTags);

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

	// HTML elements that never take content: their start tag opens no level (it still counts as a tag).
	private static readonly HashSet<string> VoidElements = new(StringComparer.Ordinal)
		{ "br", "img", "hr", "input", "meta", "link", "wbr", "col", "area", "base", "source", "track", "embed", "param" };

	// Raw text: the tokenizer reads everything up to the matching end tag as text (script only while its content has
	// no "<!--", which starts the script escape states).
	private static readonly HashSet<string> RawTextElements = new(StringComparer.Ordinal)
		{ "script", "style", "textarea", "title", "xmp", "iframe", "noembed", "noframes" };

	// After one of these the parser stops reading markup the usual way (foreign content, select, template and
	// frameset modes, plaintext, noscript whose parsing depends on the scripting flag). PreCheck refuses them; the
	// guard counts every later tag as a level and a tag.
	private static readonly HashSet<string> OpaqueElements = new(StringComparer.Ordinal)
		{ "svg", "math", "select", "template", "frameset", "plaintext", "noscript" };

	// Start tags that make the parser close an open p first ("close a p element"; no-quirks documents).
	private static readonly HashSet<string> ClosesParagraph = new(StringComparer.Ordinal)
	{
		"address", "article", "aside", "blockquote", "center", "details", "dialog", "dir", "div", "dl", "fieldset",
		"figcaption", "figure", "footer", "header", "hgroup", "main", "menu", "nav", "ol", "p", "search", "section",
		"summary", "ul", "h1", "h2", "h3", "h4", "h5", "h6", "pre", "listing", "form", "li", "dd", "dt", "plaintext",
		"table", "hr", "xmp",
	};

	// Start tags that close an open element of the same name, and everything inside it.
	private static readonly HashSet<string> ClosesItsOwnName = new(StringComparer.Ordinal) { "a", "nobr", "button" };

	private enum Shape { Fits, TooDeep, TooManyTags, Unbalanced }

	/// <summary>
	/// R7/R8: the checks that must run on the raw value before anything parses it, because parsing deep or
	/// amplifying HTML costs far more than its length suggests. <see cref="RichTextMessages.TooLarge"/> when the value
	/// is longer than <see cref="RichTextLimits.MaxTotalLength"/>, or when it is HTML (<see cref="IsHtml"/>) that is
	/// nested deeper than <see cref="RichTextLimits.MaxNestingDepth"/>, has more than
	/// <see cref="RichTextLimits.MaxTags"/> start tags (void ones included: every tag is a node to build), or is not
	/// balanced; otherwise null.
	/// <para>
	/// Balanced means the parser builds exactly the tree the tags describe: every end tag names the innermost open
	/// element, nothing is left open, and no start tag makes the parser close elements on its own (a block inside a
	/// p, an li or dd/dt outside its list, a nested a, nobr or button), which is how a few formatting tags are
	/// re-opened thousands of times. Raw-text elements are skipped as text; svg, math, select, template, frameset,
	/// plaintext and noscript are refused. Editor output always passes. Plain text is not scanned: it is escaped
	/// into paragraphs, so its '&lt;' characters never nest; it counts one tag per line instead.
	/// </para>
	/// </summary>
	public static string? PreCheck(string? raw, RichTextLimits limits, RichTextMessages messages)
	{
		if (string.IsNullOrEmpty(raw)) return null;
		if (raw.Length > limits.MaxTotalLength) return messages.TooLarge;
		var fits = IsHtml(raw)
			? Scan(raw, limits.MaxNestingDepth, limits.MaxTags, balanced: true) == Shape.Fits
			: Lines(raw) <= limits.MaxTags;
		return fits ? null : messages.TooLarge;
	}

	/// <summary>
	/// The sanitiser's guard: true when <paramref name="raw"/> would open more than <paramref name="maxDepth"/>
	/// elements at once or holds more than <paramref name="maxTags"/> start tags (plain text: lines). Balance is not required;
	/// unbalanced input may count more levels than the parser opens, never fewer (see <see cref="Scan"/>).
	/// </summary>
	public static bool ExceedsStructure(string raw, int maxDepth, int maxTags) =>
		IsHtml(raw) ? Scan(raw, maxDepth, maxTags, balanced: false) != Shape.Fits : Lines(raw) > maxTags;

	// Plain text becomes one paragraph per line (PlainTextToHtml).
	private static int Lines(string text)
	{
		var lines = 1;
		for (var k = 0; k < text.Length; k++)
		{
			// "\r\n" is one break, as in PlainTextToHtml.
			if (text[k] == '\n' || (text[k] == '\r' && (k + 1 == text.Length || text[k + 1] != '\n')))
				lines++;
		}

		return lines;
	}

	/// <summary>
	/// One forward-only pass. Tags, quoted attribute values, comments (<c>&lt;!--&gt;</c>, <c>--!&gt;</c> included),
	/// declarations, bogus comments and raw text end where the HTML tokenizer ends them, so an end tag hidden in any
	/// of them is not read as markup. Names fold ASCII only and end only at HTML whitespace. A start tag opens a level
	/// unless it is void ("/&gt;" does not close any other element). With <paramref name="balanced"/>, anything
	/// unbalanced is refused (see <see cref="PreCheck"/>). Without it, an end tag closes a level only when it names the
	/// innermost open element, and after an opaque element every later "&lt;" + letter counts.
	/// </summary>
	private static Shape Scan(string raw, int maxDepth, int maxTags, bool balanced)
	{
		var open = new OpenElements();
		var tags = 0;
		var i = 0;
		while (i < raw.Length)
		{
			var lt = raw.IndexOf('<', i);
			if (lt < 0 || lt + 1 >= raw.Length) break;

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
			if (nameStart >= raw.Length) break;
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
			if (tagEnd < 0) break; // the parser drops a tag cut off by the end of the input
			var name = AsciiLower(raw, nameStart, nameEnd);
			i = tagEnd;

			if (closing)
			{
				if (open.Top == name) open.Pop();
				else if (balanced) return Shape.Unbalanced;
				continue;
			}

			if (balanced && ClosesElementsItself(open, name)) return Shape.Unbalanced;
			// Void tags count too: 100,000 <br> (400 KB) took 13 s to sanitise.
			if (++tags > maxTags) return Shape.TooManyTags;
			if (VoidElements.Contains(name)) continue;

			open.Push(name);
			if (open.Count > maxDepth) return Shape.TooDeep;

			if (OpaqueElements.Contains(name))
				return balanced ? Shape.Unbalanced : CountEveryTag(raw, i, open.Count, tags, maxDepth, maxTags);

			if (RawTextElements.Contains(name))
			{
				var endTag = RawTextEnd(raw, i, name);
				if (endTag < 0) return balanced ? Shape.Unbalanced : Shape.Fits; // the rest of the input is its text
				if (name == "script" && raw.IndexOf("<!--", i, endTag - i, StringComparison.Ordinal) >= 0)
					return balanced ? Shape.Unbalanced : CountEveryTag(raw, i, open.Count, tags, maxDepth, maxTags);

				var after = TagEnd(raw, endTag + 2 + name.Length);
				if (after < 0) return balanced ? Shape.Unbalanced : Shape.Fits;
				open.Pop();
				i = after;
			}
		}

		return balanced && open.Count > 0 ? Shape.Unbalanced : Shape.Fits;
	}

	// True when the parser would close open elements on its own for this start tag.
	private static bool ClosesElementsItself(OpenElements open, string name)
	{
		if (ClosesParagraph.Contains(name) && open.IsOpen("p")) return true;
		if (ClosesItsOwnName.Contains(name) && open.IsOpen(name)) return true;
		return name switch
		{
			"li" => open.Top is not ("ul" or "ol" or "menu"),
			"dd" or "dt" => open.Top != "dl",
			_ => false,
		};
	}

	// The scan's stack of open element names, with a count per name so "is a p open?" is O(1).
	private sealed class OpenElements
	{
		private readonly Stack<string> _names = new();
		private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

		public int Count => _names.Count;
		public string? Top => _names.Count > 0 ? _names.Peek() : null;
		public bool IsOpen(string name) => _counts.GetValueOrDefault(name) > 0;

		public void Push(string name)
		{
			_names.Push(name);
			_counts[name] = _counts.GetValueOrDefault(name) + 1;
		}

		public void Pop() => _counts[_names.Pop()]--;
	}

	// Every later "<" + ASCII letter is a level and a tag, and nothing closes one.
	private static Shape CountEveryTag(string raw, int from, int depth, int tags, int maxDepth, int maxTags)
	{
		for (var i = raw.IndexOf('<', from); i >= 0 && i + 1 < raw.Length; i = raw.IndexOf('<', i + 1))
		{
			if (!char.IsAsciiLetter(raw[i + 1])) continue;
			if (++tags > maxTags) return Shape.TooManyTags;
			if (++depth > maxDepth) return Shape.TooDeep;
		}

		return Shape.Fits;
	}

	// Index of the "</" that ends raw text opened by name: "</" + name (ASCII case-insensitive) + whitespace, '/' or
	// '>'. -1 when there is none.
	private static int RawTextEnd(string raw, int from, string name)
	{
		for (var k = raw.IndexOf("</", from, StringComparison.Ordinal); k >= 0; k = raw.IndexOf("</", k + 2, StringComparison.Ordinal))
		{
			var end = k + 2 + name.Length;
			if (end >= raw.Length) return -1;
			if (AsciiEqualsIgnoreCase(raw, k + 2, name) && (IsHtmlSpace(raw[end]) || raw[end] is '/' or '>')) return k;
		}

		return -1;
	}

	private static bool AsciiEqualsIgnoreCase(string raw, int start, string lowerName)
	{
		for (var k = 0; k < lowerName.Length; k++)
		{
			var c = raw[start + k];
			if ((char.IsAsciiLetterUpper(c) ? (char)(c + 32) : c) != lowerName[k]) return false;
		}

		return true;
	}

	// Index after a "<!" construct at lt. A comment ends at "<!-->", "<!--->", or the first "-->" or "--!>", found in
	// one forward pass over each "--"; a declaration or bogus comment ends at the first '>'. Unterminated: the end.
	private static int MarkupDeclarationEnd(string raw, int lt)
	{
		if (!raw.AsSpan(lt).StartsWith("<!--", StringComparison.Ordinal)) return AfterGreaterThan(raw, lt + 2);

		var start = lt + 4;
		if (start < raw.Length && raw[start] == '>') return start + 1;
		if (start + 1 < raw.Length && raw[start] == '-' && raw[start + 1] == '>') return start + 2;

		for (var k = raw.IndexOf("--", start, StringComparison.Ordinal); k >= 0; k = raw.IndexOf("--", k + 1, StringComparison.Ordinal))
		{
			if (k + 2 < raw.Length && raw[k + 2] == '>') return k + 3;
			if (k + 3 < raw.Length && raw[k + 2] == '!' && raw[k + 3] == '>') return k + 4;
		}

		return raw.Length;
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
