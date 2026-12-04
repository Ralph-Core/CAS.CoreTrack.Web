using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using CAS.CoreTrack.Application.Features.Policies;
using CAS.CoreTrack.Infrastructure.Documents;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Wp = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using WText = DocumentFormat.OpenXml.Wordprocessing.Text;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>
/// Plan 06 Task 3b, ruling R7 / BR-POL-003: the OpenXML stamper. Fixtures are built in memory with the SDK and the
/// output is re-read with the SDK, so these pin what Word will see (text, drawings, image parts), not the helper's inner steps.
/// </summary>
public sealed class OpenXmlPolicyDocumentStamperTests
{
	private const string Employee = "{EmployeeSignature}";
	private const string Management = "{ManagementSignature}";
	private static readonly OpenXmlPolicyDocumentStamper Stamper = new();

	private static string PngUrl(int width = 300, int height = 100) =>
		"data:image/png;base64," + Convert.ToBase64String(TestPng.Make(width, height));

	private static PolicyStampFill Fill(string placeholder, string? url = null, string caption = "Ana Cruz / December 03, 2026 10:00:00 AM") =>
		new(placeholder, url ?? PngUrl(), caption);

	private static PolicyStampModel Model(IEnumerable<PolicyStampFill>? fills = null, params string[] blanks) =>
		new((fills ?? []).ToList(), blanks);

	private static async Task<byte[]> Stamp(byte[] docx, PolicyStampModel model) =>
		await Stamper.StampAsync(new MemoryStream(docx), model);

	// ---- fixtures ----

	private static Run R(string text, bool bold = false)
	{
		var run = new Run();
		if (bold) run.Append(new RunProperties(new Bold()));
		run.Append(new WText(text) { Space = SpaceProcessingModeValues.Preserve });
		return run;
	}

	private static Paragraph P(params string[] runs) => new(runs.Select(t => R(t)));

	private static byte[] Docx(IEnumerable<OpenXmlElement> body, IEnumerable<OpenXmlElement>? header = null)
	{
		var stream = new MemoryStream();
		using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
		{
			var main = document.AddMainDocumentPart();
			main.Document = new Document(new Body(body));

			if (header is not null)
			{
				var headerPart = main.AddNewPart<HeaderPart>();
				headerPart.Header = new Header(header);
				main.Document.Body!.Append(new SectionProperties(
					new HeaderReference { Type = HeaderFooterValues.Default, Id = main.GetIdOfPart(headerPart) }));
			}

			main.Document.Save();
		}

		return stream.ToArray();
	}

	// ---- readers ----

	private static string BodyText(byte[] docx)
	{
		using var document = WordprocessingDocument.Open(new MemoryStream(docx), false);
		return string.Join("|", document.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().Select(p => p.InnerText));
	}

	private static string HeaderText(byte[] docx)
	{
		using var document = WordprocessingDocument.Open(new MemoryStream(docx), false);
		return string.Join("|", document.MainDocumentPart!.HeaderParts.SelectMany(h => h.Header!.Descendants<Paragraph>()).Select(p => p.InnerText));
	}

	private static int Pictures(byte[] docx)
	{
		using var document = WordprocessingDocument.Open(new MemoryStream(docx), false);
		return document.MainDocumentPart!.Document!.Body!.Descendants<Drawing>().Count();
	}

	private static int ErrorCount(byte[] docx)
	{
		using var document = WordprocessingDocument.Open(new MemoryStream(docx), false);
		return new OpenXmlValidator().Validate(document).Count();
	}

	// ---- tests ----

	[Fact]
	public async Task BR_POL_003_token_in_one_run_becomes_picture_and_caption()
	{
		var input = Docx([P("Signed: ", Employee, " thanks")]);

		var output = await Stamp(input, Model([Fill(Employee)]));

		Assert.Equal(1, Pictures(output));
		Assert.Equal("Signed: Ana Cruz / December 03, 2026 10:00:00 AM thanks", BodyText(output));
		Assert.DoesNotContain(Employee, BodyText(output));
	}

	[Fact]
	public async Task BR_POL_003_token_split_over_three_runs_is_found_and_formatting_of_first_run_kept()
	{
		var paragraph = new Paragraph(R("Sign "), R("{Employee", bold: true), R("Sign"), R("ature} end"));
		var input = Docx([paragraph]);

		var output = await Stamp(input, Model([Fill(Employee)]));

		Assert.Equal(1, Pictures(output));
		Assert.Equal("Sign Ana Cruz / December 03, 2026 10:00:00 AM end", BodyText(output));

		// The picture run takes the formatting of the run the token started in (bold).
		using var document = WordprocessingDocument.Open(new MemoryStream(output), false);
		var pictureRun = document.MainDocumentPart!.Document!.Body!.Descendants<Drawing>().Single().Ancestors<Run>().First();
		Assert.NotNull(pictureRun.RunProperties?.Bold);
	}

