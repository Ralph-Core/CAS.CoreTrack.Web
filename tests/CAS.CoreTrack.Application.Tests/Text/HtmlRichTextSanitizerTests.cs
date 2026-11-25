using System.Diagnostics;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Tests.Records;
using CAS.CoreTrack.Infrastructure;
using CAS.CoreTrack.Infrastructure.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Text;

/// <summary>
/// The server-side rich-text sanitiser (Scorecard Supervisor Comments). Inputs start with an allowed block tag
/// (ruling R1): anything else is plain text under the legacy rule and is escaped instead of sanitised.
/// </summary>
[Collection(TimingCollection.Name)]
public sealed class HtmlRichTextSanitizerTests
{
	private static readonly HtmlRichTextSanitizer Sanitizer = new();

	private static readonly string Png = TestPngs.DataUrl;

	private static readonly string Jpeg = "data:image/jpeg;base64," + Convert.ToBase64String(
		[0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x0A, 0x00, 0x14, 0x01, 0x01, 0x11, 0x00]);

	private static string Html(string input) => Sanitizer.Sanitize(input).Html;

	// Linear-time budget: the old quadratic parses took seconds to minutes, so 5 s catches them by a wide margin but
	// tolerates a loaded machine. Only the refused call is timed, after a warm-up on small inputs.
	private static readonly TimeSpan Budget = TimeSpan.FromSeconds(5);

	private static ArgumentException AssertRefusedQuickly(string input)
	{
		_ = Sanitizer.Sanitize("<p>x</p>");
		Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize("<p>x</p><!--"));
		var watch = Stopwatch.StartNew();
		var error = Record.Exception(() => Sanitizer.Sanitize(input));
		watch.Stop();

