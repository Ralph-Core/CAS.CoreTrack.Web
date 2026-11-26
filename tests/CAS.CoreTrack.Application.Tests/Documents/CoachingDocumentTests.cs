using System.Text;
using CAS.CoreTrack.Application.Features.Coaching;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>
/// The coaching PDF (Plan 04 Task 3b). QuestPDF subsets its fonts, so the page text is not readable from the bytes;
/// content is asserted through the document's pinned lines, headings and formats, which Compose prints verbatim, and
/// the real renderer proves each variant lays out to a PDF.
/// </summary>
public sealed class CoachingDocumentTests
{
	static CoachingDocumentTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

	private static readonly QuestPdfRenderer Renderer = new();
	private static readonly CoachingTemplateDto Template = new() { TemplateId = 1, Name = "OPS F002 2025" };

	private static CoachingChecklistItemDto Item(string name, bool ticked, bool active = true, bool others = false, string? specifics = null) =>
		new() { ItemId = 1, Code = name, Name = name, IsActive = active, IsTicked = ticked, RequiresExplanation = others, Specifics = specifics };

	public static CoachingDetailDto Detail(bool completed = true) => new()
	{
		Id = 7,
		EmployeeId = 10,
		EmployeeFirstName = "Ana",
		EmployeeLastName = "Cruz",
		EmployeeName = "Ana Cruz",
		EmployeePosition = "Agent",
		DepartmentId = 19,
		DepartmentName = "SFR3",
		SupervisorId = 2,
		SupervisorName = "Tess Lead",
		CoachingDate = new DateTime(2026, 12, 3, 9, 30, 0),
		Checklist =
		[
			new CoachingChecklistCategoryDto
			{
				CategoryId = 1, Code = "FTC", Name = "Follow Through Coaching", IsActive = true,
				Items = [Item("Peer Coaching", true), Item("Side-by-Side Coaching", false), Item("Others", true, others: true, specifics: " Call listening ")],
			},
			new CoachingChecklistCategoryDto
			{
				CategoryId = 2, Code = "HRV", Name = "House Rules Violation Coaching", IsActive = false,
				Items = [Item("Old Rule", true, active: false), Item("Training COC", false)],
			},
			new CoachingChecklistCategoryDto { CategoryId = 3, Code = "PIP", Name = "PIP Coaching", IsActive = true, Items = [Item("Quality Assurance", false)] },
		],
		PerfConcerns = "<p>Late <strong>twice</strong> on 3 Nov.</p>",
		SupervisorNotes = "<p>Review on 10 Dec.</p>",
		EmployeeResponse = completed ? "<p>Understood.</p>" : null,
		EmployeeCommitment = completed ? "<p>Will log in on time.</p>" : null,
		Attachments = [new CoachingAttachmentDto { AttachmentId = 1, FileName = "evidence.pdf", SizeBytes = 100 }],
		Status = completed ? "Completed" : "Pending",
		IsSignedByEmployee = completed,
		Signatures = completed
			?
			[
				new CoachingSignatureDto { Role = "supervisor", SignerName = "Tess Lead", Signature = QuestPdfRendererTests.Png, SignedAt = new DateTime(2026, 12, 3, 9, 30, 0) },
				new CoachingSignatureDto { Role = "employee", SignerName = "Ana Cruz", Signature = QuestPdfRendererTests.Png, SignedAt = new DateTime(2026, 12, 4, 14, 5, 0) },
			]
			: [new CoachingSignatureDto { Role = "supervisor", SignerName = "Tess Lead", Signature = QuestPdfRendererTests.Png, SignedAt = new DateTime(2026, 12, 3, 9, 30, 0) }],
	};

	private static async Task<byte[]> Render(CoachingDetailDto detail)
	{
		var bytes = await Renderer.RenderAsync(CoachingDocumentService.PdfTemplate, new CoachingDocumentModel(detail, Template));
		Assert.NotEmpty(bytes);
		Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
		// Set CORETRACK_SAMPLE_PDF_DIR to look at the output by eye; unset in normal runs.
		if (Environment.GetEnvironmentVariable("CORETRACK_SAMPLE_PDF_DIR") is { Length: > 0 } dir)
			File.WriteAllBytes(Path.Combine(dir, $"cch-{Guid.NewGuid():N}.pdf"), bytes);
		return bytes;
	}