	[Fact]
	public async Task BR_POL_003_token_in_header_and_table_cell_is_stamped()
	{
		var table = new Table(new TableRow(new TableCell(P("Name"), P("[", Management, "]")), new TableCell(P("x"))));
		var input = Docx([table], header: [P("Header ", Employee)]);

		var output = await Stamp(input, Model([Fill(Employee), Fill(Management)]));

		Assert.Contains("[Ana Cruz", BodyText(output));
		Assert.DoesNotContain("{", BodyText(output));
		Assert.Equal("Header Ana Cruz / December 03, 2026 10:00:00 AM", HeaderText(output));

		using var document = WordprocessingDocument.Open(new MemoryStream(output), false);
		Assert.Single(document.MainDocumentPart!.HeaderParts.Single().Header!.Descendants<Drawing>());
		Assert.Single(document.MainDocumentPart.Document!.Body!.Descendants<Drawing>());
	}

	[Fact]
	public async Task BR_POL_003_token_inside_a_text_box_is_stamped()
	{
		var inner = new Paragraph(R("Box " + Employee));
		var textBox = new Paragraph(new Run(new Picture(new DocumentFormat.OpenXml.Vml.Shape(new DocumentFormat.OpenXml.Vml.TextBox(new TextBoxContent(inner))))));
		var input = Docx([textBox]);

		var output = await Stamp(input, Model([Fill(Employee)]));

		using var document = WordprocessingDocument.Open(new MemoryStream(output), false);
		Assert.DoesNotContain(Employee, document.MainDocumentPart!.Document!.Body!.InnerText);
		Assert.Single(document.MainDocumentPart.Document.Body.Descendants<TextBoxContent>().Single().Descendants<Drawing>());
	}

	[Fact]
	public async Task BR_POL_003_blanked_placeholders_are_removed_and_unknown_ones_are_left()
	{
		var input = Docx([P("A ", Management, " B"), P("{Other}"), P("C ", "{Employee", "Signature} D")]);

		var output = await Stamp(input, Model(blanks: [Management, Employee]));

		Assert.Equal("A  B|{Other}|C  D", BodyText(output));
		Assert.Equal(0, Pictures(output));
	}

	[Fact]
	public async Task BR_POL_003_two_tokens_in_one_run_and_repeated_tokens_are_all_stamped_in_order()
	{
		var input = Docx([P("a", Employee, "b", Management, "c", Employee, "d")]);
		var model = Model([Fill(Employee, caption: "E"), Fill(Management, caption: "M")]);

		var output = await Stamp(input, model);

		Assert.Equal("aEbMcEd", BodyText(output));
		Assert.Equal(3, Pictures(output));

		// One image part per signature and part, shared by the repeats; drawing ids stay unique.
		using var document = WordprocessingDocument.Open(new MemoryStream(output), false);
		Assert.Equal(2, document.MainDocumentPart!.ImageParts.Count());
		var ids = document.MainDocumentPart.Document!.Body!.Descendants<Wp.DocProperties>().Select(d => d.Id!.Value).ToList();
		Assert.Equal(ids.Count, ids.Distinct().Count());
	}

	[Fact]
	public async Task BR_POL_003_picture_is_fitted_in_150_by_50_px_keeping_aspect()
	{
		var input = Docx([P(Employee)]);

		// 300 x 100 is 3:1 -> 150 x 50; 100 x 100 is 1:1 -> 50 x 50; 400 x 50 is 8:1 -> 150 x 18.75.
		foreach (var (w, h, cx, cy) in new[] { (300, 100, 150, 50), (100, 100, 50, 50), (400, 50, 150, 18.75) })
		{
			var output = await Stamp(input, Model([Fill(Employee, PngUrl(w, h))]));
			using var document = WordprocessingDocument.Open(new MemoryStream(output), false);
			var extent = document.MainDocumentPart!.Document!.Body!.Descendants<Wp.Extent>().Single();
			Assert.Equal(cx * 9525, extent.Cx!.Value, 1.0);
			Assert.Equal(cy * 9525, extent.Cy!.Value, 1.0);
		}
	}

	[Fact]
	public async Task BR_POL_003_jpeg_data_url_is_embedded_as_jpeg()
	{
		var jpeg = "data:image/jpeg;base64," + Convert.ToBase64String(TestPng.MinimalJpegHeader(200, 100));
		var output = await Stamp(Docx([P(Employee)]), Model([Fill(Employee, jpeg)]));

		using var document = WordprocessingDocument.Open(new MemoryStream(output), false);
		Assert.Equal("image/jpeg", document.MainDocumentPart!.ImageParts.Single().ContentType);
	}

