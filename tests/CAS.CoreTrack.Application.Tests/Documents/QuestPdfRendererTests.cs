using System.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>The scorecard PDF (Plan 02 Task 4b). No network, no files: bytes in memory.</summary>
public sealed class QuestPdfRendererTests
{
	// A 1x1 PNG, the D5 data-URL form the old portal stored.
	public const string Png =
		"data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

	static QuestPdfRendererTests() =>
		// The licence is set at startup by AddInfrastructure; tests build the renderer directly.
		QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

	private static readonly QuestPdfRenderer Renderer = new();

	public static ScorecardDetailDto Detail(
		bool metrics = false, bool aggregates = false, string? supervisorSignature = Png, string? employeeSignature = Png) =>
		new()
		{
			Id = 7,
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
			SupervisorComments = "Good month.",
			AgentComments = null,
			Status = "Completed",
			Signatures =
			[
				new ScorecardSignatureDto { Role = "supervisor", SignerName = "Tess Lead", Signature = supervisorSignature ?? "", SignedAt = new DateTime(2026, 12, 3, 9, 30, 0) },
				new ScorecardSignatureDto { Role = "employee", SignerName = "Ana Cruz", Signature = employeeSignature ?? "", SignedAt = new DateTime(2026, 12, 4, 14, 5, 0) },
			],
			SummaryReport = new ScorecardSummaryReportDto
			{
				Attendance =
				[
					new SummaryAttendanceRow(new DateOnly(2026, 11, 3), new DateTime(2026, 11, 3, 9, 0, 0), new DateTime(2026, 11, 3, 18, 0, 0),
						new DateTime(2026, 11, 3, 9, 12, 0), new DateTime(2026, 11, 3, 18, 0, 0), "LATE", TimeSpan.FromMinutes(12), null),
					new SummaryAttendanceRow(new DateOnly(2026, 11, 4), null, null, null, null, "ABSENT", null, null),
				],
				AbsenceCount = 1,
				LateCount = 1,
				ShowSfr3Metrics = metrics,
				Sfr3Metrics = metrics
					? [new ScorecardScoreDto { PeriodStartDate = new DateOnly(2026, 11, 1), PerformanceScore = 6.5m, Notes = "PPH: 6.5 Points: 40 Hours: 120 Tier: Green" }]
					: [],
				ShowSfr3Aggregates = aggregates,
				Sfr3Aggregates = aggregates
					? [new ScorecardScoreDto { PeriodStartDate = new DateOnly(2026, 11, 1), PerformanceScore = 4.25m, Cadence = "Monthly", Color = "Yellow" }]
					: [],
			},
		};

	private static void AssertPdf(byte[] bytes)
	{
		Assert.NotEmpty(bytes);
		Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(true, true)]
	public async Task BR_SCR_003_scorecard_renders_with_and_without_the_sfr3_cards(bool metrics, bool aggregates)
	{
		var bytes = await Renderer.RenderAsync(ScorecardDocumentService.PdfTemplate, Detail(metrics, aggregates));

		AssertPdf(bytes);
	}

	[Fact]
	public async Task BR_SCR_003_a_shown_card_with_no_rows_still_renders()
	{
		var detail = Detail(metrics: true, aggregates: true) with
		{
			SummaryReport = new ScorecardSummaryReportDto { ShowSfr3Metrics = true, ShowSfr3Aggregates = true },
		};

		AssertPdf(await Renderer.RenderAsync(ScorecardDocumentService.PdfTemplate, detail));
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("data:image/png;base64,")]
	[InlineData("data:image/png;base64,!!!not base64!!!")]
	[InlineData("data:image/png;base64,AAAAAAAAAAAA")]
	[InlineData("iVBORw0KGgoAAAANSUhEUgAAAAEA")]
	public async Task BR_SCR_004_empty_or_bad_signature_is_a_blank_line_not_an_error(string signature)
	{
		var bytes = await Renderer.RenderAsync(
			ScorecardDocumentService.PdfTemplate, Detail(supervisorSignature: signature, employeeSignature: signature));

		AssertPdf(bytes);
	}

	[Fact]
	public async Task A_pending_scorecard_with_no_signatures_renders()
	{
		var detail = Detail() with { Status = "Pending", Signatures = [] };

		AssertPdf(await Renderer.RenderAsync(ScorecardDocumentService.PdfTemplate, detail));
	}

	[Fact]
	public async Task An_unknown_template_throws()
	{
		await Assert.ThrowsAsync<ArgumentException>(() => Renderer.RenderAsync("nope", Detail()));
	}

	[Fact]
	public async Task A_model_of_the_wrong_type_throws()
	{
		await Assert.ThrowsAsync<ArgumentException>(() =>
			Renderer.RenderAsync(ScorecardDocumentService.PdfTemplate, "not a scorecard"));
	}
}
