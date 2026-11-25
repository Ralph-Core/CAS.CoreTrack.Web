using System.Diagnostics;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Tests.Records;

namespace CAS.CoreTrack.Application.Tests.Text;

[Collection(TimingCollection.Name)]
public class RichTextTests
{
	private static readonly RichTextLimits Limits = new(4000, 6, 1_048_576, 2000, 4000, 10, 600, 10_000_000, 100, 5_000);
	private static readonly RichTextMessages Messages = new("required", "text", "images", "bad", "large", "tables", "total", "unsupported");

	private static string Png(int w, int h, int size = 0)
	{
		var header = TestPngs.Header(w, h);
		var bytes = new byte[Math.Max(size, header.Length)];
		header.CopyTo(bytes, 0);
		return TestPngs.ToDataUrl(bytes);
	}

	private static string Jpeg(int w, int h) => "data:image/jpeg;base64," + Convert.ToBase64String(
	[
		0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 0x08, (byte)(h >> 8), (byte)h, (byte)(w >> 8), (byte)w, 0x01, 0x01, 0x11, 0x00,
	]);

	private static RichTextContent Content(int text = 10, int tables = 0, int cells = 0, int total = 100, params string[] images) =>
		new(new string('x', total), text, tables, cells, images);

	[Theory]
	[InlineData("<p>a</p>", true)]
	[InlineData("  <TABLE>", true)]
	[InlineData("<img src=x>", true)]
	[InlineData("<ol><li>a</li></ol>", true)]
	[InlineData("<b>urgent</b> see below", false)]
	[InlineData("Score < 80", false)]
	[InlineData("", false)]
	[InlineData(null, false)]
	[InlineData("plain", false)]
	public void IsHtml_follows_the_legacy_rule(string? value, bool expected) =>
		Assert.Equal(expected, RichText.IsHtml(value));

	[Fact]
	public void PlainTextToHtml_escapes() =>
		Assert.Equal("<p>Score &lt; 80 &amp; late</p><p>next</p>", RichText.PlainTextToHtml("Score < 80 & late\nnext"));

	[Fact]
	public void PlainTextToHtml_empty_line_is_a_break() =>
		Assert.Equal("<p>a</p><p><br></p><p>b</p>", RichText.PlainTextToHtml("a\r\n\r\nb"));

	[Fact]
	public void Check_passes_at_every_limit()
	{
		var image = Png(2000, 4000, 1_048_576);
		var content = Content(4000, 10, 600, 10_000_000, Enumerable.Repeat(image, 6).ToArray());
		Assert.Null(RichText.Check(content, Limits, Messages));
	}

	public static TheoryData<string, RichTextContent> Failures() => new()
	{
		{ "text", Content(text: 4001) },
		{ "images", Content(images: Enumerable.Repeat(TestPngs.DataUrl, 7).ToArray()) },
		{ "bad", Content(images: "data:image/gif;base64,R0lGODlhAQABAAAAACw=") },
		{ "large", Content(images: Png(2001, 10)) },
		{ "large", Content(images: Png(10, 4001)) },
		{ "large", Content(images: Png(10, 10, 1_048_577)) },
		{ "large", Content(images: Jpeg(40000, 40000)) },
		{ "tables", Content(tables: 11) },
		{ "tables", Content(tables: 1, cells: 601) },
		{ "total", Content(total: 10_000_001) },
		{ "required", Content(text: 0) },
		{ "text", Content(text: 4001, images: Enumerable.Repeat(TestPngs.DataUrl, 7).ToArray()) },
		// The length cap runs before decoding: '!' is not base64, so only the cap can answer "large".
		{ "bad", Content(images: "data:image/png;base64," + new string('!', 1_398_104)) },
		{ "large", Content(images: "data:image/png;base64," + new string('!', 1_398_104 + 1)) },
		{ "bad", Content(images: "data:image/jpeg;base64," + new string('!', 1_398_104)) },
		{ "large", Content(images: "data:image/jpeg;base64," + new string('!', 1_398_104 + 1)) },
		// An empty payload is not an image.
		{ "bad", Content(images: "data:image/png;base64,") },
	};

