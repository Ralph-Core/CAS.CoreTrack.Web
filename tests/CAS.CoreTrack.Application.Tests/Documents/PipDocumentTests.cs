using System.Text;
using CAS.CoreTrack.Application.Features.Pips;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>
/// The PIP PDF (Plan 05 Task 3b, ruling R14). QuestPDF subsets its fonts, so the page text is not readable from the
/// bytes; content is asserted through the document's pinned texts and formats, which Compose prints verbatim, and the
/// real renderer proves each variant lays out to a PDF.
/// </summary>
public sealed class PipDocumentTests(Xunit.Abstractions.ITestOutputHelper output)
{
	static PipDocumentTests() => QuestPDF.Settings.License = LicenseType.Community;

	private static readonly QuestPdfRenderer Renderer = new();

	private static PipSignatureDto Sig(string role, string name, DateTime at, string? image = null) =>
		new() { Role = role, SignerName = name, Signature = image ?? QuestPdfRendererTests.Png, SignedAt = at };

	private static PipCheckInNoteDto Note(int id, string name, string? notes) =>
		new() { ObjectiveId = id, ObjectiveName = name, Notes = notes };

	private static PipCheckInDto CheckIn(int id, DateOnly date, bool employeeSigned, string?[] notes) => new()
	{
		CheckInId = id,
		CheckInDate = date,
		WeeklyCheckoutDate = date.AddDays(2),
		EvaluationStart = date.AddDays(-7),
		EvaluationEnd = date,
		ManagerId = 2,
		ManagerName = "Tess Lead",
		IsSignedByEmployee = employeeSigned,
		Notes = notes.Select((n, i) => Note(i + 1, $"Objective {i + 1}", n)).ToList(),
		Signatures = employeeSigned
			? [Sig("Manager", "Tess Lead", date.ToDateTime(new TimeOnly(9, 0))), Sig("Employee", "Ana Cruz", date.ToDateTime(new TimeOnly(15, 30)))]
			: [Sig("Manager", "Tess Lead", date.ToDateTime(new TimeOnly(9, 0)))],
	};

	private static string Table =>
		"<table><thead><tr><th>Metric</th><th>Target</th><th>Actual</th></tr></thead>" +
		"<tbody><tr><td>AHT</td><td>300</td><td>420</td></tr><tr><td>QA</td><td>95%</td></tr></tbody></table>";

