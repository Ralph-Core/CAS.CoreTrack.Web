using System.Diagnostics;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Tests.Records;

namespace CAS.CoreTrack.Application.Tests.Text;

public class RichTextTests
{
	private static readonly RichTextLimits Limits = new(4000, 6, 1_048_576, 2000, 4000, 10, 600, 10_000_000, 100);
	private static readonly RichTextMessages Messages = new("required", "text", "images", "bad", "large", "tables", "total");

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

	private static string Nested(int depth, string open = "<div>", string close = "</div>") =>
		"<p>x</p>" + string.Concat(Enumerable.Repeat(open, depth)) + "y" + string.Concat(Enumerable.Repeat(close, depth));

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void PreCheck_passes_null_and_empty(string? raw) =>
		Assert.Null(RichText.PreCheck(raw, Limits, Messages));

	[Fact]
	public void PreCheck_passes_at_100_levels()
	{
		Assert.Null(RichText.PreCheck(Nested(100), Limits, Messages));
		Assert.Null(RichText.PreCheck(Nested(50, "<ul><li>", "</li></ul>"), Limits, Messages));
	}

	[Fact]
	public void PreCheck_refuses_101_levels()
	{
		Assert.Equal("total", RichText.PreCheck(Nested(101), Limits, Messages));
		Assert.Equal("total", RichText.PreCheck(Nested(51, "<ul><li>", "</li></ul>"), Limits, Messages));
	}

	[Fact]
	public void PreCheck_refuses_over_the_length_cap()
	{
		Assert.Null(RichText.PreCheck(new string('x', 10_000_000), Limits, Messages));
		Assert.Equal("total", RichText.PreCheck(new string('x', 10_000_001), Limits, Messages));
	}

	[Fact]
	public void PreCheck_void_elements_and_self_closed_br_do_not_nest()
	{
		var voids = string.Concat(Enumerable.Repeat(
			"<br><br/><BR /><img src=x><img src=x/><hr><wbr><input><meta><link><col><area><base><source><track><embed><param>", 50));

		Assert.Null(RichText.PreCheck("<p>" + voids + "</p>", Limits, Messages));
	}

	[Fact]
	public void PreCheck_comments_and_declarations_do_not_nest() =>
		Assert.Null(RichText.PreCheck(
			"<p>a" + string.Concat(Enumerable.Repeat("<!-- <div><div><div> --><!doctype html><!---->", 200)) + "</p>", Limits, Messages));

	[Fact]
	public void PreCheck_passes_a_quill_document()
	{
		var paragraph = "<p>Score <strong>92</strong>, <em>up</em> from <u>88</u>.<br></p>";
		var list = "<ol><li data-list=\"bullet\">a</li><li data-list=\"ordered\">b</li></ol>";
		var row = "<tr>" + string.Concat(Enumerable.Repeat("<td data-row=\"row-1\">1</td>", 10)) + "</tr>";
		var table = "<table><tbody>" + string.Concat(Enumerable.Repeat(row, 60)) + "</tbody></table>";
		var image = "<p><img src=\"" + TestPngs.DataUrl + "\"></p>";
		var doc = string.Concat(Enumerable.Repeat(paragraph + list + table + image, 10));

		Assert.Null(RichText.PreCheck(doc, Limits, Messages));
	}

	[Fact]
	public void PreCheck_closing_tags_match_case_insensitively() =>
		Assert.Null(RichText.PreCheck("<P>" + string.Concat(Enumerable.Repeat("<DIV>x</div><Div>y</DIV>", 500)) + "</p>", Limits, Messages));

	// The parser opens a non-void element even when it ends in "/>", and ignores an end tag that matches nothing:
	// neither may hide real nesting from the scan.
	[Theory]
	[InlineData("<div/>", "")]
	[InlineData("<div></x>", "")]
	[InlineData("<div></>", "")]
	[InlineData("<div><b id=1></div>", "")]
	// An end tag inside a comment, an attribute value or raw text is not markup; it must not close a level.
	[InlineData("<div><!--</div>-->", "")]
	[InlineData("<div><!-- -></div>-->", "")]
	[InlineData("<div><img title=\"></div>\">", "")]
	[InlineData("<div><img title = '></div>'>", "")]
	[InlineData("<div><textarea></div>", "")]
	[InlineData("<div><script><!--</div>", "")]
	// Names: only ASCII folds and only HTML whitespace ends a name, so these end tags name other elements.
	[InlineData("<div></div\u00A0>", "")]
	[InlineData("<div></d\u0131v>", "")]
	// A void name that is not ASCII is not void.
	[InlineData("<l\u0131nk>", "")]
	public void PreCheck_cannot_be_bypassed_with_unbalanced_tags(string open, string close) =>
		Assert.Equal("total", RichText.PreCheck(Nested(101, open, close), Limits, Messages));

	// SVG and MathML nest void names and self-close with "/>"; after them every tag counts.
	[Fact]
	public void PreCheck_counts_every_tag_inside_svg() =>
		Assert.Equal("total", RichText.PreCheck(
			"<p>x</p><svg>" + string.Concat(Enumerable.Repeat("<source>", 100)), Limits, Messages));

	// The tokenizer's own endings: a comment can end at "<!-->", so the tags after it are real.
	[Theory]
	[InlineData("<!-->")]
	[InlineData("<!--->")]
	[InlineData("<!-- a --!>")]
	[InlineData("<!doctype html>")]
	[InlineData("<?xml x?>")]
	[InlineData("</ x>")]
	public void PreCheck_counts_tags_after_a_short_comment(string comment) =>
		Assert.Equal("total", RichText.PreCheck("<p>x</p>" + comment + string.Concat(Enumerable.Repeat("<div>", 101)), Limits, Messages));

	[Fact]
	public void PreCheck_quoted_greater_than_does_not_end_a_tag() =>
		Assert.Null(RichText.PreCheck(
			"<p>" + string.Concat(Enumerable.Repeat("<a href=\"https://x.test/?a>b\" title='c>d'>x</a>", 500)) + "</p>", Limits, Messages));

	// Plain text is escaped into paragraphs, so its '<' characters never nest.
	[Fact]
	public void PreCheck_does_not_scan_plain_text() =>
		Assert.Null(RichText.PreCheck("if a" + string.Concat(Enumerable.Repeat(" <b", 500)), Limits, Messages));

	[Fact]
	public void PreCheck_scan_is_linear()
	{
		var deep = Nested(100_000);
		var watch = Stopwatch.StartNew();

		Assert.Equal("total", RichText.PreCheck(deep, Limits, Messages));
		Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"PreCheck took {watch.Elapsed}.");
	}

	// The whole 10,000,000 characters are scanned when nothing is too deep.
	[Fact]
	public void PreCheck_scans_a_full_size_shallow_document_quickly()
	{
		const string chunk = "<p><b>x</b> <i>y</i></p>";
		var wide = string.Concat(Enumerable.Repeat(chunk, 10_000_000 / chunk.Length));
		var watch = Stopwatch.StartNew();

		Assert.Null(RichText.PreCheck(wide, Limits, Messages));
		Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"PreCheck took {watch.Elapsed}.");
	}

	[Fact]
	public void ExceedsNesting_counts_open_tags_only()
	{
		Assert.False(RichText.ExceedsNesting("<p><b>x</b></p>", 2));
		Assert.True(RichText.ExceedsNesting("<p><b><i>x</i></b></p>", 2));
		Assert.False(RichText.ExceedsNesting("<p>a</p><p>b</p><p>c</p>", 1));
	}
}