	[Theory]
	[MemberData(nameof(Failures))]
	public void Check_reports_the_first_failure_in_order(string expected, RichTextContent content) =>
		Assert.Equal(expected, RichText.Check(content, Limits, Messages));

	[Fact]
	public void Image_only_and_table_only_are_not_empty()
	{
		Assert.False(RichText.IsEmpty(Content(text: 0, images: TestPngs.DataUrl)));
		Assert.False(RichText.IsEmpty(Content(text: 0, tables: 1)));
		Assert.True(RichText.IsEmpty(Content(text: 0)));
	}

	private static string Repeat(string value, int count) => string.Concat(Enumerable.Repeat(value, count));

	// A paragraph nested depth levels deep (the p is the first level).
	private static string Nested(int depth, string open = "<b>", string close = "</b>") =>
		"<p>" + Repeat(open, depth - 1) + "y" + Repeat(close, depth - 1) + "</p>";

	private static string Bold(int count) => string.Concat(Enumerable.Range(1, count).Select(i => $"<b id=\"{i}\">"));

	private static string? Pre(string? raw) => RichText.PreCheck(raw, Limits, Messages);

	private static bool Guard(string raw) => RichText.ExceedsStructure(raw, 100, int.MaxValue, 16);

	// Linear-time budget: the old quadratic scans took 6 to 697 s on ~10 MB, so 5 s still catches them by a wide margin
	// but tolerates a loaded machine. The scan is warmed up on a small input and only the call itself is timed.
	private static readonly TimeSpan Budget = TimeSpan.FromSeconds(5);

	private static T Fast<T>(Func<T> scan)
	{
		_ = Pre("<p>x</p>");
		_ = Guard("<p>x</p>");
		var watch = Stopwatch.StartNew();
		var result = scan();
		watch.Stop();
		Assert.True(watch.Elapsed < Budget, $"The scan took {watch.Elapsed}.");
		return result;
	}

	// ---- PreCheck: what the editor emits passes ----

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void PreCheck_passes_null_and_empty(string? raw) => Assert.Null(Pre(raw));

	[Fact]
	public void R9_PreCheck_passes_a_quill_document()
	{
		const string paragraph =
			"<p>Score <strong><em>92</em></strong>,&nbsp;<em>up</em> from <u>88</u> &lt; 90 &amp; <b>b</b> <i>i</i>, " +
			"<a href=\"https://x.test/?a=1&amp;b=2\" rel=\"noopener noreferrer\" target=\"_blank\">see</a>.<br></p><p><br></p>";
		const string list =
			"<ol><li data-list=\"bullet\"><span class=\"ql-ui\" contenteditable=\"false\"></span>a</li>" +
			"<li data-list=\"ordered\"><span class=\"ql-ui\" contenteditable=\"false\"></span>b<br></li></ol><ul><li>c</li></ul>";
		var row = "<tr>" + Repeat("<td data-row=\"row-1\">1</td>", 10) + "</tr>";
		var table = "<table><thead><tr><th>h</th></tr></thead><tbody>" + Repeat(row, 60) + "</tbody></table>";
		var image = "<p><img src=\"" + TestPngs.DataUrl + "\"></p><img src=\"" + TestPngs.DataUrl + "\"/>";

		Assert.Null(Pre(Repeat(paragraph + "\n" + list, 20) + table + "\n  " + Repeat(image, 3)));
	}