	private static string Image
	{
		get
		{
			var bytes = Document.Create(d => d.Page(p =>
			{
				p.Size(new PageSize(360, 120));
				p.Margin(0);
				p.Content().Background(Colors.Blue.Lighten3).Padding(8).Text("Screenshot of the QA dashboard").FontSize(18);
			})).GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 96 }).Single();
			return "data:image/png;base64," + Convert.ToBase64String(bytes);
		}
	}

	public static PipDetailDto Detail() => new()
	{
		Id = 12,
		EmployeeId = 10,
		EmployeeFirstName = "Ana",
		EmployeeLastName = "Cruz",
		EmployeeName = "Ana Cruz",
		PositionTitle = "Customer Service Representative",
		DepartmentId = 19,
		DepartmentName = "SFR3",
		L1ManagerId = 2, L1ManagerName = "Tess Lead", L1PositionTitle = "Team Lead",
		L2ManagerId = 3, L2ManagerName = "Mark Boss", L2PositionTitle = "Operations Manager",
		PeriodStart = new DateOnly(2026, 11, 2),
		PeriodEnd = new DateOnly(2026, 12, 15),
		ReviewLength = 6.14m,
		DurationStart = new DateOnly(2026, 11, 9),
		DurationEnd = new DateOnly(2026, 12, 14),
		FirstMonthEndReview = new DateOnly(2026, 12, 2),
		SecondMonthEndReview = null,
		Issues =
		[
			new PipIssueDto { IssueId = 1, Issue = "<p><strong>Quality</strong> below target.</p>", IssueDetails = "<p>QA 82% against 95%.</p>" + Table },
			new PipIssueDto { IssueId = 2, Issue = "<p>Handle time.</p>", IssueDetails = $"<p>Evidence:</p><p><img src=\"{Image}\"></p>" },
			new PipIssueDto { IssueId = 3, Issue = "<p>Adherence.</p>", IssueDetails = null },
			new PipIssueDto { IssueId = 4, Issue = "Legacy plain text issue\nsecond line", IssueDetails = "<ul><li>Late twice</li><li>No call-in</li></ul>" },
		],
		Status = "Pending",
		IsSignedByEmployee = true,
		SupervisorId = 2,
		SupervisorName = "Tess Lead",
		Signatures =
		[
			Sig("Supervisor", "Tess Lead", new DateTime(2026, 11, 2, 10, 0, 0)),
			Sig("Employee", "Ana Cruz", new DateTime(2026, 11, 3, 14, 5, 0)),
		],
		CheckIns =
		[
			CheckIn(1, new DateOnly(2026, 11, 9), true,
				["<p>Improved a little.</p>", "<p>No.</p>", "", "<p>Coaching on calls.</p>", "<p>QA at 90%.</p>", null]),
			CheckIn(2, new DateOnly(2026, 11, 16), false,
				["<p>Better.</p>", "<p>Partly.</p>", "<p>None.</p>", "<p>No.</p>", "<p>QA at 93%.</p>", "<p>Extension required.</p>"]),
		],
	};

	private static async Task<byte[]> Render(PipDetailDto detail, string name = "pip")
	{
		var bytes = await Renderer.RenderAsync(PipDocumentService.PdfTemplate, new PipDocumentModel(detail));
		Assert.NotEmpty(bytes);
		Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
		// Set CORETRACK_SAMPLE_PDF_DIR to look at the output by eye; unset in normal runs.
		if (Environment.GetEnvironmentVariable("CORETRACK_SAMPLE_PDF_DIR") is { Length: > 0 } dir)
			File.WriteAllBytes(Path.Combine(dir, $"{name}-{Guid.NewGuid():N}.pdf"), bytes);
		return bytes;
	}

	[Fact]
	public async Task R14_pip_with_issues_table_image_and_signed_and_unsigned_check_ins_renders() => await Render(Detail(), "pip-sample");

	[Fact]
	public async Task R14_pip_with_no_check_ins_renders() => await Render(Detail() with { CheckIns = [] });

	[Fact]
	public async Task R14_unsigned_pip_with_no_signatures_issues_or_dates_renders() =>
		await Render(Detail() with
		{
			Signatures = [], Issues = [], CheckIns = [], PeriodStart = null, PeriodEnd = null, ReviewLength = null,
			DurationStart = null, DurationEnd = null, FirstMonthEndReview = null, L1ManagerName = null, L2ManagerName = null,
		});

	[Fact]
	public async Task SEC_H1_a_decompression_bomb_signature_is_a_blank_line_not_an_error()
	{
		var bomb = Records.TestPngs.Bomb;
		var detail = Detail();
		await Render(detail with
		{
			Signatures = detail.Signatures.Select(s => s with { Signature = bomb }).ToList(),
			CheckIns = detail.CheckIns.Select(c => c with { Signatures = c.Signatures.Select(s => s with { Signature = bomb }).ToList() }).ToList(),
		});
	}

	/// <summary>The Plan 04 H1 payload shape: the sanitiser writes each no-break space as &amp;nbsp;.</summary>
	private static string NbspPayload(int count) => "<p>a" + string.Concat(Enumerable.Repeat("&nbsp;", count)) + "</p>";

	[Fact]
	public async Task SEC_H1_a_hostile_rich_text_issue_and_note_render_quickly()
	{
		var hostile = NbspPayload(1_666_000);
		Assert.False(RichTextPdf.RendersAsHtml(hostile)); // refused, so the bounded fallback prints it
		var detail = Detail();
		var started = System.Diagnostics.Stopwatch.StartNew();

		await Render(detail with
		{
			Issues = [new PipIssueDto { IssueId = 1, Issue = hostile, IssueDetails = hostile }],
			CheckIns = [detail.CheckIns[0] with { Notes = [Note(1, "Objective 1", hostile)] }],
		});

		Assert.True(started.Elapsed < TimeSpan.FromSeconds(10), $"took {started.Elapsed}");
	}

	/// <summary>A single-colour 2000 x 4000 PNG (the largest image a rich field accepts), built once.</summary>
	private static readonly Lazy<string> FullSizeImage = new(() => Records.TestPngs.SingleColour(2000, 4000));

	[Fact]
	public async Task SEC_H1_one_image_budget_per_pip_document_bounds_hundreds_of_full_size_images()
	{
		// Every rich field at its limit: 20 issues x 2 fields x 6 images, plus 3 check-ins x 6 notes x 6 images = 348
		// images of 8,000,000 pixels. The document's budget (96,000,000) decodes twelve; the rest print the placeholder.
		var field = string.Concat(Enumerable.Repeat($"<p><img src=\"{FullSizeImage.Value}\"></p>", 6));
		Assert.True(RichTextPdf.RendersAsHtml(field));
		Assert.Equal(96_000_000, PipDocument.DocumentPixelBudget);
		var detail = Detail();
		var started = System.Diagnostics.Stopwatch.StartNew();

		await Render(detail with
		{
			Issues = Enumerable.Range(1, 20).Select(n => new PipIssueDto { IssueId = n, Issue = field, IssueDetails = field }).ToList(),
			CheckIns = Enumerable.Range(1, 3).Select(n => detail.CheckIns[0] with
			{
				CheckInId = n,
				Notes = Enumerable.Range(1, 6).Select(o => Note(o, $"Objective {o}", field)).ToList(),
			}).ToList(),
		}, "pip-image-budget");

		output.WriteLine($"SEC H1 image-budget render: {started.Elapsed.TotalMilliseconds:F0} ms");
		Assert.True(started.Elapsed < TimeSpan.FromSeconds(10), $"took {started.Elapsed}");
	}

	[Fact]
	public async Task A_model_of_the_wrong_type_throws() =>
		await Assert.ThrowsAsync<ArgumentException>(() => Renderer.RenderAsync(PipDocumentService.PdfTemplate, "not a pip"));

	[Fact]
	public void R14_an_empty_check_in_note_prints_N_A()
	{
		Assert.Equal("N/A", PipDocument.EmptyNote); // the empty text handed to RichTextPdf.Compose for every note
	}

	[Fact]
	public void BR_PIP_001_review_length_prints_with_up_to_two_decimals()
	{
		Assert.Equal("6.14", PipDocument.ReviewLength(6.14m));
		Assert.Equal("2", PipDocument.ReviewLength(2.00m));
		Assert.Equal("1.5", PipDocument.ReviewLength(1.50m));
		Assert.Equal("", PipDocument.ReviewLength(null));
	}

	[Fact]
	public void R14_dates_signing_times_and_issue_labels_are_pinned_and_never_invented()
	{
		var detail = Detail();

		Assert.Equal("November 02, 2026", PipDocument.Date(detail.PeriodStart));
		Assert.Equal("", PipDocument.Date(null));
		Assert.Equal("November 03, 2026 2:05 PM", PipDocument.SignedDate(detail.Signatures[1]));
		Assert.Equal("", PipDocument.SignedDate(null));
		Assert.Equal("Performance Issue 3", PipDocument.IssueLabel(3));
		Assert.Equal("November 02, 2026 - November 09, 2026",
			PipDocument.EvaluationPeriod(detail.CheckIns[0] with { EvaluationStart = new DateOnly(2026, 11, 2), EvaluationEnd = new DateOnly(2026, 11, 9) }));
	}

	[Fact]
	public void R14_the_responsibilities_text_follows_the_old_template()
	{
		Assert.Equal(["Employee", "Supervisor", "Manager"], PipDocument.ResponsibilityLines.Select(r => r.Role));
		Assert.Equal([2, 4, 4], PipDocument.ResponsibilityLines.Select(r => r.Lines.Length));
	}
}
