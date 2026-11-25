using System.Diagnostics;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Tests.Records;

namespace CAS.CoreTrack.Application.Tests.Text;

public class RichTextTests
{
	private static readonly RichTextLimits Limits = new(4000, 6, 1_048_576, 2000, 4000, 10, 600, 10_000_000, 100, 5_000);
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

	private static string Repeat(string value, int count) => string.Concat(Enumerable.Repeat(value, count));

	private static string Nested(int depth, string open = "<div>", string close = "</div>") =>
		"<p>x</p>" + Repeat(open, depth) + "y" + Repeat(close, depth);

	private static string Bold(int count) => string.Concat(Enumerable.Range(1, count).Select(i => $"<b id={i}>"));

	private static string? Pre(string? raw) => RichText.PreCheck(raw, Limits, Messages);

	private static bool Guard(string raw) => RichText.ExceedsStructure(raw, 100, int.MaxValue);

	private static T Fast<T>(Func<T> scan)
	{
		var watch = Stopwatch.StartNew();
		var result = scan();
		Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"The scan took {watch.Elapsed}.");
		return result;
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void PreCheck_passes_null_and_empty(string? raw) => Assert.Null(Pre(raw));

	[Fact]
	public void PreCheck_passes_at_100_levels()
	{
		Assert.Null(Pre(Nested(100)));
		Assert.Null(Pre(Nested(50, "<ul><li>", "</li></ul>")));
	}

	[Fact]
	public void PreCheck_refuses_101_levels()
	{
		Assert.Equal("total", Pre(Nested(101)));
		Assert.Equal("total", Pre(Nested(51, "<ul><li>", "</li></ul>")));
	}

	[Fact]
	public void PreCheck_refuses_over_the_length_cap()
	{
		Assert.Null(Pre(new string('x', 10_000_000)));
		Assert.Equal("total", Pre(new string('x', 10_000_001)));
	}

	[Fact]
	public void PreCheck_void_elements_and_self_closed_br_do_not_nest() =>
		Assert.Null(Pre(
			"<p>" + Repeat("<br><br/><BR /><img src=x><img src=x/><wbr><input><meta><link><col><area><base><source><track><embed><param>", 100) +
			"</p><hr><hr/>"));

	[Fact]
	public void PreCheck_comments_and_declarations_do_not_nest() =>
		Assert.Null(Pre("<p>a" + Repeat("<!-- <div><div><div> --><!doctype html><!----><?x?></ x>", 200) + "</p>"));

	[Fact]
	public void PreCheck_passes_a_quill_document()
	{
		const string paragraph =
			"<p>Score <strong>92</strong>, <em>up</em> from <u>88</u>, " +
			"<a href=\"https://x.test/?a>b\" rel=\"noopener noreferrer\" target=\"_blank\">see</a>.<br></p><p><br></p>";
		const string list = "<ol><li data-list=\"bullet\">a</li><li data-list=\"ordered\">b<br></li></ol>";
		var row = "<tr>" + Repeat("<td data-row=\"row-1\">1</td>", 10) + "</tr>";
		var table = "<table><tbody>" + Repeat(row, 60) + "</tbody></table>";
		var image = "<p><img src=\"" + TestPngs.DataUrl + "\"></p>";

		Assert.Null(Pre(Repeat(paragraph + list, 20) + table + Repeat(image, 6)));
	}

	[Fact]
	public void PreCheck_closing_tags_match_case_insensitively() =>
		Assert.Null(Pre("<P>" + Repeat("<STRONG>x</strong><Em>y</EM>", 500) + "</p>"));

	[Theory]
	[InlineData("<p onclick=x>Keep <script>x</script>it up</p>")]
	[InlineData("<p><style>p{}</style>a</p>")]
	[InlineData("<p><textarea></p><div></textarea>a</p>")]
	[InlineData("<dl><dt>a</dt><dd>b</dd></dl>")]
	[InlineData("<ul><li>a<ul><li>b</li></ul></li></ul>")]
	[InlineData("<table><tr><td>a</td></tr></table>")]
	[InlineData("<p>a</p><div><p>b</p></div>")]
	[InlineData("<p><b>a</b><i>b</i></p><!-- c -->")]
	public void PreCheck_passes_balanced_html(string raw) => Assert.Null(Pre(raw));

