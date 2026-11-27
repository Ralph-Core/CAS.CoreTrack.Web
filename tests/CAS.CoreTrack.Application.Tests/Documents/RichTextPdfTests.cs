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

	// ---- which images are decoded (SEC H1: size and bytes checked from the data URL and header first) ----

	private const int MaxImageBytes = 1_048_576;

	/// <summary>A PNG whose header says 10 x 10, padded with zeros to <paramref name="length"/> bytes.</summary>
	private static string PaddedPng(int length)
	{
		var header = TestPngs.Header(10, 10);
		return TestPngs.ToDataUrl([.. header, .. new byte[length - header.Length]]);
	}

	/// <summary>A JPEG that is only SOI and a SOF0 declaring 10 x 10, padded with zeros to <paramref name="length"/> bytes.</summary>
	private static string PaddedJpeg(int length)
	{
		byte[] header = [0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x0A, 0x00, 0x0A, 0x01, 0x01, 0x11, 0x00];
		return "data:image/jpeg;base64," + Convert.ToBase64String([.. header, .. new byte[length - header.Length]]);
	}

	private static string RefusedImage(string name) => name switch
	{
		"bomb" => TestPngs.Bomb,                                          // 40000 x 40000 declared
		"png one byte over 1 MB" => PaddedPng(MaxImageBytes + 1),         // base64 length at the cap; decoded length over
		"jpeg one byte over 1 MB" => PaddedJpeg(MaxImageBytes + 1),
		"png 3 MB" => PaddedPng(3 * MaxImageBytes),                       // refused by the base64 length, never decoded
		"bad base64 data" => "data:image/png;base64,AAAA",
		"empty payload" => "data:image/png;base64,",
		"remote url" => "https://t.test/p.gif",
		"webp behind the png prefix" => TestPngs.WebpBehindPngPrefix,
		_ => throw new ArgumentOutOfRangeException(nameof(name)),
	};

	public static TheoryData<string> RefusedImages =>
	[
		"bomb", "png one byte over 1 MB", "jpeg one byte over 1 MB", "png 3 MB", "bad base64 data", "empty payload", "remote url",
		"webp behind the png prefix",
	];

	private static (List<RichTextPdf.Block> Blocks, int Decodes) ConvertCounting(string html)
	{
		var decodes = 0;
		var blocks = RichTextPdf.Convert(html, RichTextPdf.A4Content, _ =>
		{
			decodes++;
			return new MemoryStream();
		});
		return (blocks, decodes);
	}

	[Theory]
	[MemberData(nameof(RefusedImages))]
	public void Refused_image_is_never_decoded_and_shows_the_placeholder(string name)
	{
		var (blocks, decodes) = ConvertCounting($"<p><img src=\"{RefusedImage(name)}\"></p>");

		Assert.Equal(0, decodes);
		var picture = Assert.IsType<RichTextPdf.Picture>(Assert.Single(blocks));
		Assert.True(picture.CannotBeShown); // drawn as RichTextPdf.ImageFailed
	}

	[Theory]
	[MemberData(nameof(RefusedImages))]
	public async Task Refused_image_renders(string name)
	{
		AssertPdf(await Render($"<p>Before <img src=\"{RefusedImage(name)}\"> after</p>"));
	}

	[Fact]
	public void Image_of_exactly_1_MB_with_a_small_header_reaches_the_decoder()
	{
		var (blocks, decodes) = ConvertCounting($"<p><img src=\"{PaddedPng(MaxImageBytes)}\"></p>");

		Assert.Equal(1, decodes);
		Assert.False(Assert.IsType<RichTextPdf.Picture>(Assert.Single(blocks)).CannotBeShown);
	}

	[Fact]
	public void Image_the_decoder_rejects_shows_the_placeholder()
	{
		var blocks = RichTextPdf.Convert($"<p><img src=\"{SmallPng.Value}\"></p>", RichTextPdf.A4Content,
			_ => throw new InvalidOperationException("not an image"));

		Assert.True(Assert.IsType<RichTextPdf.Picture>(Assert.Single(blocks)).CannotBeShown);
	}

	[Fact]
	public void Real_image_is_decoded_once_and_shown()
	{
		var (blocks, decodes) = ConvertCounting($"<p><img src=\"{SmallPng.Value}\"></p>");

		Assert.Equal(1, decodes);
		var picture = Assert.IsType<RichTextPdf.Picture>(Assert.Single(blocks));
		Assert.False(picture.CannotBeShown);
		Assert.Equal((360f, 120f), (picture.Width, picture.Height)); // 480 x 160 px at 0.75 pt/px
	}

	[Fact]
	public void SEC_H1_a_document_budget_is_shared_across_fields_and_without_one_each_field_keeps_its_own()
	{
		var image = TestPngs.ToDataUrl(TestPngs.Header(2000, 4000)); // 8,000,000 declared pixels
		var field = string.Concat(Enumerable.Repeat($"<p><img src=\"{image}\"></p>", 6)); // a full field: 48,000,000
		var decodes = 0;
		IDisposable Decode(byte[] _)
		{
			decodes++;
			return new MemoryStream();
		}

		bool[] Shown(RichTextPdf.ImageBudget? budget) =>
			RichTextPdf.Convert(field, RichTextPdf.A4Content, Decode, budget)
				.OfType<RichTextPdf.Picture>().Select(p => !p.CannotBeShown).ToArray();

		// No document budget (Scorecard, PEV, Coaching): each field has its own, so two full fields show all twelve.
		Assert.Equal(Enumerable.Repeat(true, 6), Shown(null));
		Assert.Equal(Enumerable.Repeat(true, 6), Shown(null));
		Assert.Equal(12, decodes);

		// A shared budget of ten images: the first field shows six, the second four; the rest are never decoded.
		decodes = 0;
		var budget = new RichTextPdf.ImageBudget(80_000_000);
		Assert.Equal(Enumerable.Repeat(true, 6), Shown(budget));
		Assert.Equal([true, true, true, true, false, false], Shown(budget));
		Assert.Equal(10, decodes);
		Assert.Equal(0, budget.Remaining);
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

	// Minor 2 (spec anti-goal: screenshots never vanish): a table too wide to draw prints each row as a text line, and
	// the row's images follow it as picture blocks, checked and decoded like any other image.
	[Fact]
	public void BR_SCR_007_wide_table_keeps_its_images()
	{
		var cells = string.Concat(Enumerable.Range(1, 31).Select(i => i == 2
			? $"<td>Shot <img src=\"{SmallPng.Value}\"></td>"
			: $"<td>c{i}</td>"));
		var html = $"<table><tbody><tr>{cells}</tr><tr><td>next</td><td><img src=\"{SmallJpeg.Value}\"></td></tr></tbody></table>";
		Assert.True(RichTextPdf.RendersAsHtml(html));

		var (blocks, decodes) = ConvertCounting(html);

		var table = Assert.IsType<RichTextPdf.TableBlock>(Assert.Single(blocks));
		Assert.Equal(1, table.Columns); // the text-line fallback
		Assert.Equal(2, decodes);
		var rows = table.Rows.Select(row => Assert.Single(row).Content).ToList();
		Assert.Collection(rows,
			first =>
			{
				Assert.StartsWith("c1 | Shot | c3", Assert.IsType<RichTextPdf.Paragraph>(first[0]).Runs.Single().Text);
				Assert.False(Assert.IsType<RichTextPdf.Picture>(Assert.Single(first.Skip(1))).CannotBeShown);
			},
			second =>
			{
				Assert.Equal("next | ", Assert.IsType<RichTextPdf.Paragraph>(second[0]).Runs.Single().Text);
				Assert.False(Assert.IsType<RichTextPdf.Picture>(Assert.Single(second.Skip(1))).CannotBeShown);
			});
	}

	[Fact]
	public void BR_SCR_007_wide_table_images_keep_the_checks()
	{
		var cells = string.Concat(Enumerable.Range(1, 31).Select(i => i == 5 ? $"<td><img src=\"{TestPngs.Bomb}\"></td>" : "<td>c</td>"));

		var (blocks, decodes) = ConvertCounting($"<table><tbody><tr>{cells}</tr></tbody></table>");

		Assert.Equal(0, decodes);
		var content = Assert.Single(Assert.Single(Assert.IsType<RichTextPdf.TableBlock>(Assert.Single(blocks)).Rows)).Content;
		Assert.True(Assert.IsType<RichTextPdf.Picture>(content[1]).CannotBeShown); // drawn as RichTextPdf.ImageFailed
	}

	[Fact]
	public async Task BR_SCR_007_wide_table_with_images_renders()
	{
		var cells = string.Concat(Enumerable.Range(1, 31).Select(i => i == 2 ? $"<td><img src=\"{TallPng.Value}\"></td>" : $"<td>c{i}</td>"));

		AssertPdf(await Render($"<table><tbody><tr>{cells}</tr></tbody></table>"));
	}

	/// <summary>Page objects in the PDF ("/Type /Page", not "/Pages").</summary>
	private static int PageCount(byte[] pdf) =>
		System.Text.RegularExpressions.Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page\b").Count;

	[Fact]
	public async Task Long_comment_runs_onto_more_pages()
	{
		var html = string.Concat(Enumerable.Repeat(
			"<p>A long paragraph of coaching notes that wraps over several lines of the page.</p><ul><li>a</li><li>b</li></ul>", 120));
		Assert.True(RichTextPdf.RendersAsHtml(html)); // drawn as HTML, not the plain-text fallback

		var bytes = await Render(html);

		AssertPdf(bytes);
		Assert.True(PageCount(bytes) > PageCount(await Render("<p>Short.</p>")) + 1);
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

	// ---- SEC H1 (Plan 04, R21): a refused value prints bounded, never as stored ----

	/// <summary>The auditor's value as stored: the sanitiser writes each no-break space as &amp;nbsp;.</summary>
	private static string NbspPayload(int count) => "<p>a" + string.Concat(Enumerable.Repeat("&nbsp;", count)) + "</p>";

	[Fact]
	public void SEC_H1_refused_html_prints_its_words_with_whitespace_collapsed()
	{
		var stored = NbspPayload(1_666_000);
		Assert.False(RichTextPdf.RendersAsHtml(stored)); // the escaped-size bound refuses it

		Assert.Equal("a", RichTextPdf.Fallback(stored));
		Assert.Equal("One two\nthree", RichTextPdf.Fallback("<p style=\"x\">One \u00A0\u2003 two</p><p>\u00A0</p><p>three</p>"));
	}

	[Fact]
	public void SEC_H1_fallback_is_cut_at_the_visible_text_limit()
	{
		var text = RichTextPdf.Fallback("<p style=\"x\">" + new string('a', 9_000_000) + "</p>");

		Assert.Equal(RichTextPdf.FallbackMaxLength + RichTextPdf.FallbackCut.Length, text.Length);
		Assert.EndsWith(RichTextPdf.FallbackCut, text);
		Assert.Equal("short", RichTextPdf.Fallback("<p style=\"x\">short</p>")); // no marker when nothing is cut
	}

	[Fact]
	public void SEC_H1_refused_plain_text_is_bounded_but_tags_are_not_stripped()
	{
		var stored = "Score < 80 & late" + new string('\u00A0', 2_000_000) + "end";
		Assert.False(RichTextPdf.PrintsAsStored(stored)); // the escaped-size bound refuses it

		Assert.Equal("Score < 80 & late end", RichTextPdf.Fallback(stored));
		Assert.True(RichTextPdf.PrintsAsStored("Score < 80 & late\nsecond line")); // legacy text inside the caps is unchanged
	}

	[Fact]
	public void SEC_H1_html_path_keeps_at_most_sixteen_characters_of_a_whitespace_run()
	{
		Assert.Equal("a b", RichTextPdf.Collapse("a \t\r\n b"));
		Assert.Equal("a\u00A0 \u00A0b", RichTextPdf.Collapse("a\u00A0 \u00A0b")); // the editor's alternating spaces stay
		Assert.Equal("a" + new string('\u00A0', RichTextPdf.MaxWhitespaceRun) + "b", RichTextPdf.Collapse("a" + new string('\u00A0', 999_000) + "b"));
		Assert.Equal("a" + new string('\u2003', RichTextPdf.MaxWhitespaceRun) + "b", RichTextPdf.Collapse("a" + new string('\u2003', 50) + "b"));
	}

	[Fact]
	public async Task SEC_H1_a_refused_scorecard_comment_renders_quickly()
	{
		var started = System.Diagnostics.Stopwatch.StartNew();

		AssertPdf(await Render(NbspPayload(1_666_000)));

		Assert.True(started.Elapsed < TimeSpan.FromSeconds(10), $"took {started.Elapsed}");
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