	// Task 6: what RichTextField's onChange delivered in Chromium (react-quill-new 3.8.3, Quill 2.0.3, tables and
	// images on), captured on the /dev inputs demo. The first document: bold, italic and underline; a numbered and a
	// bulleted list; a link; an empty line; a pasted Excel range (3 x 4); a pasted PNG; a pasted nested list
	// (flattened: indent is off). The second: "Insert table" (3 x 3) after a line, with bold text in one cell.
	// Quill writes <table style="border: 1px solid #000;">; the client's cleanEditorHtml removes the style.
	private const string RealEditorDocument =
		"""<p><strong>bold</strong> plain <em>italic</em> and <u>underline</u></p><ol><li>first</li><li>second</li></ol><ul><li>bullet</li></ul><p><a href="https://example.com/policy?a=1&amp;b=2" rel="noopener noreferrer" target="_blank">see the policy</a></p><p></p><p>after an empty line</p><table><tbody><tr><td data-row="1">Metric</td><td data-row="1">Week 1</td><td data-row="1">Week 2</td><td data-row="1">Target</td></tr><tr><td data-row="2">AHT</td><td data-row="2">312</td><td data-row="2">298</td><td data-row="2">300</td></tr><tr><td data-row="3">CSAT</td><td data-row="3">91%</td><td data-row="3">94%</td><td data-row="3">90%</td></tr></tbody></table><p><img src="data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAACgAAAAUCAYAAAD/Rn+7AAAAQUlEQVR4AezSwQ0AAAQEQdGIKlSsUIrYj8dKPC+RcTnV+3kzno8H0gcpqCAVoHk7qCAVoHk7qCAVoHk7qCAVoPkDAAD//97vId8AAAAGSURBVAMAJGVOmTAHE6cAAAAASUVORK5CYII="></p><ul><li>outer</li><li>inner</li></ul><ol><li>n1</li><li>n2</li></ol><p></p>""";

	private const string RealEditorInsertedTable =
		"""<p>Intro line</p><table><tbody><tr><td data-row="row-97pu"><strong>Cell</strong></td><td data-row="row-97pu"></td><td data-row="row-97pu"></td></tr><tr><td data-row="row-6amy"></td><td data-row="row-6amy"></td><td data-row="row-6amy"></td></tr><tr><td data-row="row-yhfd"></td><td data-row="row-yhfd"></td><td data-row="row-yhfd"></td></tr></tbody></table><p></p>""";

	[Theory]
	[InlineData(RealEditorDocument)]
	[InlineData(RealEditorInsertedTable)]
	public void R9_real_editor_output_passes_PreCheck(string raw) => Assert.Null(Pre(raw));

	[Fact]
	public void R9_PreCheck_allows_eight_distinct_attributes() =>
		Assert.Null(Pre("<p a=\"1\" b=\"2\" c d=\"\" e-f=\"5\" g1=\"6\" h=\"7&gt;\" i=\"8\">x</p>"));

	// ---- PreCheck: one test per grammar rule, each refused as Unsupported ----

	// Rule 1: no "<!" or "<?" anywhere.
	[Theory]
	[InlineData("<p>a<!-- c --></p>")]
	[InlineData("<p>a</p><!doctype html>")]
	[InlineData("<p>a<!x></p>")]
	[InlineData("<p>a<?xml x?></p>")]
	public void R9_rule_1_comments_and_declarations_are_unsupported(string raw) => Assert.Equal("unsupported", Pre(raw));

	// Rule 2: every '<' starts a well-formed tag of an allowed, lowercase name.
	[Theory]
	[InlineData("<p><s>a</s></p>")]
	[InlineData("<p>a</p><div>b</div>")]
	[InlineData("<p><script>x</script></p>")]
	[InlineData("<P>a</P>")]
	[InlineData("<p>a</P>")]
	[InlineData("<p>a < b</p>")]
	[InlineData("<p>a</p><")]
	[InlineData("<p>a</p >")]
	[InlineData("<p>a</ p>")]
	public void R9_rule_2_tag_names_are_unsupported(string raw) => Assert.Equal("unsupported", Pre(raw));

	[Theory]
	[InlineData("<p class='x'>a</p>")]
	[InlineData("<p class=x>a</p>")]
	[InlineData("<p class = \"x\">a</p>")]
	[InlineData("<p a=\"1\"b=\"2\">a</p>")]
	[InlineData("<p a=\"x<y\">a</p>")]
	[InlineData("<p Class=\"x\">a</p>")]
	[InlineData("<p 1a=\"x\">a</p>")]
	[InlineData("<p a_b=\"x\">a</p>")]
	[InlineData("<p a=\"1\" a=\"2\">a</p>")]
	[InlineData("<p a b c d e f g h i>a</p>")]
	[InlineData("<p a=\"x>a</p>")]
	[InlineData("<p/>")]
	[InlineData("<p>a<b/>c</p>")]
	[InlineData("<p>a<br / ></p>")]
	[InlineData("<p>a</p><p")]
	public void R9_rule_2_attributes_are_unsupported(string raw) => Assert.Equal("unsupported", Pre(raw));

