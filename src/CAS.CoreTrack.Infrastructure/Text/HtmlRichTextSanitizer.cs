using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using CAS.CoreTrack.Application.Common.Text;
using Ganss.Xss;

namespace CAS.CoreTrack.Infrastructure.Text;

/// <summary>
/// Cleans rich text to the Supervisor Comments allow-list with Ganss.Xss HtmlSanitizer, then measures what is
/// left. Elements: p br strong b em i u ol ul li a table thead tbody tr th td img. Attributes: <c>a[href]</c>
/// (http, https, mailto) with <c>rel="noopener noreferrer"</c> and <c>target="_blank"</c> forced, and
/// <c>img[src]</c> (PNG or JPEG base64 data URLs only). Nothing else: no style, class, id, spans, data-*,
/// event handlers or comments. A removed element keeps its text, except the elements in
/// <see cref="DroppedWithContent"/> (ruling R2). A value that fails the legacy rule (<see cref="RichText.IsHtml"/>)
/// is plain text: it is escaped into paragraphs first, then sanitised like any other value.
/// </summary>
/// <remarks>
/// Configured once in the constructor and never changed, so one instance is safe to share (registered as a
/// singleton). The event handlers are static and keep no state.
/// <para>
/// R7–R9: callers run <see cref="RichText.PreCheck"/> first (the editor's grammar) and answer the user from it.
/// <see cref="Sanitize"/> keeps only cheap absolutes as a guard and refuses with ArgumentException, before any parse:
/// <list type="bullet">
/// <item>input longer than <see cref="MaxInputLength"/>;</item>
/// <item>HTML containing <c>&lt;!</c> or <c>&lt;?</c> (comment parsing recurses up to a stack overflow, which no
/// catch can stop);</item>
/// <item>more than <see cref="MaxAttributes"/> attributes in one tag (the library removes them one by one);</item>
/// <item>more than <see cref="MaxTags"/> tags;</item>
/// <item>nesting deeper than <see cref="MaxNestingDepth"/> (see <see cref="RichText.ExceedsStructure"/>).</item>
/// </list>
/// Balance and the content model are not checked here, so the sanitiser still cleans hostile markup that reaches
/// it. A catchable exception from the parser or the library is rethrown as an ArgumentException; a stack overflow
/// cannot be caught, which is why the guard refuses comments outright.
/// </para>
/// </remarks>
public sealed class HtmlRichTextSanitizer : IRichTextSanitizer
{
	/// <summary>The longest input parsed at all (the spec's whole-comment cap).</summary>
	public const int MaxInputLength = 10_000_000;

	/// <summary>The deepest HTML parsed at all, counted by <see cref="RichText.ExceedsStructure"/>.</summary>
	public const int MaxNestingDepth = 100;

	/// <summary>The most start tags, void ones included (paragraphs, for plain text), parsed at all.</summary>
	public const int MaxTags = 5_000;

	/// <summary>The most attributes one tag may carry and still be parsed.</summary>
	public const int MaxAttributes = 16;

	private const string PngPrefix = "data:image/png;base64,";
	private const string JpegPrefix = "data:image/jpeg;base64,";

	private static readonly string[] AllowedTags =
		["p", "br", "strong", "b", "em", "i", "u", "ol", "ul", "li", "a", "table", "thead", "tbody", "tr", "th", "td", "img"];

	// R2: their content is code, markup for another parser or hidden fallback, never visible text.
	private static readonly HashSet<string> DroppedWithContent = new(StringComparer.OrdinalIgnoreCase)
		{ "script", "style", "template", "iframe", "object", "embed", "svg", "math", "noscript" };

	private static readonly string[] LinkSchemes = ["http://", "https://", "mailto:"];

	private readonly HtmlSanitizer _sanitizer;

	public HtmlRichTextSanitizer()
	{
		// Empty() starts from nothing allowed; every collection below is the whole allow-list.
		var options = HtmlSanitizerOptions.Empty();
		foreach (var tag in AllowedTags) options.AllowedTags.Add(tag);
		// Only these two attributes exist anywhere; PostProcessNode limits them to a and img.
		options.AllowedAttributes.Add("href");
		options.AllowedAttributes.Add("src");
		options.UriAttributes.Add("href");
		options.UriAttributes.Add("src");
		// The library's scheme check runs first; FilterUrl then narrows each scheme to the element it may appear on
		// (data only on img, and only the PNG/JPEG base64 forms).
		foreach (var scheme in new[] { "http", "https", "mailto", "data" }) options.AllowedSchemes.Add(scheme);

		_sanitizer = new HtmlSanitizer(options) { KeepChildNodes = true };
		_sanitizer.RemovingTag += OnRemovingTag;
		_sanitizer.FilterUrl += OnFilterUrl;
		_sanitizer.PostProcessNode += OnPostProcessNode;
	}

