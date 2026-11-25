using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Tests.Records;

namespace CAS.CoreTrack.Application.Tests.Text;

public class RichTextTests
{
	private static readonly RichTextLimits Limits = new(4000, 6, 1_048_576, 2000, 4000, 10, 600, 10_000_000);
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
}