	// R11: a style attribute would reach AngleSharp.Css (9.8 MB of url(x) took 4–5 s); the editor never emits one.
	[Theory]
	[InlineData("<p style=\"color:red\">a</p>")]
	[InlineData("<p><span style=\"\">a</span></p>")]
	[InlineData("<p><a href=\"https://x.test\" style>a</a></p>")]
	[InlineData("<p class=\"x\" style=\"x\">a</p>")]
	public void R11_style_attribute_is_unsupported(string raw) => Assert.Equal("unsupported", Pre(raw));

	[Fact]
	public void R11_other_attributes_named_like_style_pass() =>
		Assert.Null(Pre("<p styles=\"x\" data-style=\"y\" style1=\"z\">a</p>"));

	[Fact]
	public void R11_css_flood_is_refused()
	{
		var raw = "<p style=\"background:" + Repeat("url(x),", 1_400_000) + "url(x)\">x</p>";

		Assert.Equal("unsupported", Fast(() => Pre(raw)));
	}

	// Rule 3: every end tag closes the innermost open element, and nothing is left open.
	[Theory]
	[InlineData("<p><b>x</p>")]
	[InlineData("<p>a</p><p>b")]
	[InlineData("<p>a</b></p>")]
	[InlineData("<p>a</p></p>")]
	[InlineData("<p>a<br></br></p>")]
	[InlineData("<p><b><i>x</b></i></p>")]
	public void R9_rule_3_unbalanced_html_is_unsupported(string raw) => Assert.Equal("unsupported", Pre(raw));

	// Rule 4: the content model.
	[Theory]
	[InlineData("<p>a</p>b")]
	[InlineData("<p>a</p><b>x</b>")]
	[InlineData("<p>a</p><br>")]
	[InlineData("<p>a</p><li>x</li>")]
	[InlineData("<p><p>x</p></p>")]
	[InlineData("<p><ol><li>x</li></ol></p>")]
	[InlineData("<p><table><tbody><tr><td>x</td></tr></tbody></table></p>")]
	[InlineData("<ol>x<li>a</li></ol>")]
	[InlineData("<ol><p>a</p></ol>")]
	[InlineData("<ol><li><ol><li>a</li></ol></li></ol>")]
	[InlineData("<ol><li><p>a</p></li></ol>")]
	[InlineData("<table><tr><td>a</td></tr></table>")]
	[InlineData("<table>x<tbody><tr><td>a</td></tr></tbody></table>")]
	[InlineData("<table><tbody><td>a</td></tbody></table>")]
	[InlineData("<table><tbody><tr>x<td>a</td></tr></tbody></table>")]
	[InlineData("<table><tbody><tr><b>x</b></tr></tbody></table>")]
	[InlineData("<table><tbody><tr><td><table><tbody><tr><td>a</td></tr></tbody></table></td></tr></tbody></table>")]
	[InlineData("<table><tbody><tr><td><p>a</p></td></tr></tbody></table>")]
	[InlineData("<p><a href=\"x\">a<a href=\"y\">b</a></a></p>")]
	[InlineData("<p><a href=\"x\"><b><a href=\"y\">b</a></b></a></p>")]
	[InlineData("<p><b><p>x</p></b></p>")]
	public void R9_rule_4_content_model_is_unsupported(string raw) => Assert.Equal("unsupported", Pre(raw));

	// ---- PreCheck: size limits stay TooLarge ----

	[Fact]
	public void PreCheck_passes_at_100_levels_and_refuses_101()
	{
		Assert.Null(Pre(Nested(100)));
		Assert.Null(Pre(Nested(100, "<span>", "</span>")));
		Assert.Equal("total", Pre(Nested(101)));
	}

	// R19: plain text is bounded by its escaped size, so the raw cap leaves room for its "<p></p>" (7).
	[Fact]
	public void PreCheck_refuses_over_the_length_cap()
	{
		Assert.Null(Pre(new string('x', 10_000_000 - 7)));
		Assert.Equal("total", Pre(new string('x', 10_000_000 - 6)));
		Assert.Equal("total", Pre(new string('x', 10_000_001)));
		Assert.Equal("total", Pre("<p>" + new string('x', 10_000_000) + "</p>"));
	}