	[Theory]
	[InlineData("data:text/plain;base64,aGVsbG8=")]
	[InlineData("data:image/svg+xml;base64,PHN2Zy8+")]
	[InlineData("data:image/png;base64,not base64!!")]
	[InlineData("data:image/png;base64,aGVsbG8=")] // valid base64, not a PNG
	[InlineData("")]
	public async Task BR_POL_003_a_non_image_data_url_blanks_the_slot_and_never_throws(string url)
	{
		var input = Docx([P("x ", Employee, " y")]);

		var output = await Stamp(input, Model([Fill(Employee, url)]));

		Assert.Equal("x  y", BodyText(output));
		Assert.Equal(0, Pictures(output));
	}

	[Fact]
	public async Task BR_POL_003_an_oversized_signature_blanks_the_slot()
	{
		// Declared 5000 x 5000 (over the 2000 x 1000 cap read from the header), and a string over the length cap.
		var big = "data:image/png;base64," + Convert.ToBase64String(TestPng.HeaderOnly(5000, 5000));
		var long_ = "data:image/png;base64," + new string('A', 600_000);
		var input = Docx([P(Employee, "|", Management)]);

		var output = await Stamp(input, Model([Fill(Employee, big), Fill(Management, long_)]));

		Assert.Equal("|", BodyText(output));
		Assert.Equal(0, Pictures(output));
	}

	[Fact]
	public async Task BR_POL_003_output_reopens_and_adds_no_validation_errors()
	{
		var input = Docx([P("A ", Employee), new Table(new TableRow(new TableCell(P(Management)))), P("{Employee", "Signature}")],
			header: [P(Employee)]);
		var before = ErrorCount(input);

		var output = await Stamp(input, Model([Fill(Employee), Fill(Management)]));

		Assert.Equal(before, ErrorCount(output));
		using var document = WordprocessingDocument.Open(new MemoryStream(output), false);
		Assert.Empty(document.MainDocumentPart!.ExternalRelationships);
		Assert.Empty(document.MainDocumentPart.HyperlinkRelationships);
		Assert.Null(document.MainDocumentPart.VbaProjectPart);
	}

	[Fact]
	public async Task BR_POL_003_a_document_without_placeholders_keeps_its_text()
	{
		var input = Docx([P("Nothing to sign here."), P("Second")]);
		var output = await Stamp(input, Model([Fill(Employee)], Management));
		Assert.Equal("Nothing to sign here.|Second", BodyText(output));
	}

	[Fact]
	public async Task BR_POL_003_tab_between_runs_does_not_join_a_split_token()
	{
		var paragraph = new Paragraph(R("{Employee"), new Run(new TabChar()), R("Signature}"));
		var output = await Stamp(Docx([paragraph]), Model([Fill(Employee)]));
		Assert.Equal(0, Pictures(output));
		Assert.Equal("{EmployeeSignature}", BodyText(output));
	}

	[Fact]
	public async Task SEC_L2_a_caption_with_xml_illegal_characters_stamps_without_them()
	{
		var input = Docx([P(Employee)]);

		var output = await Stamp(input, Model([Fill(Employee, caption: "Juan\u0001 Dela Cruz\uD800 / December 03, 2026")]));

		Assert.Equal(1, Pictures(output));
		Assert.Equal("Juan Dela Cruz / December 03, 2026", BodyText(output));
	}

	[Theory]
	[InlineData("broken-xml")]
	[InlineData("not-a-zip")]
	public async Task SEC_L1_a_package_the_sdk_cannot_read_is_409_not_500(string kind)
	{
		var input = kind switch
		{
			"broken-xml" => PolicyPackages.Minimal(body: "<w:p><w:r><w:t>unclosed</w:r></w:p>"),
			_ => [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00, 1, 2, 3]
		};

		var refused = await Assert.ThrowsAsync<CAS.CoreTrack.Application.Common.Exceptions.ConflictException>(
			() => Stamp(input, Model([Fill(Employee)])));
		Assert.Equal(PolicyMessages.CannotDisplay, refused.Message);
	}

	[Fact]
	public async Task BR_POL_003_200_paragraphs_and_50_placeholders_stamp_well_under_a_second()
	{
		var body = new List<OpenXmlElement>();
		for (var i = 0; i < 200; i++)
			body.Add(i % 4 == 0 && i / 4 < 50 ? P("Row " + i + " ", "{Employee", "Signature}") : P("Row " + i + " lorem ipsum dolor sit amet"));
		var input = Docx(body);
		var model = Model([Fill(Employee)]);

		await Stamp(input, model); // warm-up (JIT)
		var watch = Stopwatch.StartNew();
		var output = await Stamp(input, model);
		watch.Stop();

		Assert.Equal(50, Pictures(output));
		Assert.True(watch.ElapsedMilliseconds < 1000, $"took {watch.ElapsedMilliseconds} ms");
	}

