using System.Text;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Tests.Records;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>
/// BR-SCR-007: rich Supervisor Comments in the scorecard PDF (spec §5, ruling R12). Each case renders the whole
/// scorecard; a layout that cannot be placed would throw from GeneratePdf, so "%PDF" means the document was built.
/// </summary>
public sealed class RichTextPdfTests
{
	static RichTextPdfTests() => QuestPDF.Settings.License = LicenseType.Community;

	private static readonly QuestPdfRenderer Renderer = new();

	private static readonly string SamplePath = Path.Combine(Path.GetTempPath(), "coretrack-rich-comments-sample.pdf");

	// ---- images, drawn by QuestPDF itself so they are real, decodable files ----

	/// <summary>A real <paramref name="width"/> x <paramref name="height"/> image: coloured bands with a label.</summary>
	private static byte[] Picture(int width, int height, ImageFormat format, string label)
	{
		// 96 dpi: one point is 4/3 pixel, so the page in points is 3/4 of the wanted pixels.
		var document = Document.Create(d => d.Page(page =>
		{
			page.Size(new PageSize(width * 0.75f, height * 0.75f));
			page.Margin(0);
			page.Content().Column(c =>
			{
				string[] bands = [Colors.Blue.Lighten3, Colors.Green.Lighten3, Colors.Orange.Lighten3, Colors.Purple.Lighten3];
				const int count = 4;
				for (var i = 0; i < count; i++)
					c.Item().Height(height * 0.75f / count).Background(bands[i]).Padding(2)
						.Text($"{label} - band {i + 1} of {count}").FontSize(Math.Min(24, height * 0.75f / count * 0.4f));
			});
		}));
		return document.GenerateImages(new ImageGenerationSettings { ImageFormat = format, RasterDpi = 96 }).Single();
	}

	private static string DataUrl(byte[] bytes, ImageFormat format) =>
		(format == ImageFormat.Jpeg ? "data:image/jpeg;base64," : "data:image/png;base64,") + Convert.ToBase64String(bytes);

	private static readonly Lazy<string> SmallPng = new(() => DataUrl(Picture(480, 160, ImageFormat.Png, "PNG screenshot"), ImageFormat.Png));
	private static readonly Lazy<string> SmallJpeg = new(() => DataUrl(Picture(360, 240, ImageFormat.Jpeg, "JPEG photo"), ImageFormat.Jpeg));
	private static readonly Lazy<string> TallPng = new(() => DataUrl(Picture(1600, 4000, ImageFormat.Png, "Tall PNG"), ImageFormat.Png));
	private static readonly Lazy<string> TallJpeg = new(() => DataUrl(Picture(1600, 4000, ImageFormat.Jpeg, "Tall JPEG"), ImageFormat.Jpeg));

	/// <summary>Bold, italic, underline, a link, a blank line, both list kinds, a table with a short row, two images.</summary>
	private static string Everything =>
		"<p>Plain, <strong>bold</strong>, <em>italic</em>, <u>underlined</u> and <strong><em><u>all three</u></em></strong>. " +
		"A <a href=\"https://example.test/coaching\" rel=\"noopener noreferrer\" target=\"_blank\">link</a> prints its text; " +
		"&lt;angle brackets&gt; &amp; ampersands are text.</p>" +
		"<p><br></p>" +
		"<ol><li>First numbered</li><li>Second <strong>numbered</strong></li></ol>" +
		"<ul><li>First bullet</li><li>Second <em>bullet</em></li></ul>" +
		"<table><thead><tr><th>Metric</th><th>Target</th><th>Actual</th></tr></thead>" +
		"<tbody><tr><td>AHT</td><td>300</td><td>280</td></tr><tr><td>QA</td><td>95%</td></tr></tbody></table>" +
		"<p>Screenshot one:</p>" +
		$"<p><img src=\"{SmallPng.Value}\"></p>" +
		$"<p>Photo two, inline: <img src=\"{SmallJpeg.Value}\"> and text after it.</p>" +
		"<p>Tall screenshot, scaled onto one page:</p>" +
		$"<p><img src=\"{TallPng.Value}\"></p>" +
		"<p>The end.</p>";

	private static Task<byte[]> Render(string? supervisorComments) =>
		Renderer.RenderAsync(
			ScorecardDocumentService.PdfTemplate, QuestPdfRendererTests.Detail() with { SupervisorComments = supervisorComments });

	private static void AssertPdf(byte[] bytes)
	{
		Assert.NotEmpty(bytes);
		Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
	}

	// ---- rendering ----

	[Fact]
	public async Task Formatting_list_table_and_images_render()
	{
		Assert.True(RichTextPdf.RendersAsHtml(Everything)); // the case really takes the HTML path

		AssertPdf(await Render(Everything));
	}

	public static TheoryData<string, string> TallCases => new()
	{
		{ "alone", "<p><img src=\"{0}\"></p>" },
		{ "after text, little space left", string.Concat(Enumerable.Repeat("<p>Filler line to use up most of the page.</p>", 45)) + "<p><img src=\"{0}\"></p>" },
		{ "inline after text", "<p>Look at this: <img src=\"{0}\"> then this.</p>" },
		{ "in a list item", "<ol><li>Step one <img src=\"{0}\"></li><li>Step two</li></ol>" },
		{ "in a table cell", "<table><tbody><tr><td>Left</td><td><img src=\"{0}\"></td></tr></tbody></table>" },
		{ "six in a row", string.Concat(Enumerable.Repeat("<p><img src=\"{0}\"></p>", 6)) },
	};