	// ---- PreCheck: R19, the escaped size is bounded before anything escapes or serialises ----

	// Plain text: each character's bound in PlainTextToHtml + serialisation, and "<p></p>" (7) for the one line.
	[Theory]
	[InlineData('x', 1)]
	[InlineData('&', 5)]
	[InlineData('<', 4)]
	[InlineData('>', 4)]
	[InlineData('"', 6)]
	[InlineData('\'', 6)]
	[InlineData('\u00A0', 6)]
	public void R19_PreCheck_bounds_the_escaped_size_of_plain_text(char c, int size)
	{
		var fits = (10_000_000 - 7) / size;

		Assert.Null(Pre(new string(c, fits)));
		Assert.Equal("total", Pre(new string(c, fits + 1)));
	}

	// HTML: each unit's bound in the serialised output, and the paragraph's tags (7 characters, two '>' at +3 each).
	[Theory]
	[InlineData("x", 1)]
	[InlineData("&amp;", 9)]
	[InlineData("&nbsp;", 10)]
	[InlineData(">", 4)]
	[InlineData("\u00A0", 6)]
	public void R19_PreCheck_bounds_the_escaped_size_of_html(string unit, int size)
	{
		var fits = (10_000_000 - 13) / size;

		Assert.Null(Pre("<p>" + Repeat(unit, fits) + "</p>"));
		Assert.Equal("total", Pre("<p>" + Repeat(unit, fits + 1) + "</p>"));
	}

	// The final review's three inputs (stored up to ~60 MB, 770 MB to 1.1 GB allocated, refused only by Check), and
	// two more: an ampersand flood and the per-line "<p></p>" (5,000 lines of near 10 MB).
	private static readonly Dictionary<string, Func<string>> EscapingFloods = new()
	{
		["html-nbsp"] = () => "<p>a" + new string('\u00A0', 9_999_000) + "</p>",
		["plain-nbsp"] = () => "a" + new string('\u00A0', 9_999_000),
		["plain-less-than-space"] = () => "a" + Repeat("< ", 4_999_000),
		["plain-ampersands"] = () => new string('&', 9_999_000),
		["plain-lines"] = () => Repeat("a\n", 4_999) + new string('x', 9_980_000),
	};

	public static TheoryData<string> EscapingFloodNames() => new(EscapingFloods.Keys);

	/// <summary>Builds one of the review's escaping floods (also used by the service tests).</summary>
	public static string EscapingFlood(string name) => EscapingFloods[name]();

	[Theory]
	[MemberData(nameof(EscapingFloodNames))]
	public void R19_escaping_floods_are_refused_by_PreCheck(string flood)
	{
		var raw = EscapingFlood(flood);

		Assert.Equal("total", Fast(() => Pre(raw)));
	}

	// R19 / review Minor 1: an empty line is "<p><br></p>", two tags. "a\n" + 3,000 x "\n" stored 6,001 tags.
	[Fact]
	public void R19_empty_lines_count_two_tags()
	{
		Assert.Equal("total", Pre("a\n" + new string('\n', 3_000)));

		// "a" and n empty lines: 1 + 2n tags.
		Assert.Null(Pre("a" + new string('\n', 2_499)));
		Assert.Equal("total", Pre("a" + new string('\n', 2_500)));
		Assert.Null(Pre(Repeat("a\r\n", 4_999) + "a"));
	}

	[Fact]
	public void R8_PreCheck_caps_start_tags()
	{
		Assert.Null(Pre("<p>" + Repeat("<b>x</b>", 4_999) + "</p>"));
		Assert.Equal("total", Pre("<p>" + Repeat("<b>x</b>", 5_000) + "</p>"));
	}

	// Void tags are nodes too: 100,000 <br> (400 KB) took 13 s to sanitise.
	[Fact]
	public void R8_PreCheck_counts_void_tags()
	{
		Assert.Null(Pre("<p>" + Repeat("x<br>", 4_999) + "</p>"));
		var raw = "<p>" + Repeat("x<br>", 100_000) + "</p>";
		Assert.Equal("total", Fast(() => Pre(raw)));
	}