	// R8: the parser must build exactly the tree the tags describe.
	[Theory]
	[InlineData("<p><b>x</p>")]
	[InlineData("<p>a</p><p>b")]
	[InlineData("<p>a</p><p>b</p")]
	[InlineData("<p>a</b></p>")]
	[InlineData("<p>a</p></p>")]
	[InlineData("<p>a<br></br></p>")]
	[InlineData("<p>a<style>x</p>")]
	[InlineData("<p><script><!--x</script></p>")]
	// Elements whose content the scan cannot read as plain markup.
	[InlineData("<p>a<svg></svg></p>")]
	[InlineData("<p>a<math></math></p>")]
	[InlineData("<p>a</p><select><option>x</option></select>")]
	[InlineData("<p>a</p><template>x</template>")]
	[InlineData("<p>a</p><noscript>x</noscript>")]
	// Start tags the parser answers by closing elements itself.
	[InlineData("<p><div>x</div></p>")]
	[InlineData("<p>a<hr></p>")]
	[InlineData("<p>a<table></table></p>")]
	[InlineData("<ul><li>a<li>b</li></li></ul>")]
	[InlineData("<p>a</p><li>x</li>")]
	[InlineData("<p>a</p><div><dt>x</dt></div>")]
	[InlineData("<p><a href=x>a<a href=y>b</a></a></p>")]
	[InlineData("<p><button>a<button>b</button></button></p>")]
	public void R8_PreCheck_refuses_unbalanced_html(string raw) => Assert.Equal("total", Pre(raw));

	// R8: a formatting tag closed by the parser is re-opened in every later paragraph (129 KB took 12 s, 11 MB out).
	// 4,800 paragraphs stay under the tag cap, so only the balance rule refuses it.
	[Fact]
	public void R8_formatting_amplification_is_refused() =>
		Assert.Equal("total", Fast(() => Pre("<p>x</p><p>" + Bold(97) + "</p>" + Repeat("<p>x</p>", 4_800))));

