using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Features.Coaching;

namespace CAS.CoreTrack.Application.Tests.Coaching;

/// <summary>The request validators (no database) and the upload display name.</summary>
public sealed class CoachingValidatorTests
{
	private const string Png = Records.TestPngs.DataUrl;

	private static CreateCoachingRequest Valid => new()
	{
		EmployeeId = 10,
		PerfConcerns = "Concern",
		SupervisorNotes = "Notes",
		SupervisorSignature = Png
	};

	private static IDictionary<string, string[]> Errors(CreateCoachingRequest request) =>
		new CreateCoachingRequestValidator().Validate(request).ToDictionary();

	[Fact]
	public void Ruling_R11_create_needs_employee_concerns_notes_and_supervisor_signature_with_the_old_messages()
	{
		Assert.Empty(Errors(Valid));

		var errors = Errors(new CreateCoachingRequest { PerfConcerns = "  " });

		Assert.Equal(["Employee Name is required."], errors["EmployeeId"]);
		Assert.Equal(["Performance Concerns or Issues are required."], errors["PerfConcerns"]);
		Assert.Equal(["Supervisor Notes are required."], errors["SupervisorNotes"]);
		Assert.Equal(["Supervisor signature is required."], errors["SupervisorSignature"]);
		// BR-CCH-001: no tick is required; BR-CCH-006: no department is required.
		Assert.False(errors.ContainsKey("Ticks"));
		Assert.False(errors.ContainsKey("DepartmentId"));
	}

	[Fact]
	public void BR_CCH_001_ticks_must_be_well_formed_unique_and_bounded()
	{
		var tick = new CoachingTickRequest { CategoryId = 1, ItemId = 2 };

		Assert.Equal([CoachingMessages.TicksDuplicated], Errors(Valid with { Ticks = [tick, tick] })["Ticks"]);
		Assert.Equal([CoachingMessages.TicksInvalid], Errors(Valid with { Ticks = [tick with { ItemId = 0 }] })["Ticks"]);
		Assert.Equal([CoachingMessages.TicksInvalid],
			Errors(Valid with { Ticks = Enumerable.Range(1, 201).Select(i => tick with { ItemId = i }).ToList() })["Ticks"]);
		Assert.Equal([CoachingMessages.SpecificsTooLong],
			Errors(Valid with { Ticks = [tick with { Specifics = new string('x', 4001) }] })["Ticks"]);
		// The same item under two categories is two ticks (cch.ItemRecords keeps the category).
		Assert.Empty(Errors(Valid with { Ticks = [tick, tick with { CategoryId = 4 }] }));
	}

	[Fact]
	public void Update_removed_attachment_ids_are_positive_and_bounded()
	{
		var validator = new UpdateCoachingRequestValidator();
		var valid = new UpdateCoachingRequest { PerfConcerns = "a", SupervisorNotes = "b", RemovedAttachmentIds = [1, 2] };

		Assert.True(validator.Validate(valid).IsValid);
		Assert.False(validator.Validate(valid with { RemovedAttachmentIds = [0] }).IsValid);
		Assert.False(validator.Validate(valid with { RemovedAttachmentIds = Enumerable.Range(1, 51).ToList() }).IsValid);
	}

	[Theory]
	[InlineData("Week 48.pdf", "Week 48.pdf")]
	[InlineData("C:\\Users\\me\\scan.pdf", "scan.pdf")]
	[InlineData("../../etc/passwd.pdf", "passwd.pdf")]
	[InlineData("bad\"name<>|.pdf", "badname.pdf")]
	[InlineData("line\r\nbreak.pdf", "linebreak.pdf")]
	[InlineData("   ", "document")]
	[InlineData("..", "document")]
	[InlineData(null, "document")]
	public void Upload_display_name_is_cleaned(string? original, string expected) =>
		Assert.Equal(expected, FileUpload.DisplayName(original, "document"));

	[Theory]
	[InlineData("invoice\u202Efdp.exe", "invoicefdp.exe")]   // right-to-left override
	[InlineData("\u200Ereport\u200F.pdf", "report.pdf")]       // LRM / RLM
	[InlineData("a\u202A\u202B\u202C\u202Db.pdf", "ab.pdf")]  // embeddings and pop
	[InlineData("a\u2066\u2067\u2068\u2069b.pdf", "ab.pdf")]  // isolates
	[InlineData("zero\u200Bwidth\uFEFF.pdf", "zerowidth.pdf")]
	[InlineData("\u202E\u2066", "document")]                   // nothing left
	public void SEC_L2_upload_display_name_drops_bidi_and_format_characters(string original, string expected) =>
		Assert.Equal(expected, FileUpload.DisplayName(original, "document"));

	[Fact]
	public void Upload_display_name_keeps_the_extension_when_cut_to_255()
	{
		var name = FileUpload.DisplayName(new string('a', 300) + ".pdf", "document");

		Assert.Equal(FileUpload.MaxDisplayNameLength, name.Length);
		Assert.EndsWith("a.pdf", name);
	}
}