	[Fact]
	public void R8_PreCheck_caps_plain_text_lines()
	{
		Assert.Null(Pre(Repeat("a\r\n", 4_999) + "a"));
		Assert.Equal("total", Pre(Repeat("a\n", 5_000) + "a"));
	}

	// Plain text is escaped into paragraphs, so its '<' characters are never markup.
	[Fact]
	public void PreCheck_does_not_scan_plain_text() =>
		Assert.Null(Pre("if a" + Repeat(" <b <!-- <?", 500)));

	// ---- PreCheck: the reviewers' inputs ----

	// R9: "<!--" + 6,500 x "--!" made AngleSharp recurse until a stack overflow killed the process.
	[Fact]
	public void R9_comment_recursion_input_is_refused()
	{
		var raw = "<p>x</p><!--" + Repeat("--!", 6_500);

		Assert.Equal("unsupported", Fast(() => Pre(raw)));
		Assert.True(Fast(() => Guard(raw)));
	}

	// R9: one tag with about 1.2M distinct attributes (9.9 MB) took 216 s to sanitise.
	[Fact]
	public void R9_attribute_flood_is_refused()
	{
		var flood = new System.Text.StringBuilder("<p");
		for (var k = 0; flood.Length < 9_900_000; k++) flood.Append(" a").Append(k);
		var raw = flood.Append(">x</p>").ToString();

		Assert.Equal("unsupported", Fast(() => Pre(raw)));
		Assert.True(Fast(() => Guard(raw)));
	}

	// R9: text and formatting tags inside a table row are moved out by the parser and re-opened (54 KB, 4 s, 3.3 MB).
	[Fact]
	public void R9_table_amplification_is_refused()
	{
		var raw = "<p>x</p><table><tbody><tr>" + Bold(96) + Repeat("x<td>y</td>", 4_800) + Repeat("</b>", 96) +
			"</tr></tbody></table>";

		Assert.Equal("unsupported", Fast(() => Pre(raw)));
	}

	// R8: formatting tags closed by the parser are re-opened in every later block.
	[Theory]
	[InlineData("<p>x</p><p>", "", "<p>x</p>", "</p>")]
	[InlineData("<p>", "", "<div>x</div>", "</p>")]
	[InlineData("<ul><li>", "", "<li>x</li>", "</li></ul>")]
	public void R8_amplification_is_refused(string open, string middle, string repeated, string close)
	{
		var raw = open + Bold(97) + middle + Repeat(repeated, 4_800) + Repeat("</b>", 97) + close;

		Assert.Equal("unsupported", Fast(() => Pre(raw)));
	}

	// ---- Timing: the reviewers' ~10 MB probes, each scan in linear time ----

	private static string Fill(string head, string unit, string tail, int length = 9_990_000) =>
		head + Repeat(unit, (length - head.Length - tail.Length) / unit.Length) + tail;

