using System.IO.Compression;
using System.Text;
using CAS.CoreTrack.Application.Features.PerformanceEvaluations;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>The evaluation PDF (Plan 03 Task 4c). No network, no files: bytes in memory.</summary>
public sealed class EvaluationDocumentTests
{
	static EvaluationDocumentTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

	private static readonly QuestPdfRenderer Renderer = new();

	public static EvaluationDetailDto Detail(
		bool metrics = false, bool aggregates = false, string? supervisorSignature = QuestPdfRendererTests.Png,
		string? employeeSignature = QuestPdfRendererTests.Png, string status = "Completed")
	{
		var scorecard = QuestPdfRendererTests.Detail(metrics, aggregates);
		return new EvaluationDetailDto
		{
			Id = 7,
			TemplateId = 1,
			TemplateName = "Standard",
			EmployeeId = 10,
			EmployeeFirstName = "Ana",
			EmployeeLastName = "Cruz",
			EmployeeName = "Ana Cruz",
			EmployeePosition = "Agent",
			DepartmentId = 19,
			DepartmentName = "SFR3",
			EvaluatorId = 2,
			EvaluatorName = "Tess Lead",
			EvaluationDate = new DateOnly(2026, 12, 3),
			PeriodStartDate = new DateOnly(2026, 11, 1),
			PeriodEndDate = new DateOnly(2026, 11, 30),
			OverallScore = 3.996m,
			RatingId = 3,
			RatingLabel = "Meets Expectations",
			Sections =
			[
				new EvaluationSectionResultDto
				{
					SectionId = 1, Title = "Quality", Percentage = 60, Rating = 2.4m,
					Items = [new EvaluationScoreItemDto { CriterionId = 1, CriterionName = "Accuracy", Score = 4, Comment = "Solid <work> & fast" },
						new EvaluationScoreItemDto { CriterionId = 2, CriterionName = "Notes", Score = 4 }],
				},
				new EvaluationSectionResultDto
				{
					SectionId = 2, Title = "Conduct", Description = "How they work", Percentage = 40, Rating = 1.596m,
					Items = [new EvaluationScoreItemDto { CriterionId = 3, CriterionName = "Punctuality", Score = 3.99m }],
				},
			],
			Strengths = "<p>Calm under pressure.</p><ul><li>Reliable</li></ul>",
			AreasForImprovement = "<p>Documentation.</p>",
			AdditionalRemarks = null,
			Status = status,
			IsSignedByEmployee = status == "Completed",
			Signatures = status == "Completed"
				?
				[
					new EvaluationSignatureDto { Role = "supervisor", SignerName = "Tess Lead", Signature = supervisorSignature ?? "", SignedAt = new DateTime(2026, 12, 3, 9, 30, 0) },
					new EvaluationSignatureDto { Role = "employee", SignerName = "Ana Cruz", Signature = employeeSignature ?? "", SignedAt = new DateTime(2026, 12, 4, 14, 5, 0) },
				]
				:
				[
					new EvaluationSignatureDto { Role = "supervisor", SignerName = "Tess Lead", Signature = supervisorSignature ?? "", SignedAt = new DateTime(2026, 12, 3, 9, 30, 0) },
				],
			SummaryReport = scorecard.SummaryReport,
		};
	}

	private static void AssertPdf(byte[] bytes)
	{
		Assert.NotEmpty(bytes);
		Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
		// Set CORETRACK_SAMPLE_PDF_DIR to look at the output by eye; unset in normal runs.
		if (Environment.GetEnvironmentVariable("CORETRACK_SAMPLE_PDF_DIR") is { Length: > 0 } dir)
			File.WriteAllBytes(Path.Combine(dir, $"pev-{Guid.NewGuid():N}.pdf"), bytes);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(true, true)]
	public async Task BR_PEV_010_completed_evaluation_renders_with_and_without_the_sfr3_cards(bool metrics, bool aggregates) =>
		AssertPdf(await Renderer.RenderAsync(EvaluationDocumentService.PdfTemplate, Detail(metrics, aggregates)));

	[Fact]
	public async Task BR_PEV_010_pending_evaluation_with_no_employee_signature_renders() =>
		AssertPdf(await Renderer.RenderAsync(EvaluationDocumentService.PdfTemplate, Detail(status: "Pending")));