	// The same amplification with every tag closed: the block or list item closes the formatting tags first.
	[Theory]
	[InlineData("<p>", "<div>x</div>", "</p>")]
	[InlineData("<ul><li>", "<li>x</li>", "</li></ul>")]
	public void R8_balanced_amplification_is_refused(string open, string repeated, string close) =>
		Assert.Equal("total", Fast(() => Pre(open + Bold(97) + Repeat(repeated, 4_800) + Repeat("</b>", 97) + close)));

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
		Assert.Equal("total", Fast(() => Pre("<p>" + Repeat("x<br>", 100_000) + "</p>")));
	}

	[Fact]
	public void R8_PreCheck_caps_plain_text_lines()
	{
		Assert.Null(Pre(Repeat("a\r\n", 4_999) + "a"));
		Assert.Equal("total", Pre(Repeat("a\n", 5_000) + "a"));
	}

	// The guard (no balance) still cannot be fooled into counting fewer levels than the parser opens.
	[Theory]
	[InlineData("<div/>")]
	[InlineData("<div></x>")]
	[InlineData("<div></>")]
	[InlineData("<div><b id=1></div>")]
	// An end tag inside a comment or an attribute value is not markup; it must not close a level.
	[InlineData("<div><!--</div>-->")]
	[InlineData("<div><!-- -></div>-->")]
	[InlineData("<div><img title=\"></div>\">")]
	[InlineData("<div><img title = '></div>'>")]
	// A script with "<!--" may end later than its first end tag; the scan stops trusting end tags.
	[InlineData("<div><script><!--</script>")]
	// Names: only ASCII folds and only HTML whitespace ends a name, so these end tags name other elements.
	[InlineData("<div></div >")]
	[InlineData("<div></dıv>")]
	// A void name that is not ASCII is not void.
	[InlineData("<lınk>")]
	public void Nesting_cannot_be_hidden(string unit)
	{
		Assert.True(Guard(Nested(101, unit, "")));
		Assert.Equal("total", Pre(Nested(101, unit, "")));
	}

	// SVG and MathML nest void names and self-close with "/>"; after them every tag counts.
	[Fact]
	public void Guard_counts_every_tag_inside_svg() =>
		Assert.True(Guard("<p>x</p><svg>" + Repeat("<source>", 100)));

	// The tokenizer's own endings: a comment can end at "<!-->", so the tags after it are real.
	[Theory]
	[InlineData("<!-->")]
	[InlineData("<!--->")]
	[InlineData("<!-- a --!>")]
	[InlineData("<!doctype html>")]
	[InlineData("<?xml x?>")]
	[InlineData("</ x>")]
	public void Guard_counts_tags_after_a_short_comment(string comment) =>
		Assert.True(Guard("<p>x</p>" + comment + Repeat("<div>", 101)));

	// Text the parser does not read as markup is not counted: a comment, raw text to its end tag or to the end.
	[Theory]
	[InlineData("<p>x</p><!--", "-->")]
	[InlineData("<p>x</p><textarea>", "</textarea>")]
	[InlineData("<p>x</p><textarea>", "")]
	[InlineData("<p>x</p><style>", "</STYLE >")]
	public void Guard_does_not_count_text(string before, string after) =>
		Assert.False(Guard(before + Repeat("<div>", 200) + after));

	[Fact]
	public void PreCheck_quoted_greater_than_does_not_end_a_tag() =>
		Assert.Null(Pre("<p>" + Repeat("<a href=\"https://x.test/?a>b\" title='c>d'>x</a>", 500) + "</p>"));

	// Plain text is escaped into paragraphs, so its '<' characters never nest.
	[Fact]
	public void PreCheck_does_not_scan_plain_text() =>
		Assert.Null(Pre("if a" + Repeat(" <b", 500)));

	[Fact]
	public void PreCheck_scan_is_linear() =>
		Assert.Equal("total", Fast(() => Pre(Nested(100_000))));

	// A full 10,000,000 characters are scanned when nothing is too deep: long text, and long image sources.
	[Fact]
	public void PreCheck_scans_a_full_size_document_quickly()
	{
		Assert.Null(Fast(() => Pre("<p>" + Repeat("<b>" + new string('x', 5_990) + "</b>", 1_666) + "</p>")));
		Assert.Null(Fast(() => Pre(Repeat("<p><img src=\"data:image/png;base64," + new string('A', 1_600_000) + "\"></p>", 6))));
	}

	// R8 (a): each comment's end is found in one forward pass, whichever terminator the input uses.
	[Theory]
	[InlineData("<!--a-->")]
	[InlineData("<!--a--!>")]
	public void R8_comment_scan_is_linear(string comment)
	{
		var raw = "<p>x</p>" + Repeat(comment, 9_999_000 / comment.Length);

		Assert.Null(Fast(() => Pre(raw)));
		Assert.False(Fast(() => Guard(raw)));
	}

	[Fact]
	public void ExceedsStructure_counts_levels_and_tags()
	{
		Assert.False(RichText.ExceedsStructure("<p><b>x</b></p>", 2, 10));
		Assert.True(RichText.ExceedsStructure("<p><b><i>x</i></b></p>", 2, 10));
		Assert.False(RichText.ExceedsStructure("<p>a</p><p>b</p><p>c</p>", 1, 3));
		Assert.True(RichText.ExceedsStructure("<p>a</p><p>b</p><p>c</p>", 1, 2));
		Assert.True(RichText.ExceedsStructure("a\nb\nc", 1, 2));
	}
}