	private static readonly Dictionary<string, Func<string>> Probes = new()
	{
		["comments"] = () => Fill("<p>x</p>", "<!--a-->", ""),
		["comments-bang"] = () => Fill("<p>x</p>", "<!--a--!>", ""),
		["dashes"] = () => Fill("<p>x</p><!--", "-", ""),
		["dash-bang"] = () => Fill("<p>x</p><!--", "--!", ""),
		["unterminated-comments"] = () => Fill("<p>x</p>", "<!-", ""),
		["textarea-near-end"] = () => Fill("<p>x</p><textarea>", "</textare", ""),
		["textareas"] = () => Fill("<p>x</p>", "<textarea></textarea>", ""),
		["scripts"] = () => Fill("<p>x</p>", "<script>a</script>", ""),
		["script-late-comment"] = () => Fill("<p>x</p><script>", "a", "<!--</script>"),
		["unterminated-quote"] = () => Fill("<p>x</p><p a=\"", "x", ""),
		["empty-attributes"] = () => Fill("<p>x</p><p ", "a=\"\" ", ">x</p>"),
		["long-name"] = () => Fill("<p>x</p><", "a", ">"),
		["long-name-pair"] = () => { var n = new string('a', 4_000_000); return "<p>x</p><" + n + ">x</" + n + ">"; },
		["less-than"] = () => Fill("<p>x</p>", "<", ""),
		["less-than-slash"] = () => Fill("<p>x</p>", "</", ""),
		["question"] = () => Fill("<p>x</p>", "<?", ""),
		["unterminated-declarations"] = () => Fill("<p>x</p>", "<!", ""),
		["unterminated-end-tags"] = () => Fill("<p>x</p>", "</a", ""),
		["unterminated-tags"] = () => Fill("<p>x</p>", "<a ", ""),
		["equals-quote"] = () => Fill("<p>x</p><p ", "= '", ""),
		["repeated-attribute"] = () => Fill("<p", " a", ">x</p>"),
		["repeated-href"] = () => "<p><a" + Repeat(" href=\"https://x\"", 500_000) + ">x</a></p>",
		["entities"] = () => Fill("<p>", "&amp;", "</p>"),
		["long-entity"] = () => Fill("<p>&", "a", "</p>"),
		["numeric-entity"] = () => Fill("<p>&#", "0", "</p>"),
		["whitespace"] = () => Fill("<p>", " \n", "x</p>"),
		["nul"] = () => Fill("<p>", "\0", "</p>"),
		["huge-image"] = () => "<p><img src=\"data:image/png;base64," + new string('A', 9_900_000) + "\"></p>",
		["huge-href"] = () => "<p><a href=\"https://x.test/" + new string('a', 9_900_000) + "\">x</a></p>",
		["long-text"] = () => "<p>" + Repeat("<b>" + new string('x', 5_990) + "</b>", 1_666) + "</p>",
		["deep-paragraphs"] = () => Repeat(Nested(100), 9_990_000 / Nested(100).Length / 100),
		["svg-attributes"] = () => Fill("<p>x</p><svg><g", " a", ">x"),
		["math-attributes"] = () => Fill("<p>x</p><math><mi", " a", ">x"),
		["svg-long-value"] = () => Fill("<p>x</p><svg><g a=\"", "x", "\">"),
		["svg-long-name"] = () => Fill("<p>x</p><svg><g ", "a", ">"),
		["svg-quotes"] = () => Fill("<p>x</p><svg><g", " a=\"\" b='' c=d", ">"),
		["svg-text"] = () => Fill("<p>x</p><svg>", "x < y = \"z\" ", ""),
		["svg-end-tags"] = () => Fill("<p>x</p><svg>", "</a b=\"c' d='e\" f=g ", ""),
	};

	public static TheoryData<string> ProbeNames() => new(Probes.Keys);

	[Theory]
	[MemberData(nameof(ProbeNames))]
	public void R9_full_size_probes_scan_in_linear_time(string probe)
	{
		var raw = Probes[probe]();

		Fast(() => Pre(raw));
		Fast(() => Guard(raw));
	}

	// ---- The sanitiser's guard (ExceedsStructure): no balance, depth counted high, never low ----

	[Fact]
	public void Guard_refuses_more_than_16_attributes_in_a_tag()
	{
		static string Tag(int attributes) =>
			"<p" + string.Concat(Enumerable.Range(0, attributes).Select(k => $" a{k}")) + ">x</p>";

		Assert.False(Guard(Tag(16)));
		Assert.True(Guard(Tag(17)));
	}

	[Theory]
	[InlineData("<!-->")]
	[InlineData("<!-- a --!>")]
	[InlineData("<!doctype html>")]
	[InlineData("<?xml x?>")]
	public void Guard_refuses_comments_and_declarations(string comment) =>
		Assert.True(Guard("<p>x</p>" + comment));

	// The parser cannot be made to open more levels than the guard counts.
	[Theory]
	[InlineData("<div/>")]
	[InlineData("<div></x>")]
	[InlineData("<div></>")]
	[InlineData("<div></ x>")]
	[InlineData("<div><b id=1></div>")]
	[InlineData("<div><img title=\"></div>\">")]
	[InlineData("<div><img title = '></div>'>")]
	[InlineData("<div></div >")]
	[InlineData("<div></dıv>")]
	[InlineData("<lınk>")]
	public void Guard_nesting_cannot_be_hidden(string unit) =>
		Assert.True(Guard("<p>x</p>" + Repeat(unit, 101)));

