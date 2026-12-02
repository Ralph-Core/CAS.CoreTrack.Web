using System.Text;
using CAS.CoreTrack.Application.Features.Ovr;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>
/// The OVR PDF (Plan 07). QuestPDF subsets its fonts, so the page text is not readable from the bytes; content is
/// asserted through the document's pinned texts, which Compose prints verbatim, and the real renderer proves each
/// variant lays out to a PDF.
/// </summary>
public sealed class OvrDocumentTests
{
	static OvrDocumentTests() => QuestPDF.Settings.License = LicenseType.Community;

	private static readonly QuestPdfRenderer Renderer = new();

	private static OvrSignatureDto Sig(string role, string name, DateTime at) =>
		new() { Role = role, SignerName = name, Signature = QuestPdfRendererTests.Png, SignedAt = at };

	private static OvrDetailDto Detail() => new()
	{
		Id = 42,
		EmployeeId = 10,
		EmployeeName = "Ana Cruz",
		PositionTitle = "Customer Service Representative",
		DepartmentName = "Support",
		TeamLeads = [new() { EmployeeId = 2, Name = "Tess Lead" }, new() { EmployeeId = 3, Name = "Tom Lead" }],
		Violations = [new() { ViolationTypeId = 11, ViolationName = "Ops House Rules" }, new() { ViolationTypeId = 13, ViolationName = "Others", Specifics = "Tailgating" }],
		OffenseLevels = [new() { OffenseLevelId = 22, OffenseLevelName = "Serious" }],
		OffenseItems =
		[
			new() { OffenseItemId = 312, OffenseName = "Sleeping on duty", OffenseLevelId = 22, OffenseLevelName = "Serious" },
			new() { OffenseItemId = 302, OffenseName = "Others", OffenseLevelId = 22, OffenseLevelName = "Serious", Specifics = "Used phone on floor" }
		],
		Sanctions = [new() { SanctionTypeId = 42, SanctionName = "Written Warning" }],
		DiscussionSummary = "<p>Discussed the <strong>incident</strong>.</p>",
		ViolationSummary = "<p>Slept at 3 AM.</p><table><tr><td>Time</td><td>03:00</td></tr></table>",
		SupervisorCommentsCommitments = "<p>Will monitor.</p>",
		AdditionalNotes = "<p>Follow-up on December 17.</p>",
		EmployeeCommentsCommitments = "<p>I will stay awake.</p>",
		Status = "Completed",
		SupervisorName = "Tess Lead",
		CreatedAt = new DateTime(2026, 12, 3, 10, 0, 0),
		Signatures = [Sig("Supervisor", "Tess Lead", new DateTime(2026, 12, 3, 10, 0, 0)), Sig("Employee", "Ana Cruz", new DateTime(2026, 12, 4, 15, 30, 0))]
	};

	private static async Task Render(OvrDetailDto detail)
	{
		var bytes = await Renderer.RenderAsync(OvrDocumentService.PdfTemplate, new OvrDocumentModel(detail));
		Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
	}

	[Fact]
	public async Task BR_OVR_005_a_signed_report_renders() => await Render(Detail());

	[Fact]
	public async Task BR_OVR_004_an_unsigned_report_with_no_ticks_renders() =>
		await Render(Detail() with
		{
			Signatures = [], Violations = [], OffenseLevels = [], OffenseItems = [], Sanctions = [], TeamLeads = [],
			EmployeeCommentsCommitments = null, SupervisorName = null
		});

	[Fact]
	public async Task A_model_of_the_wrong_type_throws() =>
		await Assert.ThrowsAsync<ArgumentException>(() => Renderer.RenderAsync(OvrDocumentService.PdfTemplate, "not an ovr"));

	[Fact]
	public void BR_OVR_002_and_005_the_saved_names_print_with_others_text_in_brackets()
	{
		var detail = Detail();
		Assert.Equal("Ops House Rules, Others (Tailgating)", OvrDocument.Violations(detail));
		Assert.Equal("Serious", OvrDocument.OffenseLevels(detail));
		Assert.Equal([("Serious", "Sleeping on duty, Others (Used phone on floor)")], OvrDocument.OffenseItemGroups(detail));
		Assert.Equal("Written Warning", OvrDocument.Sanctions(detail));
		Assert.Equal("Tess Lead, Tom Lead", OvrDocument.TeamLeads(detail));
	}

	[Fact]
	public void Dates_and_signing_times_are_pinned_and_never_invented()
	{
		Assert.Equal("OVR-42", OvrDocument.Reference(42));
		Assert.Equal("December 03, 2026", OvrDocument.Date(new DateTime(2026, 12, 3, 10, 0, 0)));
		Assert.Equal("December 04, 2026 3:30 PM", OvrDocument.SignedDate(Detail().Signatures[1]));
		Assert.Equal("", OvrDocument.SignedDate(null));
		Assert.Equal(5, OvrDocument.WriteUps(Detail()).Count);
	}
}