	public RichTextContent Sanitize(string? input)
	{
		if (string.IsNullOrEmpty(input)) return new RichTextContent(string.Empty, 0, 0, 0, []);

		// R7–R9 guard, before any parse.
		if (input.Length > MaxInputLength)
			throw new ArgumentException($"Rich text longer than {MaxInputLength} characters is not sanitised.", nameof(input));
		if (RichText.ExceedsStructure(input, MaxNestingDepth, MaxTags, MaxAttributes))
			throw new ArgumentException(
				"Rich text with comments or declarations, more than " +
				$"{MaxAttributes} attributes in a tag, more than {MaxTags} tags or more than {MaxNestingDepth} levels is not sanitised.",
				nameof(input));

		try
		{
			var html = _sanitizer.Sanitize(RichText.IsHtml(input) ? input : RichText.PlainTextToHtml(input));
			return Measure(html);
		}
		catch (Exception e)
		{
			// R8: malformed input can make the parser itself fail (an AngleSharp NullReferenceException was found).
			// A stack overflow is not catchable; the guard above refuses the comment input that caused one.
			throw new ArgumentException("Rich text could not be processed.", nameof(input), e);
		}
	}

	/// <summary>Measures the stored string by parsing it again, as a browser or the PDF renderer will.</summary>
	private static RichTextContent Measure(string html)
	{
		var parser = new HtmlParser();
		using var document = parser.ParseDocument("<!doctype html><html><body>" + html);
		var body = document.Body!;

		var images = body.QuerySelectorAll("img")
			.Select(img => img.GetAttribute("src"))
			.OfType<string>()
			.ToList();

		return new RichTextContent(
			html,
			VisibleLength(body.TextContent),
			body.QuerySelectorAll("table").Length,
			body.QuerySelectorAll("td, th").Length,
			images);
	}

	/// <summary>Length of <paramref name="text"/> with each whitespace run counted as one space, trimmed.</summary>
	private static int VisibleLength(string text)
	{
		var length = 0;
		var pendingSpace = false;
		foreach (var c in text)
		{
			if (char.IsWhiteSpace(c))
			{
				pendingSpace = length > 0;
				continue;
			}

			if (pendingSpace) length++;
			pendingSpace = false;
			length++;
		}

		return length;
	}

	// R2: drop the element and everything inside it instead of keeping its child nodes.
	private static void OnRemovingTag(object? sender, RemovingTagEventArgs e)
	{
		if (!DroppedWithContent.Contains(e.Tag.LocalName)) return;
		e.Tag.Remove();
		e.Cancel = true;
	}

	// Runs after the scheme check. A null SanitizedUrl means the scheme was refused; it is never restored here.
	private static void OnFilterUrl(object? sender, FilterUrlEventArgs e)
	{
		var url = e.SanitizedUrl;
		if (url is null) return;

		e.SanitizedUrl = e.Tag.LocalName switch
		{
			"a" when LinkSchemes.Any(s => url.StartsWith(s, StringComparison.OrdinalIgnoreCase)) => url,
			// Case-sensitive, as RichText.Check and ImageHeaders read them: gif, svg+xml, webp and the rest go.
			"img" when url.StartsWith(PngPrefix, StringComparison.Ordinal)
				|| url.StartsWith(JpegPrefix, StringComparison.Ordinal) => url,
			_ => null,
		};
	}

	// Per-element attributes: href only on a, src only on img. A link opens a new tab without access to this page;
	// an image with no allowed source is removed.
	private static void OnPostProcessNode(object? sender, PostProcessNodeEventArgs e)
	{
		if (e.Node is not IElement element) return;

		switch (element.LocalName)
		{
			case "a":
				element.RemoveAttribute("src");
				element.SetAttribute("rel", "noopener noreferrer");
				element.SetAttribute("target", "_blank");
				break;
			case "img":
				element.RemoveAttribute("href");
				if (!element.HasAttribute("src")) element.Remove();
				break;
			default:
				element.RemoveAttribute("href");
				element.RemoveAttribute("src");
				break;
		}
	}
}