	// SVG and MathML nest void names and self-close with "/>"; after them every tag counts.
	[Fact]
	public void Guard_counts_every_tag_inside_svg() =>
		Assert.True(Guard("<p>x</p><svg>" + Repeat("<source>", 100)));

	private static string Attributes(int count, int start = 0) =>
		string.Concat(Enumerable.Range(start, count).Select(k => $" a{k}"));

	// R11: after an opaque element the guard still allows at most 16 attributes in a tag (start or end tag).
	[Theory]
	[InlineData("svg")]
	[InlineData("math")]
	[InlineData("select")]
	[InlineData("template")]
	[InlineData("frameset")]
	[InlineData("plaintext")]
	[InlineData("noscript")]
	public void R11_guard_counts_attributes_after_opaque_elements(string opaque)
	{
		var head = "<p>x</p><" + opaque + ">";

		Assert.False(Guard(head + "<g" + Attributes(16) + ">x</g>"));
		Assert.True(Guard(head + "<g" + Attributes(17) + ">x"));
		Assert.True(Guard(head + "<g>x</g" + Attributes(17) + ">"));
		Assert.True(Guard(head + "<g a=\"1\" b='2' c=3" + Attributes(14) + ">x"));
	}

	// R11: which "<" opens a tag after an opaque element depends on the tree builder. In each case the a is raw text
	// (the p breaks out of the svg; a script in a select and a style in a template are read as in the head), so its
	// quote opens nothing and the last tag is parsed with all 17 attributes (checked with AngleSharp). Every possible
	// tag start is counted.
	[Theory]
	[InlineData("<p>x</p><svg><p></p><style><a title=\"</style><g", ">\">")]
	[InlineData("<p>x</p><svg><p></p><textarea><a title=\"</textarea><g", ">\">")]
	[InlineData("<p>x</p><select><script><a title='</script><option", ">'>")]
	[InlineData("<p>x</p><template><style><a title='</style><b", ">'>")]
	public void R11_guard_attribute_count_cannot_be_hidden_after_opaque_elements(string before, string after) =>
		Assert.True(Guard(before + Attributes(17) + after));

	// R11: "<svg><g a0 a1 …>" took 0.67 s at 100 KB, 7.4 s at 400 KB and 50.8 s at 1 MB to sanitise.
	[Theory]
	[InlineData("<svg><g")]
	[InlineData("<math><mi")]
	[InlineData("<select><option")]
	public void R11_opaque_attribute_floods_are_refused(string tags)
	{
		var flood = new System.Text.StringBuilder("<p>x</p>" + tags);
		for (var k = 0; flood.Length < 9_900_000; k++) flood.Append(" a").Append(k);
		var raw = flood.Append(">x").ToString();

		Assert.Equal("unsupported", Fast(() => Pre(raw)));
		Assert.True(Fast(() => Guard(raw)));
	}

	// Raw text is text to the parser, up to its end tag or to the end of the input.
	[Theory]
	[InlineData("<p>x</p><textarea>", "</textarea>")]
	[InlineData("<p>x</p><textarea>", "")]
	[InlineData("<p>x</p><style>", "</STYLE >")]
	public void Guard_does_not_count_raw_text(string before, string after) =>
		Assert.False(Guard(before + Repeat("<div>", 200) + after));

	[Fact]
	public void ExceedsStructure_counts_levels_tags_and_lines()
	{
		Assert.False(RichText.ExceedsStructure("<p><b>x</b></p>", 2, 10, 16));
		Assert.True(RichText.ExceedsStructure("<p><b><i>x</i></b></p>", 2, 10, 16));
		Assert.False(RichText.ExceedsStructure("<p>a</p><p>b</p><p>c</p>", 1, 3, 16));
		Assert.True(RichText.ExceedsStructure("<p>a</p><p>b</p><p>c</p>", 1, 2, 16));
		Assert.True(RichText.ExceedsStructure("a\nb\nc", 1, 2, 16));
		Assert.False(RichText.ExceedsStructure("a <!-- b", 1, 2, 16));
	}
}
