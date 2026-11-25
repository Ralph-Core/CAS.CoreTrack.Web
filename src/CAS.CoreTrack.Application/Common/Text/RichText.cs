using System.Buffers;
using System.Text;
using System.Text.RegularExpressions;
using CAS.CoreTrack.Application.Common.Images;

namespace CAS.CoreTrack.Application.Common.Text;

/// <summary>
/// Size limits for one rich-text field. <paramref name="MaxTotalLength"/>, <paramref name="MaxNestingDepth"/> and
/// <paramref name="MaxTags"/> (start tags, void ones included) are also checked on the raw value by <see cref="RichText.PreCheck"/>,
/// before anything parses it (rulings R7, R8, R9).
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

/// <summary>
/// The message for each failure; every module supplies its own wording. <paramref name="Unsupported"/> answers HTML
/// outside the editor's grammar (<see cref="RichText.PreCheck"/>, ruling R9).
/// </summary>
public sealed record RichTextMessages(
	string Required,
	string TextTooLong,
	string TooManyImages,
	string BadImage,
	string ImageTooLarge,
	string TooManyTables,
	string TooLarge,
	string Unsupported);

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

	// ---- Before any parse (rulings R7, R8, R9) ----

	// R9: the names the editor emits (the sanitiser's allow-list plus span, Quill's list-marker wrapper).
	private static readonly HashSet<string> GrammarNames = new(StringComparer.Ordinal)
	{
		"p", "br", "strong", "b", "em", "i", "u", "ol", "ul", "li", "a", "table", "thead", "tbody", "tr", "th", "td", "img",
		"span",
	};

	private const int GrammarMaxAttributes = 8;
	private const int GrammarLongestName = 6;

	private enum Verdict { Fits, TooLarge, Unsupported }

	/// <summary>
	/// The checks that must pass before anything parses the raw value. They run in one forward-only pass, and the
	/// parser never sees input that fails them. Returns <see cref="RichTextMessages.TooLarge"/> when the value is longer
	/// than <see cref="RichTextLimits.MaxTotalLength"/>, nests deeper than <see cref="RichTextLimits.MaxNestingDepth"/>,
	/// or has more than <see cref="RichTextLimits.MaxTags"/> start tags (plain text: lines). Returns
	/// <see cref="RichTextMessages.Unsupported"/> when HTML (<see cref="IsHtml"/>) is outside the editor's grammar
	/// (ruling R9):
	/// <list type="number">
	/// <item>no <c>&lt;!</c> or <c>&lt;?</c> anywhere;</item>
	/// <item>every '&lt;' starts a lowercase tag of p br strong b em i u ol ul li a table thead tbody tr th td img
	/// span. End tags are exactly <c>&lt;/name&gt;</c>. Attribute names match <c>[a-z][a-z0-9-]*</c> and are never
	/// <c>style</c> (ruling R11), and a value, when present, is double-quoted with no '"' or '&lt;' inside. At most 8
	/// attributes per tag, with no duplicates. "/&gt;" only on br and img;</item>
	/// <item>every end tag closes the innermost open element, and nothing is left open;</item>
	/// <item>content model:
	/// <list type="bullet">
	/// <item>the top level holds p, ol, ul, table, img and whitespace;</item>
	/// <item>p, li, td and th hold text, inline elements (strong b em i u a span), br and img;</item>
	/// <item>an inline element holds the same, except that an a never holds another a;</item>
	/// <item>ol and ul hold li; table holds tbody or thead; tbody and thead hold tr; tr holds td or th;</item>
	/// <item>anywhere else only whitespace may sit between tags.</item>
	/// </list>
	/// </item>
	/// </list>
	/// Returns null otherwise. Plain text is not scanned as markup: it is escaped into paragraphs, and each empty line
	/// (<c>&lt;p&gt;&lt;br&gt;&lt;/p&gt;</c>) counts as two tags.
	/// <para>
	/// R19: the same pass also bounds the size of what escaping and serialising will make of the value, and answers
	/// <see cref="RichTextMessages.TooLarge"/> when that bound is over <see cref="RichTextLimits.MaxTotalLength"/>, so a
	/// comment that would only be refused after growing (10,000,000 U+00A0 became 60,000,000 characters and allocated
	/// about 1 GB) is never escaped or parsed. The bound is the raw length plus:
	/// <list type="bullet">
	/// <item>plain text: 4 per '&amp;', 3 per '&lt;' or '&gt;', 5 per '"' or '\'' (<see cref="PlainTextToHtml"/>),
	/// 5 per U+00A0 (serialised as <c>&amp;nbsp;</c>), 7 per line (<c>&lt;p&gt;&lt;/p&gt;</c>) and 11 in all for an
	/// empty line (<c>&lt;p&gt;&lt;br&gt;&lt;/p&gt;</c>);</item>
	/// <item>HTML: 4 per '&amp;' (an entity never grows by more), 3 per '&gt;' (tag ends included) and 5 per U+00A0.</item>
	/// </list>
	/// </para>
	/// </summary>
	public static string? PreCheck(string? raw, RichTextLimits limits, RichTextMessages messages)
	{
		if (string.IsNullOrEmpty(raw)) return null;
		if (raw.Length > limits.MaxTotalLength) return messages.TooLarge;
		if (!IsHtml(raw)) return PlainTextFits(raw, limits.MaxTotalLength, limits.MaxTags) ? null : messages.TooLarge;

		return CheckGrammar(raw, limits.MaxNestingDepth, limits.MaxTags, limits.MaxTotalLength) switch
		{
			Verdict.TooLarge => messages.TooLarge,
			Verdict.Unsupported => messages.Unsupported,
			_ => null,
		};
	}

	// R19: the characters that grow when plain text is escaped and serialised, and the line breaks.
	private static readonly SearchValues<char> PlainTextGrowth = SearchValues.Create("\r\n&<>\"'\u00A0");

	// R19: the characters of HTML that grow when the parsed document is serialised again.
	private static readonly SearchValues<char> HtmlGrowth = SearchValues.Create("&>\u00A0");

	// R19, one forward pass over plain text: false as soon as the bound on its escaped, serialised size passes maxSize
	// or its tags (a paragraph per line, and a br in each empty one) pass maxTags. Lines split as in PlainTextToHtml
	// ("\r\n" is one break).
	private static bool PlainTextFits(string text, int maxSize, int maxTags)
	{
		long size = text.Length;
		var tags = 0;
		var lineHasText = false;
		var span = text.AsSpan();
		var k = 0;
		while (size <= maxSize && tags <= maxTags)
		{
			var next = span[k..].IndexOfAny(PlainTextGrowth);
			if (next < 0)
			{
				lineHasText |= k < span.Length;
				EndLine();
				break;
			}

			lineHasText |= next > 0;
			k += next;
			switch (span[k])
			{
				case '\r' or '\n':
					EndLine();
					if (span[k] == '\r' && k + 1 < span.Length && span[k + 1] == '\n') k++;
					break;
				case '&':
					size += 4;
					lineHasText = true;
					break;
				case '<' or '>':
					size += 3;
					lineHasText = true;
					break;
				default: // '"', '\'' and U+00A0
					size += 5;
					lineHasText = true;
					break;
			}

			k++;
		}

		return size <= maxSize && tags <= maxTags;

		void EndLine()
		{
			size += lineHasText ? 7 : 11;
			tags += lineHasText ? 1 : 2;
			lineHasText = false;
		}
	}

	// R19: how much the HTML characters from..to grow when serialised; stops once the growth passes budget.
	private static long HtmlGrowthOf(string raw, int from, int to, long budget)
	{
		long growth = 0;
		var span = raw.AsSpan(from, to - from);
		for (var k = span.IndexOfAny(HtmlGrowth); k >= 0 && growth <= budget; k = span.IndexOfAny(HtmlGrowth))
		{
			growth += span[k] switch { '&' => 4, '>' => 3, _ => 5 };
			span = span[(k + 1)..];
		}

		return growth;
	}

	private static Verdict CheckGrammar(string raw, int maxDepth, int maxTags, int maxTotalLength)
	{
		var open = new Stack<string>();
		var openLinks = 0;
		var tags = 0;
		// R19: raw.Length plus the growth of everything read so far (each character is counted once, as i moves on).
		long size = raw.Length;
		var i = 0;
		while (true)
		{
			var lt = raw.IndexOf('<', i);
			var textEnd = lt < 0 ? raw.Length : lt;
			if (!HoldsText(open.Count > 0 ? open.Peek() : null) && !IsBlank(raw, i, textEnd)) return Verdict.Unsupported;
			size += HtmlGrowthOf(raw, i, textEnd, maxTotalLength - size);
			if (size > maxTotalLength) return Verdict.TooLarge;
			if (lt < 0) break;

			if (lt + 1 < raw.Length && raw[lt + 1] == '/')
			{
				var endName = GrammarNameEnd(raw, lt + 2);
				if (endName == lt + 2 || endName >= raw.Length || raw[endName] != '>') return Verdict.Unsupported;
				if (open.Count == 0 || !raw.AsSpan(lt + 2, endName - lt - 2).SequenceEqual(open.Peek())) return Verdict.Unsupported;
				if (open.Pop() == "a") openLinks--;
				i = endName + 1;
				size += 3; // its '>'
				if (size > maxTotalLength) return Verdict.TooLarge;
				continue;
			}

			// "<!", "<?", "< ", "<P" and anything else that is not a lowercase allowed name ends here.
			var nameEnd = GrammarNameEnd(raw, lt + 1);
			var length = nameEnd - lt - 1;
			if (length == 0 || length > GrammarLongestName || !GrammarNames.TryGetValue(raw.Substring(lt + 1, length), out var name))
				return Verdict.Unsupported;
			if (++tags > maxTags) return Verdict.TooLarge;
			if (!MayHold(open.Count > 0 ? open.Peek() : null, name) || (name == "a" && openLinks > 0)) return Verdict.Unsupported;

			var tagEnd = GrammarTagEnd(raw, nameEnd, name);
			if (tagEnd < 0) return Verdict.Unsupported;
			size += HtmlGrowthOf(raw, lt, tagEnd, maxTotalLength - size); // its '>' and anything in its attribute values
			if (size > maxTotalLength) return Verdict.TooLarge;
			i = tagEnd;
			if (name is "br" or "img") continue;

			open.Push(name);
			if (name == "a") openLinks++;
			if (open.Count > maxDepth) return Verdict.TooLarge;
		}

		return open.Count == 0 ? Verdict.Fits : Verdict.Unsupported;
	}

	private static bool IsInline(string name) => name is "strong" or "b" or "em" or "i" or "u" or "a" or "span";

	private static bool HoldsText(string? parent) => parent is "p" or "li" or "td" or "th" || (parent is not null && IsInline(parent));

	// The content model; null is the top level.
	private static bool MayHold(string? parent, string child) => parent switch
	{
		null => child is "p" or "ol" or "ul" or "table" or "img",
		"ol" or "ul" => child == "li",
		"table" => child is "tbody" or "thead",
		"tbody" or "thead" => child == "tr",
		"tr" => child is "td" or "th",
		_ => HoldsText(parent) && (IsInline(child) || child is "br" or "img"),
	};

	private static bool IsBlank(string raw, int from, int to)
	{
		for (var k = from; k < to; k++)
			if (!IsHtmlSpace(raw[k])) return false;
		return true;
	}

	// End of a name that starts with [a-z] and goes on with [a-z0-9]; from itself when there is none.
	private static int GrammarNameEnd(string raw, int from)
	{
		if (from >= raw.Length || !char.IsAsciiLetterLower(raw[from])) return from;
		var end = from + 1;
		while (end < raw.Length && (char.IsAsciiLetterLower(raw[end]) || char.IsAsciiDigit(raw[end]))) end++;
		return end;
	}

	// Index after the '>' of a start tag whose name ends at from, or -1 when its attributes break the grammar.
	private static int GrammarTagEnd(string raw, int from, string name)
	{
		Span<int> starts = stackalloc int[GrammarMaxAttributes];
		Span<int> lengths = stackalloc int[GrammarMaxAttributes];
		var count = 0;
		var j = from;
		while (j < raw.Length)
		{
			var c = raw[j];
			if (c == '>') return j + 1;
			if (c == '/')
				return j + 1 < raw.Length && raw[j + 1] == '>' && name is "br" or "img" ? j + 2 : -1;
			if (!IsHtmlSpace(c)) return -1; // an attribute must follow whitespace

			while (j < raw.Length && IsHtmlSpace(raw[j])) j++;
			if (j >= raw.Length) return -1;
			if (raw[j] is '>' or '/') continue;

			// Attribute name: [a-z][a-z0-9-]*, not style, at most 8 per tag, no duplicates.
			if (!char.IsAsciiLetterLower(raw[j])) return -1;
			var start = j++;
			while (j < raw.Length && (char.IsAsciiLetterLower(raw[j]) || char.IsAsciiDigit(raw[j]) || raw[j] == '-')) j++;
			if (count == GrammarMaxAttributes) return -1;
			var attribute = raw.AsSpan(start, j - start);
			// R11: a style value would be parsed by AngleSharp.Css (9.8 MB of url(x) took 4–5 s); the editor emits none.
			if (attribute.SequenceEqual("style")) return -1;
			for (var k = 0; k < count; k++)
				if (attribute.SequenceEqual(raw.AsSpan(starts[k], lengths[k]))) return -1;
			starts[count] = start;
			lengths[count++] = j - start;

			// Optional value: ="..." with no '"' or '<' inside.
			if (j < raw.Length && raw[j] == '=')
			{
				if (j + 1 >= raw.Length || raw[j + 1] != '"') return -1;
				var close = raw.IndexOf('"', j + 2);
				if (close < 0 || raw.AsSpan(j + 2, close - j - 2).Contains('<')) return -1;
				j = close + 1;
			}
		}

		return -1;
	}

	// ---- The sanitiser's guard ----

	// HTML elements that never take content: their start tag opens no level (it still counts as a tag).
	private static readonly HashSet<string> VoidElements = new(StringComparer.Ordinal)
		{ "br", "img", "hr", "input", "meta", "link", "wbr", "col", "area", "base", "source", "track", "embed", "param" };

	// Raw text: the tokenizer reads everything up to the matching end tag as text (script only while its content has
	// no "<!--", which the guard refuses anyway).
	private static readonly HashSet<string> RawTextElements = new(StringComparer.Ordinal)
		{ "script", "style", "textarea", "title", "xmp", "iframe", "noembed", "noframes" };

	// After one of these the parser stops reading markup the usual way (foreign content, select, template and
	// frameset modes, plaintext, noscript whose parsing depends on the scripting flag): every later tag counts.
	private static readonly HashSet<string> OpaqueElements = new(StringComparer.Ordinal)
		{ "svg", "math", "select", "template", "frameset", "plaintext", "noscript" };

	/// <summary>
	/// The sanitiser's guard, for input that may be outside the grammar: true when <paramref name="raw"/> must not
	/// be parsed. For HTML (<see cref="IsHtml"/>) that means any of these:
	/// <list type="bullet">
	/// <item>it contains <c>&lt;!</c> or <c>&lt;?</c>: comments recurse in the parser per <c>--!</c>, up to a stack
	/// overflow;</item>
	/// <item>a tag has more than <paramref name="maxAttributes"/> attributes;</item>
	/// <item>it holds more than <paramref name="maxTags"/> start tags;</item>
	/// <item>it would open more than <paramref name="maxDepth"/> elements at once.</item>
	/// </list>
	/// For plain text it means more than <paramref name="maxTags"/> lines. Balance is not required. Tags, quoted
	/// attribute values and raw text end where the HTML tokenizer ends them. Names fold ASCII only. An end tag
	/// closes a level only when it names the innermost open element, and "/&gt;" closes only void elements. After
	/// an opaque element (svg, math, select, template, frameset, plaintext, noscript) every later tag counts, and a
	/// tag is read from every later "&lt;" + letter and "&lt;/" + letter, so the attribute cap holds wherever the
	/// tree builder sends the tokenizer (ruling R11). So the depth and the attributes may be counted high, never
	/// low.
	/// </summary>
	public static bool ExceedsStructure(string raw, int maxDepth, int maxTags, int maxAttributes)
	{
		if (!IsHtml(raw)) return Lines(raw) > maxTags;
		if (raw.Contains("<!", StringComparison.Ordinal) || raw.Contains("<?", StringComparison.Ordinal)) return true;
		return CountStructure(raw, maxDepth, maxTags, maxAttributes);
	}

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

	// One forward-only pass; true when a limit is passed. The input holds no "<!" or "<?".
	private static bool CountStructure(string raw, int maxDepth, int maxTags, int maxAttributes)
	{
		var open = new Stack<string>();
		var tags = 0;
		var i = 0;
		while (i < raw.Length)
		{
			var lt = raw.IndexOf('<', i);
			if (lt < 0 || lt + 1 >= raw.Length) break;

			var closing = raw[lt + 1] == '/';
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
			var tagEnd = TagEnd(raw, nameEnd, out var attributes);
			if (attributes > maxAttributes) return true;
			if (tagEnd < 0) break; // the parser drops a tag cut off by the end of the input
			var name = AsciiLower(raw, nameStart, nameEnd);
			i = tagEnd;

			if (closing)
			{
				if (open.Count > 0 && open.Peek() == name) open.Pop();
				continue;
			}

			// Void tags count too: 100,000 <br> (400 KB) took 13 s to sanitise.
			if (++tags > maxTags) return true;
			if (VoidElements.Contains(name)) continue;

			open.Push(name);
			if (open.Count > maxDepth) return true;

			if (OpaqueElements.Contains(name))
				return CountEveryTag(raw, i, open.Count, tags, maxDepth, maxTags, maxAttributes);

			if (RawTextElements.Contains(name))
			{
				var endTag = RawTextEnd(raw, i, name);
				if (endTag < 0) break; // the rest of the input is its text
				var after = TagEnd(raw, endTag + 2 + name.Length, out attributes);
				if (attributes > maxAttributes) return true;
				if (after < 0) break;
				open.Pop();
				i = after;
			}
		}

		return false;
	}

	// After an opaque element. Every later "<" + ASCII letter is a level and a tag, and nothing closes one.
	// R11: attributes are capped too. Which "<" the tokenizer reads as a tag now depends on the tree builder (a p
	// breaks out of an svg, after which a style is raw text again), so a tag is read from every "<" + letter and
	// "</" + letter, in parallel, with TagEnd's states: no tag that starts at any of them may hold more than
	// maxAttributes. Reads that reach the same character in the same state go on alike, so they are merged, keeping
	// the highest count: at most AttributeStates reads at a time, and the pass stays linear.
	private static bool CountEveryTag(string raw, int from, int depth, int tags, int maxDepth, int maxTags, int maxAttributes)
	{
		// counts[state]: attributes so far of the busiest read in that state; -1 when no read is in it.
		Span<int> counts = stackalloc int[AttributeStates];
		Span<int> next = stackalloc int[AttributeStates];
		counts.Fill(-1);
		var reading = false;
		for (var j = from; j < raw.Length; j++)
		{
			if (!reading)
			{
				j = raw.IndexOf('<', j);
				if (j < 0) break;
			}

			var c = raw[j];
			if (reading)
			{
				next.Fill(-1);
				reading = false;
				for (var state = 0; state < AttributeStates; state++)
				{
					if (counts[state] < 0) continue;
					var after = AttributeStep(state, c);
					if (after < 0) continue; // this tag ends here
					var attributes = counts[state] + (StartsAttribute(state, after) ? 1 : 0);
					if (attributes > maxAttributes) return true;
					next[after] = Math.Max(next[after], attributes);
					reading = true;
				}

				next.CopyTo(counts);
			}

			if (c != '<' || j + 1 >= raw.Length) continue;
			if (char.IsAsciiLetter(raw[j + 1]))
			{
				if (++tags > maxTags || ++depth > maxDepth) return true;
				counts[TagNameState] = Math.Max(counts[TagNameState], 0);
				reading = true;
			}
			else if (raw[j + 1] == '/' && j + 2 < raw.Length && char.IsAsciiLetter(raw[j + 2]))
			{
				counts[EndTagSlashState] = Math.Max(counts[EndTagSlashState], 0);
				reading = true;
			}
		}

		return false;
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

	private static int AfterGreaterThan(string raw, int from)
	{
		var gt = raw.IndexOf('>', from);
		return gt < 0 ? raw.Length : gt + 1;
	}

	// Index after the '>' that ends a tag whose name ends at from, or -1 when the input ends first; attributes is how
	// many attribute names the tag starts. Follows the tokenizer's attribute states (AttributeStep).
	private static int TagEnd(string raw, int from, out int attributes)
	{
		attributes = 0;
		var state = BeforeAttributeNameState;
		for (var j = from; j < raw.Length; j++)
		{
			// A quoted value runs to its closing quote; nothing inside it matters.
			if (state is DoubleQuotedState or SingleQuotedState)
			{
				j = raw.IndexOf(state == DoubleQuotedState ? '"' : '\'', j);
				if (j < 0) return -1;
			}

			var next = AttributeStep(state, raw[j]);
			if (next < 0) return j + 1;
			if (StartsAttribute(state, next)) attributes++;
			state = next;
		}

		return -1;
	}

	// The tokenizer's states inside a tag, as TagEnd and CountEveryTag read them. The after-quoted-value and
	// self-closing states act like before-attribute-name here. EndTagSlash is the '/' of "</" (CountEveryTag only).
	private const int BeforeAttributeNameState = 0, AttributeNameState = 1, AfterAttributeNameState = 2,
		BeforeValueState = 3, UnquotedState = 4, DoubleQuotedState = 5, SingleQuotedState = 6, TagNameState = 7,
		EndTagSlashState = 8, AttributeStates = 9;

	// The state after c, or -1 when c ends the tag. A quote opens a value only straight after '=' (spaces allowed), and
	// only a quoted value can hold '>'.
	private static int AttributeStep(int state, char c) => state switch
	{
		DoubleQuotedState => c == '"' ? BeforeAttributeNameState : DoubleQuotedState,
		SingleQuotedState => c == '\'' ? BeforeAttributeNameState : SingleQuotedState,
		_ when c == '>' => -1,
		EndTagSlashState => TagNameState,
		TagNameState => IsHtmlSpace(c) || c == '/' ? BeforeAttributeNameState : TagNameState,
		BeforeAttributeNameState => IsHtmlSpace(c) || c == '/' ? BeforeAttributeNameState : AttributeNameState,
		AttributeNameState or AfterAttributeNameState =>
			IsHtmlSpace(c) ? AfterAttributeNameState
			: c == '/' ? BeforeAttributeNameState
			: c == '=' ? BeforeValueState
			: AttributeNameState,
		BeforeValueState =>
			IsHtmlSpace(c) ? BeforeValueState : c == '"' ? DoubleQuotedState : c == '\'' ? SingleQuotedState : UnquotedState,
		_ => IsHtmlSpace(c) ? BeforeAttributeNameState : UnquotedState,
	};

	// A new attribute name starts when a name begins from before- or after-attribute-name.
	private static bool StartsAttribute(int state, int next) =>
		next == AttributeNameState && state is BeforeAttributeNameState or AfterAttributeNameState;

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