		Assert.True(watch.Elapsed < Budget, $"Sanitize took {watch.Elapsed}.");
		return Assert.IsType<ArgumentException>(error);
	}

	[Theory]
	[InlineData("<p onclick=x>a</p>")]
	[InlineData("<p style=\"color:red\">a</p>")]
	[InlineData("<p><script>alert(1)</script>a</p>")]
	[InlineData("<p>a</p><iframe src=x></iframe>")]
	[InlineData("<p><svg onload=x></svg>a</p>")]
	[InlineData("<p class=x id=y>a</p>")]
	public void Script_handlers_styles_and_frames_are_removed(string input) =>
		Assert.Equal("<p>a</p>", Html(input));

	// R2: these elements go with everything inside them; a script's source must never become visible text.
	[Theory]
	[InlineData("<p><style>p{color:red}</style>a</p>")]
	[InlineData("<p><template><b>x</b></template>a</p>")]
	[InlineData("<p><object data=x>fallback</object>a</p>")]
	[InlineData("<p><embed src=x>a</p>")]
	[InlineData("<p><math><mi>x</mi></math>a</p>")]
	[InlineData("<p><noscript>no script</noscript>a</p>")]
	[InlineData("<p><svg><text>x</text><foreignObject><b>y</b></foreignObject></svg>a</p>")]
	[InlineData("<p><iframe srcdoc=\"<b>x</b>\">frame text</iframe>a</p>")]
	public void R2_dangerous_elements_are_dropped_with_their_content(string input) =>
		Assert.Equal("<p>a</p>", Html(input));

	[Fact]
	public void R2_noscript_mutation_payload_leaves_nothing_active()
	{
		var html = Html("<p><noscript><p title=\"</noscript><img src=x onerror=alert(1)>\"></noscript>a</p>");

		Assert.DoesNotContain("onerror", html, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
		Assert.DoesNotContain("noscript", html, StringComparison.OrdinalIgnoreCase);
	}

	[Theory]
	[InlineData("<p><span>a</span></p>")]
	[InlineData("<p><font color=red>a</font></p>")]
	[InlineData("<p><mark>a</mark></p>")]
	public void Other_removed_elements_keep_their_text(string input) =>
		Assert.Equal("<p>a</p>", Html(input));

	// R9: comments never reach the parser (their parsing recurses per "--!" up to a stack overflow).
	[Theory]
	[InlineData("<p>a<!-- <img src=x onerror=alert(1)> --></p>")]
	[InlineData("<p>a</p><!doctype html>")]
	[InlineData("<p>a<?xml x?></p>")]
	[InlineData("<p><script><!--x</script>a</p>")]
	public void R9_comments_and_declarations_are_refused(string input) =>
		Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize(input));

	// R9: "<!--" + 6,500 x "--!" (20 KB) made AngleSharp recurse once per "--!" until the process died.
	[Fact]
	public void R9_comment_recursion_input_is_refused_without_parsing()
	{
		var input = "<p>x</p><!--" + string.Concat(Enumerable.Repeat("--!", 6_500));

		Assert.Null(AssertRefusedQuickly(input).InnerException);
	}

	// R9: one tag with about 1.2M attributes (9.9 MB) took 216 s; the guard allows 16 per tag.
	[Fact]
	public void R9_attribute_flood_is_refused_without_parsing()
	{
		var flood = new System.Text.StringBuilder("<p");
		for (var k = 0; flood.Length < 9_900_000; k++) flood.Append(" a").Append(k);
		var input = flood.Append(">x</p>").ToString();

		Assert.Null(AssertRefusedQuickly(input).InnerException);
	}

	[Fact]
	public void R9_guard_allows_16_attributes_per_tag()
	{
		static string Tag(int attributes) =>
			"<p" + string.Concat(Enumerable.Range(0, attributes).Select(k => $" a{k}")) + ">x</p>";

		Assert.Equal("<p>x</p>", Html(Tag(HtmlRichTextSanitizer.MaxAttributes)));
		Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize(Tag(HtmlRichTextSanitizer.MaxAttributes + 1)));
	}

	// R11: after svg or math the guard handed the rest to a tag count that ignored attributes; "<svg><g a0 a1 …>"
	// took 50.8 s at 1 MB.
	[Theory]
	[InlineData("svg", "g")]
	[InlineData("math", "mi")]
	public void R11_opaque_attribute_flood_is_refused_without_parsing(string opaque, string tag)
	{
		var flood = new System.Text.StringBuilder($"<p>x</p><{opaque}><{tag}");
		for (var k = 0; flood.Length < 1_000_000; k++) flood.Append(" a").Append(k);
		var input = flood.Append(">x").ToString();

		Assert.Null(AssertRefusedQuickly(input).InnerException);
	}

	[Fact]
	public void R11_guard_allows_16_attributes_per_tag_after_svg()
	{
		static string Input(int attributes) =>
			"<p>x</p><svg><g" + string.Concat(Enumerable.Range(0, attributes).Select(k => $" a{k}")) + ">x</g></svg>";

		Assert.Equal("<p>x</p>", Html(Input(HtmlRichTextSanitizer.MaxAttributes)));
		Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize(Input(HtmlRichTextSanitizer.MaxAttributes + 1)));
	}

	[Fact]
	public void Allowed_formatting_survives()
	{
		const string input =
			"<p><strong>s</strong><b>b</b><em>e</em><i>i</i><u>u</u><br></p><ol><li>1</li></ol><ul><li>2</li></ul>";

		Assert.Equal(input, Html(input));
	}

	// R4: no data-list (Task 6 decides whether Quill needs it).
	[Fact]
	public void R4_list_items_lose_data_list() =>
		Assert.Equal("<ol><li>a</li></ol>", Html("<ol><li data-list=\"bullet\">a</li></ol>"));

	[Fact]
	public void Links_keep_safe_schemes_only()
	{
		Assert.Equal(
			"<p><a href=\"https://x.test\" rel=\"noopener noreferrer\" target=\"_blank\">x</a></p>",
			Html("<p><a href=\"https://x.test\">x</a></p>"));
		Assert.Equal(
			"<p><a rel=\"noopener noreferrer\" target=\"_blank\">x</a></p>",
			Html("<p><a href=\"javascript:alert(1)\">x</a></p>"));
		Assert.Equal(
			"<p><a rel=\"noopener noreferrer\" target=\"_blank\">x</a></p>",
			Html("<p><a href=\"data:text/html,<script>alert(1)</script>\">x</a></p>"));
	}

	[Theory]
	[InlineData("http://x.test/a")]
	[InlineData("https://x.test/a?b=1")]
	[InlineData("mailto:someone@x.test")]
	[InlineData("HTTPS://X.TEST")]
	public void Links_with_http_https_and_mailto_keep_their_href(string href) =>
		Assert.Contains($"href=\"{href.Replace("&", "&amp;")}\"", Html($"<p><a href=\"{href}\">x</a></p>"));

	// The data scheme is allowed for img[src] only; a link may never carry it.
	[Theory]
	[InlineData("data:text/html;base64,PHNjcmlwdD4=")]
	[InlineData("data:image/png;base64,iVBORw0KGgo=")]
	[InlineData(" javascript:alert(1)")]
	[InlineData("javascript&#58;alert(1)")]
	[InlineData("javascript&#x3A;alert(1)")]
	[InlineData("&#106;avascript:alert(1)")]
	[InlineData("java&#9;script:alert(1)")]
	[InlineData("JaVaScRiPt:alert(1)")]
	[InlineData("vbscript:msgbox(1)")]
	[InlineData("ftp://x.test/a")]
	[InlineData("/relative/path")]
	[InlineData("//evil.test/a")]
	public void Unsafe_hrefs_are_removed(string href)
	{
		var html = Html($"<p><a href=\"{href}\">x</a></p>");

		Assert.Equal("<p><a rel=\"noopener noreferrer\" target=\"_blank\">x</a></p>", html);
	}

	[Fact]
	public void Link_attributes_are_forced_and_others_removed() =>
		Assert.Equal(
			"<p><a href=\"https://x.test\" rel=\"noopener noreferrer\" target=\"_blank\">x</a></p>",
			Html("<p><a href=\"https://x.test\" rel=\"opener\" target=\"_self\" title=t onclick=x name=n src=\"https://y.test\">x</a></p>"));

	[Fact]
	public void Images_keep_png_and_jpeg_data_urls_only()
	{
		var content = Sanitizer.Sanitize(
			$"<p><img src=\"{Png}\"><img src=\"{Jpeg}\">" +
			"<img src=\"https://x.test/a.png\"><img src=\"data:image/gif;base64,R0lG\">" +
			"<img src=\"data:image/svg+xml;base64,PHN2Zz4=\"></p>");

		Assert.Equal($"<p><img src=\"{Png}\"><img src=\"{Jpeg}\"></p>", content.Html);
		Assert.Equal([Png, Jpeg], content.ImageSources);
	}

	[Theory]
	[InlineData("<p><IMG SRC=\"data:image/gif;base64,R0lG\"></p>")]
	[InlineData("<p><img src=\"data:image/webp;base64,UklGRg==\"></p>")]
	[InlineData("<p><img src=\"data:text/html;base64,PHNjcmlwdD4=\"></p>")]
	[InlineData("<p><img src=\"DATA:IMAGE/PNG;BASE64,iVBORw0KGgo=\"></p>")]
	[InlineData("<p><img src=\"data:image/png,iVBORw0KGgo=\"></p>")]
	[InlineData("<p><img src=\"javascript:alert(1)\"></p>")]
	[InlineData("<p><img src=\"//t.test/p.gif\"></p>")]
	[InlineData("<p><img src=\"p.gif\"></p>")]
	[InlineData("<p><img></p>")]
	public void Other_image_sources_remove_the_image(string input)
	{
		var content = Sanitizer.Sanitize(input);

		Assert.Equal("<p></p>", content.Html);
		Assert.Empty(content.ImageSources);
	}

	[Fact]
	public void Image_keeps_src_only() =>
		Assert.Equal(
			$"<p><img src=\"{Png}\"></p>",
			Html($"<p><img src=\"{Png}\" onerror=\"alert(1)\" name=\"getElementById\" srcset=\"https://x.test/a.png 2x\" alt=a width=5 style=x></p>"));

	[Fact]
	public void Image_attributes_on_other_elements_are_removed() =>
		Assert.Equal("<p>a</p>", Html($"<p src=\"{Png}\" href=\"https://x.test\">a</p>"));

	[Fact]
	public void Tables_survive_without_spans()
	{
		var content = Sanitizer.Sanitize("<table><tbody><tr><td colspan=2 style=x>a</td></tr></tbody></table>");

		Assert.Equal("<table><tbody><tr><td>a</td></tr></tbody></table>", content.Html);
		Assert.Equal(1, content.TableCount);
		Assert.Equal(1, content.CellCount);
	}

	[Fact]
	public void Header_cells_count_as_cells()
	{
		var content = Sanitizer.Sanitize(
			"<table><thead><tr><th rowspan=2>h</th><th>i</th></tr></thead><tbody><tr><td>a</td><td>b</td></tr></tbody></table>" +
			"<table><tbody><tr><td>c</td></tr></tbody></table>");

		Assert.Equal(2, content.TableCount);
		Assert.Equal(5, content.CellCount);
		Assert.DoesNotContain("rowspan", content.Html);
	}

	// Review Focus 3, with ruling R1's leading paragraph.
	[Fact]
	public void Web_page_paste_keeps_text_only()
	{
		var content = Sanitizer.Sanitize(
			"<p>Intro</p><div style=x><span class=y>Hello</span><img src=\"https://t.test/p.gif\"><p>World</p></div>");

		Assert.Contains("Intro", content.Html);
		Assert.Contains("Hello", content.Html);
		Assert.Contains("World", content.Html);
		foreach (var removed in new[] { "<div", "<span", "style", "class", "<img", "t.test" })
			Assert.DoesNotContain(removed, content.Html, StringComparison.OrdinalIgnoreCase);
		Assert.Empty(content.ImageSources);
	}

	// R1: the legacy rule decides first, so a value that starts with any other tag is plain text.
	[Fact]
	public void Leading_unknown_tag_is_treated_as_plain_text() =>
		Assert.Equal("<p>&lt;div&gt;x&lt;/div&gt;</p>", Html("<div>x</div>"));

	[Fact]
	public void Plain_text_is_escaped_into_paragraphs() =>
		Assert.Equal("<p>a &lt; b</p><p>c</p>", Html("a < b\nc"));

	[Fact]
	public void Plain_text_script_is_shown_as_text_not_run()
	{
		var content = Sanitizer.Sanitize("<script>alert(1)</script>");

		Assert.Equal("<p>&lt;script&gt;alert(1)&lt;/script&gt;</p>", content.Html);
		Assert.Equal("<script>alert(1)</script>".Length, content.TextLength);
	}

	[Fact]
	public void Null_gives_empty_content()
	{
		var content = Sanitizer.Sanitize(null);

		Assert.Equal(string.Empty, content.Html);
		Assert.True(RichText.IsEmpty(content));
	}

	// R7: the guard refuses input that would cost minutes to parse, before parsing it. Callers run RichText.PreCheck first.
	[Fact]
	public void R7_too_deep_input_is_refused_without_parsing()
	{
		var deep = "<p>x</p>" + string.Concat(Enumerable.Repeat("<div>", 100_000));

		AssertRefusedQuickly(deep);
	}

	[Fact]
	public void R7_too_long_input_is_refused() =>
		Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize(new string('x', HtmlRichTextSanitizer.MaxInputLength + 1)));

	[Fact]
	public void R7_input_at_the_guards_is_sanitised()
	{
		var nested = "<p>x</p>" + string.Concat(Enumerable.Repeat("<ul><li>", 50)) + "y" + string.Concat(Enumerable.Repeat("</li></ul>", 50));

		Assert.Equal(nested, Html(nested));
		Assert.Equal(HtmlRichTextSanitizer.MaxInputLength, Sanitizer.Sanitize(new string('x', HtmlRichTextSanitizer.MaxInputLength)).TextLength);
	}

	[Fact]
	public void R8_too_many_tags_is_refused()
	{
		var atCap = "<p>" + string.Concat(Enumerable.Repeat("<b>x</b>", HtmlRichTextSanitizer.MaxTags - 1)) + "</p>";

		Assert.Equal(HtmlRichTextSanitizer.MaxTags - 1, Sanitizer.Sanitize(atCap).TextLength);
		Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize(atCap + "<p>y</p>"));
		Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize("<p>" + string.Concat(Enumerable.Repeat("<br>", HtmlRichTextSanitizer.MaxTags)) + "</p>"));
		Assert.Throws<ArgumentException>(() =>
			Sanitizer.Sanitize(string.Concat(Enumerable.Repeat("a\n", HtmlRichTextSanitizer.MaxTags)) + "a"));
	}

	// R8: unbalanced input still reaches the library (balance is PreCheck's job), and a catchable exception the parser
	// throws on it comes back as an ArgumentException. This fuzz input made AngleSharp throw a NullReferenceException;
	// it holds "<!" and "<?", which the guard now refuses, and it still throws once they are taken out.
	private const string ParserFailureInput =
		"<p>x</p></form></i> <!-->--!><!--</><template>><!</em><!--></em>=<select></h1><dt></h1><b id=1><!</div></table" +
		"></ul><p><p></u><dt><a href=x><b id=3><font></div><br></template><option><b id=3><font><dt><?<li></><nobr><br>" +
		"<p></a><u></nobr><h1><caption><thead></li> </li><li>'--!><em><u>--!></tr>=</x><td></p><template>--!></li><b id" +
		"=3><strong><dd><b></div></a></template><p><select></br></p><button><table> </i></i><br><div/><td><table><tr><t" +
		"d>\"--!>><!-- <div> --></template></br><!--<option><div><div a=\"><math><thead><i><u><strong></template></p></" +
		"li>'</div><option></form></br><b></li><dt><!-->\"</template><nobr></><div a=<caption></a></ <dd><!--</br><!-- " +
		"<div> --></div></i></td><li></template></u>=></ul><ul><th><!<p></><!</em></ </x><option>\"</x>></em><template>" +
		"</template><button></br></div><form><!--></p> <b id=3><ul>>x<div/></nobr><form></p></template></x></ul></td><m" +
		"ath>-->'x'<font><div><!<b id=2></li></br><nobr><div/><img src=x>'<h1>'\"<b id=1><dd><b>--!><caption>x</p>'</ul" +
		"><table><tr><td><select><b id=3><nobr><div><tr>\"<caption>=</x><b id=1><em></li><!--><th><dt></x></em>";

	[Fact]
	public void R8_parser_failure_is_wrapped()
	{
		var withoutComments = ParserFailureInput.Replace("<!", "", StringComparison.Ordinal).Replace("<?", "", StringComparison.Ordinal);

		var error = Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize(withoutComments));

		Assert.StartsWith("Rich text could not be processed.", error.Message);
		Assert.IsType<NullReferenceException>(error.InnerException);
	}

	[Fact]
	public void R9_parser_failure_input_is_refused_by_the_guard()
	{
		var error = Assert.Throws<ArgumentException>(() => Sanitizer.Sanitize(ParserFailureInput));

		Assert.Null(error.InnerException);
	}

	[Fact]
	public void Text_length_counts_visible_text() =>
		Assert.Equal(4, Sanitizer.Sanitize("<p>ab</p><p> c </p>").TextLength);

	[Fact]
	public void Text_length_collapses_every_whitespace_run() =>
		Assert.Equal(3, Sanitizer.Sanitize("<p>\n a&nbsp;\t </p><p><br></p><p>b</p>").TextLength);

	// Measured from what is stored: a table and an image inside a dropped element are not counted.
	[Fact]
	public void Counts_come_from_the_sanitised_output()
	{
		var content = Sanitizer.Sanitize(
			$"<p>a</p><object><table><tr><td>hidden text</td></tr></table><img src=\"{Png}\"></object>");

		Assert.Equal("<p>a</p>", content.Html);
		Assert.Equal(1, content.TextLength);
		Assert.Equal(0, content.TableCount);
		Assert.Equal(0, content.CellCount);
		Assert.Empty(content.ImageSources);
	}

	[Fact]
	public void Sanitising_twice_changes_nothing()
	{
		var once = Html(
			$"<p>Intro <a href=\"https://x.test\">x</a></p><div><span>Hi</span><img src=\"{Png}\"></div>" +
			"<table><tr><td>a</td></tr></table><ul><li>b</li></ul>");

		Assert.Equal(once, Html(once));
	}

	// One instance serves every request (singleton): concurrent calls give the same results as sequential ones.
	[Fact]
	public void Concurrent_calls_give_the_same_results()
	{
		var inputs = Enumerable.Range(0, 200)
			.Select(i => $"<p onclick=x>{i}<script>{i}</script><a href=\"https://x.test/{i}\">l</a></p><img src=\"{Png}\">")
			.ToArray();
		var expected = inputs.Select(Html).ToArray();
		var actual = new string[inputs.Length];

		Parallel.For(0, inputs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => actual[i] = Html(inputs[i]));

		Assert.Equal(expected, actual);
	}

	[Fact]
	public void Registered_as_a_singleton()
	{
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["ConnectionStrings:DefaultConnection"] = "Server=unused;Database=super",
				["ConnectionStrings:CoreTrack"] = "Server=unused;Database=coretrack",
			})
			.Build();
		var host = Substitute.For<IHostEnvironment>();
		host.EnvironmentName.Returns("Development");

		var services = new ServiceCollection().AddInfrastructure(configuration, host);

		var registration = Assert.Single(services, d => d.ServiceType == typeof(IRichTextSanitizer));
		Assert.Equal(ServiceLifetime.Singleton, registration.Lifetime);
		Assert.Equal(typeof(HtmlRichTextSanitizer), registration.ImplementationType);
	}
}