	/// <summary>Writes the human-check sample when CORETRACK_POL_SAMPLE_DIR is set (not an assertion test).</summary>
	[Fact]
	public async Task Sample_document_for_a_human_to_open_in_Word()
	{
		var dir = Environment.GetEnvironmentVariable("CORETRACK_POL_SAMPLE_DIR");
		if (string.IsNullOrEmpty(dir)) return;

		var input = Docx([
			new Paragraph(R("Information Security Policy", bold: true)),
			P("I have read and understood this policy."),
			P("Employee: ", Employee),
			new Paragraph(R("Management: {Manage"), R("mentSigna", bold: true), R("ture}")),
			P("Unknown placeholders such as {Other} are left alone."),
		]);
		var model = Model([
			Fill(Employee, "data:image/png;base64," + Convert.ToBase64String(TestPng.Make(300, 100, 0)), "Ana Cruz / December 03, 2026 10:00:00 AM"),
			Fill(Management, "data:image/png;base64," + Convert.ToBase64String(TestPng.Make(240, 120, 1)), "Ben Reyes / December 02, 2026 09:15:30 AM"),
		]);

		Directory.CreateDirectory(dir);
		await File.WriteAllBytesAsync(Path.Combine(dir, "policy-fixture.docx"), input);
		await File.WriteAllBytesAsync(Path.Combine(dir, "policy-stamped-sample.docx"), await Stamp(input, model));
	}

	/// <summary>Real, decodable PNGs (a drawn squiggle on a transparent background) built without an imaging library.</summary>
	private static class TestPng
	{
		public static byte[] Make(int width, int height, int style = 0)
		{
			var rows = new byte[height * (1 + width * 4)];
			for (var y = 0; y < height; y++)
			{
				var rowStart = y * (1 + width * 4);
				rows[rowStart] = 0; // filter: none
			}

			for (var x = 0; x < width; x++)
			{
				var t = x / (double)width;
				var centre = height / 2.0 + Math.Sin(t * (style == 0 ? 14 : 9)) * height * 0.3 * (1 - t * 0.5);
				for (var dy = -2; dy <= 2; dy++)
				{
					var y = (int)Math.Round(centre) + dy;
					if (y < 0 || y >= height) continue;
					var o = y * (1 + width * 4) + 1 + x * 4;
					rows[o] = 20; rows[o + 1] = 40; rows[o + 2] = style == 0 ? (byte)140 : (byte)60; rows[o + 3] = 255;
				}
			}

			return Encode(width, height, rows);
		}

		/// <summary>A PNG signature and IHDR only (a declared size, no pixels): the header check must refuse it.</summary>
		public static byte[] HeaderOnly(int width, int height)
		{
			using var output = new MemoryStream();
			output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
			Chunk(output, "IHDR", Ihdr(width, height));
			return output.ToArray();
		}

		public static byte[] MinimalJpegHeader(int width, int height)
		{
			var bytes = new List<byte> { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 0x08 };
			bytes.AddRange([(byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 0x01, 0x01, 0x11, 0x00]);
			bytes.AddRange([0xFF, 0xD9]);
			return bytes.ToArray();
		}

		private static byte[] Encode(int width, int height, byte[] rows)
		{
			using var output = new MemoryStream();
			output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
			Chunk(output, "IHDR", Ihdr(width, height));

			using (var compressed = new MemoryStream())
			{
				using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
					z.Write(rows);
				Chunk(output, "IDAT", compressed.ToArray());
			}

			Chunk(output, "IEND", []);
			return output.ToArray();
		}

		private static byte[] Ihdr(int width, int height)
		{
			var data = new byte[13];
			BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(0, 4), width);
			BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4, 4), height);
			data[8] = 8; data[9] = 6; // 8-bit RGBA
			return data;
		}

		private static void Chunk(Stream output, string type, byte[] data)
		{
			var length = new byte[4];
			BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
			output.Write(length);
			var body = new byte[4 + data.Length];
			System.Text.Encoding.ASCII.GetBytes(type).CopyTo(body, 0);
			data.CopyTo(body, 4);
			output.Write(body);
			var crc = new byte[4];
			BinaryPrimitives.WriteUInt32BigEndian(crc, Crc(body));
			output.Write(crc);
		}

		private static uint Crc(byte[] bytes)
		{
			var crc = 0xFFFFFFFFu;
			foreach (var b in bytes)
			{
				crc ^= b;
				for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
			}

			return ~crc;
		}
	}
}