	[Fact]
	public async Task BR_PEV_010_a_shown_card_with_no_rows_still_renders()
	{
		var detail = Detail() with { SummaryReport = new ScorecardSummaryReportDto { ShowSfr3Metrics = true, ShowSfr3Aggregates = true } };

		AssertPdf(await Renderer.RenderAsync(EvaluationDocumentService.PdfTemplate, detail));
	}

	[Fact]
	public async Task BR_PEV_008_an_evaluation_with_no_sections_or_signatures_renders()
	{
		var detail = Detail() with { Sections = [], Signatures = [], OverallScore = null, RatingLabel = null, Strengths = null };

		AssertPdf(await Renderer.RenderAsync(EvaluationDocumentService.PdfTemplate, detail));
	}

	[Fact]
	public async Task SEC_H1_a_maximum_size_signature_renders()
	{
		var max = MaxSizePng();

		AssertPdf(await Renderer.RenderAsync(EvaluationDocumentService.PdfTemplate, Detail(supervisorSignature: max, employeeSignature: max)));
	}

	[Fact]
	public async Task SEC_H1_a_decompression_bomb_signature_is_a_blank_line_not_an_error()
	{
		var bomb = Records.TestPngs.Bomb;

		AssertPdf(await Renderer.RenderAsync(EvaluationDocumentService.PdfTemplate, Detail(supervisorSignature: bomb, employeeSignature: bomb)));
	}

	[Theory]
	[InlineData(false, false, false)]
	[InlineData(true, false, true)]
	[InlineData(false, true, true)]
	public void BR_PEV_010_the_sfr3_section_appears_only_when_a_frozen_flag_says_so(bool metrics, bool aggregates, bool shown)
	{
		using var document = new EvaluationDocument(Detail(metrics, aggregates));

		Assert.Equal(shown, document.HasSfr3Section);
	}


	[Fact]
	public void BR_PEV_002_section_ratings_print_to_3_dp_and_add_up_to_the_printed_overall()
	{
		var detail = Detail();
		var printed = detail.Sections.Select(s => EvaluationDocument.SectionRating(s.Rating)).ToArray();

		Assert.Equal(["2.400", "1.596"], printed);
		Assert.Equal(detail.OverallScore, detail.Sections.Sum(s => s.Rating)); // fixture consistent: 4 x 60% + 3.99 x 40%
		Assert.Equal("3.996", EvaluationDocument.Overall(detail.OverallScore));
	}

	[Fact]
	public void BR_PEV_003_a_boundary_overall_is_not_rounded_up_on_the_page()
	{
		Assert.Equal("3.996", EvaluationDocument.Overall(3.996m)); // 2 dp would print 4.00 beside "Meets Expectations"
		Assert.Equal("4.000", EvaluationDocument.Overall(4m));
		Assert.Equal("-", EvaluationDocument.Overall(null));
		Assert.Equal("3.99", EvaluationDocument.Grade(3.99m));
	}
	[Fact]
	public async Task A_model_of_the_wrong_type_throws() =>
		await Assert.ThrowsAsync<ArgumentException>(() => Renderer.RenderAsync(EvaluationDocumentService.PdfTemplate, "not an evaluation"));

	/// <summary>A valid 2000 x 1000 greyscale PNG, the largest the signature rules accept.</summary>
	private static string MaxSizePng()
	{
		const int width = 2000, height = 1000;
		using var raw = new MemoryStream();
		using (var z = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
		{
			var row = new byte[width + 1]; // filter byte 0 + black pixels
			for (var y = 0; y < height; y++) z.Write(row);
		}

		using var png = new MemoryStream();
		png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
		var ihdr = new byte[13];
		WriteInt(ihdr, 0, width); WriteInt(ihdr, 4, height);
		ihdr[8] = 8; // bit depth; colour type 0 (greyscale)
		Chunk(png, "IHDR", ihdr);
		Chunk(png, "IDAT", raw.ToArray());
		Chunk(png, "IEND", []);
		return Records.TestPngs.ToDataUrl(png.ToArray());
	}

	private static void Chunk(Stream s, string type, byte[] data)
	{
		var head = new byte[4]; WriteInt(head, 0, data.Length);
		s.Write(head);
		var body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
		s.Write(body);
		var crc = new byte[4]; WriteInt(crc, 0, (int)Crc32(body));
		s.Write(crc);
	}

	private static void WriteInt(byte[] b, int at, int v)
	{
		b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v;
	}

	private static uint Crc32(byte[] data)
	{
		var crc = 0xFFFFFFFFu;
		foreach (var b in data)
		{
			crc ^= b;
			for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
		}
		return ~crc;
	}
}
