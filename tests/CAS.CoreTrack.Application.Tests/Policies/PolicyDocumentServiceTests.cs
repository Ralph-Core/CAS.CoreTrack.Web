using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Features.Policies;
using static CAS.CoreTrack.Application.Tests.Policies.PolicyDb;

namespace CAS.CoreTrack.Application.Tests.Policies;

/// <summary>
/// Preview and download (ruling R7, BR-POL-003): access first, the file read by the name on the document, and the fill
/// model the stamper receives (the recording stamper returns the stored bytes, as the 3a stub does).
/// </summary>
public sealed class PolicyDocumentServiceTests : PolicyTestBase
{
	private static IReadOnlyDictionary<string, PolicyStampFill> Fills(PolicyStampModel model) =>
		model.Fills.ToDictionary(f => f.Placeholder);

	[Fact]
	public async Task BR_POL_003_assignee_preview_is_their_own_copy()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));
		await SignAsync(PolicyDb.Admin, id);

		var before = await Files(Agent10, s => s.PreviewAsync(id));
		Assert.Equal(DocxBytes, before.Content);
		Assert.Equal("Code of Conduct.docx", before.FileName);
		var unsigned = Pol.Stamper.Models[^1];
		Assert.Contains(PolicyStampModelBuilder.EmployeeSignature, unsigned.Blanks); // not acknowledged yet: blank
		Assert.Equal($"First{PolicyDb.Admin} Last{PolicyDb.Admin} / December 03, 2026 10:00:00 AM",
			Fills(unsigned)[PolicyStampModelBuilder.ManagementSignature].Caption);

		await AcknowledgeAsync(Agent10, id);
		await SignCopyAsync(Dl19, id, Agent10);
		await Files(Agent10, s => s.PreviewAsync(id));

		var signed = Fills(Pol.Stamper.Models[^1]);
		Assert.Equal("First10 Last10 / December 03, 2026 10:00:00 AM", signed[PolicyStampModelBuilder.EmployeeSignature].Caption);
		// The copy signature replaces the Management slot in Agent10's copy only.
		Assert.StartsWith($"First{Dl19} Last{Dl19}", signed[PolicyStampModelBuilder.ManagementSignature].Caption);

		await Files(Agent11, s => s.PreviewAsync(id));
		Assert.StartsWith($"First{PolicyDb.Admin} Last{PolicyDb.Admin}",
			Fills(Pol.Stamper.Models[^1])[PolicyStampModelBuilder.ManagementSignature].Caption);
	}

	[Fact]
	public async Task BR_POL_003_manager_preview_is_the_template_with_employee_signature_blank()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));
		await AcknowledgeAsync(Agent10, id);

		await Files(Om, s => s.PreviewAsync(id));

		var model = Pol.Stamper.Models[^1];
		Assert.Empty(model.Fills);
		Assert.Equal(["{EmployeeSignature}", "{HRManagerSignature}", "{ManagementSignature}", "{RetiredSignature}"], model.Blanks);
	}

	[Fact]
	public async Task BR_POL_003_manager_downloads_an_acknowledged_employees_copy_only()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));

		var pending = await Assert.ThrowsAsync<ConflictException>(() => Files(PolicyDb.Admin, s => s.DownloadAsync(id, Agent10)));
		Assert.Equal(PolicyMessages.NotAcknowledged, pending.Message);

		await AcknowledgeAsync(Agent10, id);
		var file = await Files(PolicyDb.Admin, s => s.DownloadAsync(id, Agent10));
		Assert.Equal("Code of Conduct_First10_Last10.docx", file.FileName);
		Assert.Equal(DocxBytes, file.Content);
	}

	[Fact]
	public async Task BR_POL_001_an_assignee_downloads_only_their_own_copy()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));
		await AcknowledgeAsync(Agent11, id);

		// Own copy, employeeId omitted or their own, whatever its state.
		Assert.Equal("Code of Conduct_First10_Last10.docx", (await Files(Agent10, s => s.DownloadAsync(id, null))).FileName);
		Assert.NotNull(await Files(Agent10, s => s.DownloadAsync(id, Agent10)));
		// Someone else's copy needs manage reach: the same 404 as a missing document.
		var other = await Assert.ThrowsAsync<NotFoundException>(() => Files(Agent10, s => s.DownloadAsync(id, Agent11)));
		Assert.Equal(Missing(id), other.Message);
		// Neither assigned nor managed: 404 on both routes.
		await Assert.ThrowsAsync<NotFoundException>(() => Files(Agent20, s => s.PreviewAsync(id)));
		await Assert.ThrowsAsync<NotFoundException>(() => Files(Agent20, s => s.DownloadAsync(id, null)));
	}

	[Fact]
	public async Task R10_a_transferee_who_acknowledged_still_has_the_document_and_their_own_copy()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));
		await AcknowledgeAsync(Agent10, id);
		Pol.Transfer(Agent10, Department7, BravoTeam);

		// BR-ACC-002: my signed copy is a record about me, so it stays in My Records as Acknowledged...
		var mine = Assert.Single(await MineAsync(Agent10));
		Assert.Equal((id, PolicyStatuses.Acknowledged), (mine.DocumentId, mine.Status));
		var header = (await As(Agent10, s => s.GetByIdAsync(id))).Data!;
		Assert.Equal((false, false, (DateTime?)Scorecard.ScorecardDb.Now), (header.IsAssigned, header.CanAcknowledge, header.AcknowledgedAt));

		// ...with their own copy (their signature stamped) on preview and download...
		await Files(Agent10, s => s.PreviewAsync(id));
		Assert.Contains(Pol.Stamper.Models[^1].Fills, f => f.Placeholder == PolicyStampModelBuilder.EmployeeSignature);
		Assert.Equal("Code of Conduct_First10_Last10.docx", (await Files(Agent10, s => s.DownloadAsync(id, null))).FileName);

		// ...but acknowledging again is still refused, and it never counts toward progress (R4).
		var again = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));
		Assert.Equal(PolicyMessages.AlreadyAcknowledged, again.Message);
		var row = (await TableAsync(PolicyDb.Admin)).Data.Single();
		Assert.Equal((4, 0, 0), (row.Required, row.Acknowledged, row.Progress));
	}

	[Fact]
	public async Task R10_a_transferee_who_never_acknowledged_loses_the_document()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));
		Pol.Transfer(Agent11, Department7, BravoTeam);

		Assert.Empty(await MineAsync(Agent11));
		await Assert.ThrowsAsync<NotFoundException>(() => As(Agent11, s => s.GetByIdAsync(id)));
		await Assert.ThrowsAsync<NotFoundException>(() => Files(Agent11, s => s.PreviewAsync(id)));
		await Assert.ThrowsAsync<NotFoundException>(() => Files(Agent11, s => s.DownloadAsync(id, null)));
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(Agent11, id));
	}

	[Fact]
	public async Task BR_POL_003_a_migrated_document_without_a_stored_file_is_409()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));
		Pol.Db.Exec($"UPDATE pol.Documents SET StoredFileName = NULL WHERE DocumentId = {id}");

		var preview = await Assert.ThrowsAsync<ConflictException>(() => Files(Agent10, s => s.PreviewAsync(id)));
		Assert.Equal(PolicyMessages.FileNotAvailable, preview.Message);
		await Assert.ThrowsAsync<ConflictException>(() => Files(Agent10, s => s.DownloadAsync(id, null)));
		Assert.False(Assert.Single(await MineAsync(Agent10)).FileAvailable);
		// Out of reach still answers 404 first.
		await Assert.ThrowsAsync<NotFoundException>(() => Files(Agent20, s => s.PreviewAsync(id)));
	}
}