	[Theory]
	[MemberData(nameof(TallCases))]
	public async Task Tall_image_is_scaled_onto_one_page(string _, string template)
	{
		var html = template.Replace("{0}", TallPng.Value, StringComparison.Ordinal);
		Assert.True(RichTextPdf.RendersAsHtml(html));

		AssertPdf(await Render(html));
	}

	[Fact]
	public async Task Tall_jpeg_is_scaled_onto_one_page()
	{
		var html = $"<p>Before</p><p><img src=\"{TallJpeg.Value}\"></p><p>After</p>";
		Assert.True(RichTextPdf.RendersAsHtml(html));

		AssertPdf(await Render(html));
	}

	[Fact]
	public void Tall_image_box_fits_one_page()
	{
		// 1600 x 4000 px at 0.75 pt/px is 1200 x 3000 pt: first scaled to the width, then to the page height.
		var (width, height) = RichTextPdf.ImageBox(1600, 4000, maxWidth: 515, maxHeight: 700);

		Assert.Equal(700, height, 3);
		Assert.Equal(280, width, 3);
	}

	[Fact]
	public void Small_image_keeps_its_screen_size()
	{
		// 400 x 200 px is 300 x 150 pt, as a browser shows it at 96 dpi; never enlarged.
		var (width, height) = RichTextPdf.ImageBox(400, 200, maxWidth: 515, maxHeight: 700);

		Assert.Equal(300, width, 3);
		Assert.Equal(150, height, 3);
	}

	[Theory]
	[InlineData("<p><img src=\"data:image/png;base64,AAAA\"></p>")]
	[InlineData("<p><img src=\"data:image/png;base64,\"></p>")]
	[InlineData("<p><img src=\"https://t.test/p.gif\"></p>")]
	[InlineData("<p><img></p>")]
	public async Task Bad_image_does_not_throw(string html)
	{
		Assert.True(RichTextPdf.RendersAsHtml(html));

		AssertPdf(await Render(html));
	}

	[Fact]
	public async Task Image_with_a_valid_header_but_no_pixels_does_not_throw()
	{
		var html = $"<p>Before <img src=\"{TestPngs.ToDataUrl(TestPngs.Header(10, 10))}\"> after</p>";

		AssertPdf(await Render(html));
	}

	[Fact]
	public async Task Image_larger_than_the_limit_is_not_decoded()
	{
		// SEC H1: the 40000 x 40000 bomb is refused from its header, before any decoder sees it.
		var html = $"<p><img src=\"{TestPngs.Bomb}\"></p>";

		AssertPdf(await Render(html));
	}

	[Theory]
	[InlineData(60)] // printed as text lines
	[InlineData(17)] // the narrowest columns still drawn as a table
	[InlineData(16)]
	public async Task Table_with_more_columns_than_fit_renders(int columns)
	{
		var cells = string.Concat(Enumerable.Range(1, columns).Select(i => i == 2
			? $"<td><img src=\"{TallPng.Value}\"></td>"
			: $"<td>Supercalifragilisticexpialidocious{i}</td>"));
		var html = $"<table><tbody><tr>{cells}</tr><tr><td>short</td></tr></tbody></table>";
		Assert.True(RichTextPdf.RendersAsHtml(html));

		AssertPdf(await Render(html));
	}

	[Fact]
	public async Task Long_comment_runs_onto_more_pages()
	{
		var html = string.Concat(Enumerable.Repeat(
			"<p>A long paragraph of coaching notes that wraps over several lines of the page.</p><ul><li>a</li><li>b</li></ul>", 120));

		AssertPdf(await Render(html));
	}

	// ---- legacy and empty values ----

	[Fact]
	public async Task Legacy_plain_text_with_angle_brackets_renders()
	{
		const string text = "Score < 80 & late\nsecond line";
		Assert.False(RichTextPdf.RendersAsHtml(text));

		AssertPdf(await Render(text));
	}

	[Theory]
	[InlineData("<p>Migrated <!-- note --> comment</p>")]
	[InlineData("<p>Unbalanced <b>bold</p>")]
	[InlineData("<p style=\"color:red\">Styled</p>")]
	[InlineData("<p>Block <div>inside</div></p>")]
	[InlineData("<p><svg><p>x</p></svg></p>")]
	public async Task Legacy_unchecked_html_prints_as_text(string stored)
	{
		// R12: starts like HTML but fails the editor grammar, so it never reaches the parser.
		Assert.True(RichText.IsHtml(stored));
		Assert.False(RichTextPdf.RendersAsHtml(stored));

		AssertPdf(await Render(stored));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("\r\n\t")]
	public async Task Empty_comment_renders_NA(string? stored)
	{
		Assert.False(RichTextPdf.RendersAsHtml(stored));

		AssertPdf(await Render(stored));
	}

	[Fact]
	public void Text_fallback_keeps_the_words()
	{
		var text = RichTextPdf.TextOf("<p>One &amp; <strong>two</strong></p><ul><li>three</li></ul><p>four<br>five</p>");

		Assert.Equal("One & two\nthree\nfour\nfive", text);
	}

	// ---- the sample for the controller's visual check (never committed) ----

	[Fact]
	public async Task Writes_a_sample_for_review()
	{
		var bytes = await Render(Everything);
		await File.WriteAllBytesAsync(SamplePath, bytes);

		Assert.True(File.Exists(SamplePath));
	}
}