	[Fact]
	public async Task BR_CCH_004_completed_log_renders() => await Render(Detail());

	[Fact]
	public async Task BR_CCH_004_pending_log_with_no_response_or_employee_signature_renders() => await Render(Detail(completed: false));

	[Fact]
	public async Task BR_CCH_005_log_with_no_ticks_signatures_or_text_renders() =>
		await Render(Detail() with { Checklist = [], Signatures = [], PerfConcerns = null, SupervisorNotes = null, Attachments = [] });

	[Fact]
	public async Task SEC_H1_a_decompression_bomb_signature_is_a_blank_line_not_an_error()
	{
		var bomb = Records.TestPngs.Bomb;
		var detail = Detail();
		await Render(detail with { Signatures = detail.Signatures.Select(s => s with { Signature = bomb }).ToList() });
	}

	[Fact]
	public async Task Hostile_rich_text_still_renders()
	{
		await Render(Detail() with { PerfConcerns = "<p onclick=\"x\">a</p><script>alert(1)</script>", EmployeeResponse = "<img src=\"http://evil/x.png\">" });
	}

	[Fact]
	public async Task BR_SIG_009_no_active_template_renders_the_default_layout()
	{
		var bytes = await Renderer.RenderAsync(CoachingDocumentService.PdfTemplate, new CoachingDocumentModel(Detail(), Template: null));

		Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
	}

	[Fact]
	public async Task A_model_of_the_wrong_type_throws() =>
		await Assert.ThrowsAsync<ArgumentException>(() => Renderer.RenderAsync(CoachingDocumentService.PdfTemplate, "not a coaching log"));

	[Fact]
	public void BR_CCH_005_only_ticked_items_print_and_a_retired_tick_stays()
	{
		var detail = Detail();

		Assert.Equal(["[X] Peer Coaching", "[X] Others: Call listening"], CoachingDocument.TickedLines(detail.Checklist[0]));
		Assert.Equal(["[X] Old Rule"], CoachingDocument.TickedLines(detail.Checklist[1]));
		Assert.Empty(CoachingDocument.TickedLines(detail.Checklist[2]));
	}

	[Fact]
	public void BR_CCH_002_an_others_tick_prints_its_text()
	{
		Assert.Equal("[X] Others: Because", CoachingDocument.Line(Item("Others", true, others: true, specifics: "Because")));
		Assert.Equal("[X] Others:", CoachingDocument.Line(Item("Others", true, others: true)));
	}

	[Fact]
	public void BR_CCH_003_the_coaching_date_is_the_save_date_and_signatures_carry_their_own_dates()
	{
		var detail = Detail();

		Assert.Equal("December 03, 2026", CoachingDocument.CoachingDate(detail.CoachingDate));
		Assert.Equal("December 04, 2026 2:05 PM", CoachingDocument.SignedDate(detail.Signatures[1]));
		Assert.Equal("", CoachingDocument.SignedDate(null)); // never invent a signing time
	}

	[Fact]
	public void BR_CCH_006_start_stop_continue_print_only_when_non_empty()
	{
		using var none = new CoachingDocument(new CoachingDocumentModel(Detail(), Template));
		Assert.False(none.HasMigratedPlan);

		using var some = new CoachingDocument(new CoachingDocumentModel(Detail() with { StartDoing = "<p>Listen</p>", StopDoing = "  ", ContinueDoing = "<p>Arrive early</p>" }, Template));
		Assert.Equal([CoachingDocument.StartHeading, CoachingDocument.ContinueHeading], some.MigratedPlanHeadings);
	}

	[Fact]
	public void BR_CCH_003_attachment_names_are_listed_with_a_migrated_name_last()
	{
		using var document = new CoachingDocument(new CoachingDocumentModel(Detail() with { MigratedAttachmentFileName = "old.pdf" }, Template));

		Assert.Equal(["evidence.pdf", "old.pdf"], document.AttachmentNames);
	}
}
