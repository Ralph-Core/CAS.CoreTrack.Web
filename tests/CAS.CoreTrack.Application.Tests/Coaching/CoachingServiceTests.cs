using System.Diagnostics;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Coaching;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Application.Tests.Scorecard;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Coaching.CoachingDb;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Coaching;

/// <summary>
/// CoachingService, CoachingDocumentService and the Home sources on SQLite with the real file store (see
/// <see cref="CoachingDb"/>): the checklists and their settings (BR-CCH-001/002/005), supporting PDFs and the server
/// coaching date (BR-CCH-003), the acknowledgement lock (BR-CCH-004), the saved department (BR-CCH-006), delete
/// (BR-CCH-007) and the BR-ACC / BR-SIG set of the Scorecard and Performance Evaluation. Each call is its own request.
/// </summary>
public sealed class CoachingServiceTests : IDisposable
{
	private const string Png = Records.TestPngs.DataUrl;
	private static readonly byte[] PdfBytes = "%PDF-1.7\nsupporting document"u8.ToArray();
	private static readonly byte[] DocxBytes = [0x50, 0x4B, 0x03, 0x04, 1, 2, 3, 4];

	private readonly CoachingDb _cch = new();
	private readonly ScorecardDb _db;

	public CoachingServiceTests() => _db = _cch.Db;

	public void Dispose() => _cch.Dispose();

	// ---- helpers: one request per call ------------------------------------------------------

	private async Task<T> As<T>(int employeeId, Func<ICoachingService, Task<T>> call, params string[] codes)
	{
		await using var request = _db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<ICoachingService>());
	}

	private async Task<T> Docs<T>(int employeeId, Func<ICoachingDocumentService, Task<T>> call, params string[] codes)
	{
		await using var request = _db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<ICoachingDocumentService>());
	}

	private static FileUpload Pdf(string name = "evidence.pdf") => new(name, () => new MemoryStream(PdfBytes));

	private static CoachingTickRequest Tick(int category, int item, string? specifics = null) =>
		new() { CategoryId = category, ItemId = item, Specifics = specifics };

	private static CreateCoachingRequest NewLog(int employeeId, params CoachingTickRequest[] ticks) => new()
	{
		EmployeeId = employeeId,
		Ticks = ticks,
		PerfConcerns = "Late logins on 2026-11-30.",
		SupervisorNotes = "Discussed the schedule.",
		SupervisorSignature = Png
	};

	private static UpdateCoachingRequest Edit(IReadOnlyList<CoachingTickRequest>? ticks = null, string notes = "Edited notes.",
		IReadOnlyList<int>? removed = null) => new()
	{
		Ticks = ticks ?? [],
		PerfConcerns = "Late logins on 2026-11-30.",
		SupervisorNotes = notes,
		RemovedAttachmentIds = removed
	};

	private Task<ApiResponse<CoachingDetailDto>> CreateAsync(int creator, CreateCoachingRequest request, params FileUpload[] files) =>
		As(creator, s => s.CreateAsync(request, files));

	private async Task<int> CreateIdAsync(int creator, int employeeId, params FileUpload[] files) =>
		(await CreateAsync(creator, NewLog(employeeId, Tick(Ftc, FtcPeerCoaching)), files)).Data!.Id;

	private Task<ApiResponse<CoachingDetailDto>> UpdateAsync(int caller, int id, UpdateCoachingRequest request, params FileUpload[] files) =>
		As(caller, s => s.UpdateAsync(id, request, files));

	private AcknowledgeCoachingRequest Ack(int id, DateTime? version = null) => new()
	{
		EmployeeResponse = "Understood",
		EmployeeCommitment = "I will log in on time",
		Signature = Png,
		Version = version ?? _cch.Version(id)
	};

	private Task<ApiResponse> AcknowledgeAsync(int employeeId, int id, params string[] codes) =>
		As(employeeId, s => s.AcknowledgeAsync(id, Ack(id)), codes);

	private Task<CoachingDetailDto> DetailAsync(int caller, int id, params string[] codes) =>
		As(caller, async s => (await s.GetByIdAsync(id)).Data!, codes);

	private string? Column(int id, string column) => _db.Text($"SELECT CAST({column} AS TEXT) FROM cch.Sessions WHERE CoachingId = {id}");

	private long Count(string table, string where = "1 = 1") => _db.Scalar($"SELECT COUNT(*) FROM cch.{table} WHERE {where}");

	private static string Missing(int id) => NotFoundException.For("CoachingSession", id).Message;

	private static IEnumerable<(int Category, int Item)> Ticked(CoachingDetailDto detail) =>
		detail.Checklist.SelectMany(c => c.Items.Where(i => i.IsTicked).Select(i => (c.CategoryId, i.ItemId)));

	// ---- BR-CCH-001: the four checklists ---------------------------------------------------------

	[Fact]
	public async Task BR_CCH_001_form_lists_four_checklists_and_nineteen_items_in_order()
	{
		var form = (await As(TlA, s => s.GetFormAsync(OtherDepartment))).Data!;

		Assert.Equal(OtherDepartment, form.DepartmentId);
		Assert.Equal(["FTC", "OPC", "HRV", "PIP"], form.Categories.Select(c => c.Code));
		Assert.Equal(19, form.Categories.Sum(c => c.Items.Count));
		Assert.Equal(["Quality Assurance", "Peer Coaching", "Side-by-Side Coaching", "Client Request Coaching", "Others"],
			form.Categories[0].Items.Select(i => i.Name));
		// "Others" is the item that needs an explanation, last in each checklist.
		Assert.All(form.Categories, c => Assert.True(c.Items[^1].RequiresExplanation));
		Assert.Equal(4, form.Categories.Sum(c => c.Items.Count(i => i.RequiresExplanation)));
	}

	[Fact]
	public async Task BR_CCH_001_save_with_no_tick_succeeds()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10))).Data!;

		Assert.Empty(Ticked(created));
		Assert.Equal(0, Count("ItemRecords"));
	}

	[Fact]
	public async Task BR_CCH_001_each_tick_is_one_row_under_its_checklist()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10, Tick(Ftc, FtcPeerCoaching), Tick(Opc, OpcAuditError)))).Data!;

		Assert.Equal([(Ftc, FtcPeerCoaching), (Opc, OpcAuditError)], Ticked(created));
		Assert.Equal(2, Count("ItemRecords", $"CoachingId = {created.Id}"));
		// D6: CreatedAt from IDateTimeProvider; ADR 0010: CreatedBy is the writer's EmployeeId (the interceptor).
		Assert.Equal(2, Count("ItemRecords", $"CreatedAt = '2026-12-03 10:00:00' AND CreatedBy = {TlA} AND Specifics IS NULL"));
		// The list's "Coaching Actions": the categories ticked, in display order.
		var table = (await As(TlA, s => s.GetTableAsync(new CoachingTableRequest { Length = 10 }))).Data!;
		Assert.Equal(["Follow Through Coaching", "Ops Performance Coaching"], Assert.Single(table.Data).Categories);
	}

	// ---- BR-CCH-002: "Others" ------------------------------------------------------------------

	[Fact]
	public async Task BR_CCH_002_others_requires_text()
	{
		var error = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlA, NewLog(Agent10, Tick(Ftc, FtcPeerCoaching), Tick(Ftc, FtcOthers, "   ")), Pdf()));

		Assert.Equal(["Please specify General Coaching."], error.Errors["Ticks[1].Specifics"]);
		Assert.Single(error.Errors);
		Assert.Equal(0, Count("Sessions"));
		Assert.Equal(0, Count("ItemRecords"));
		Assert.Empty(_cch.StoredFiles()); // refused before any file is written

		// The other three checklists use the plain wording.
		var pip = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent10, Tick(Pip, PipOthers))));
		Assert.Equal(["Please specify."], pip.Errors["Ticks[0].Specifics"]);
	}

	[Fact]
	public async Task BR_CCH_002_others_text_is_saved_and_text_on_other_items_is_not()
	{
		var created = (await CreateAsync(TlA,
			NewLog(Agent10, Tick(Pip, PipOthers, "  Late logins "), Tick(Ftc, FtcPeerCoaching, "x")))).Data!;

		var others = created.Checklist.Single(c => c.CategoryId == Pip).Items.Single(i => i.ItemId == PipOthers);
		Assert.True(others.IsTicked);
		Assert.Equal("Late logins", others.Specifics);
		Assert.Equal("Late logins", _db.Text($"SELECT Specifics FROM cch.ItemRecords WHERE CoachingItemId = {PipOthers}"));
		Assert.Null(_db.Text($"SELECT Specifics FROM cch.ItemRecords WHERE CoachingItemId = {FtcPeerCoaching}"));
	}

	// ---- BR-CCH-003: supporting PDFs and the coaching date --------------------------------------

	[Fact]
	public async Task BR_CCH_003_non_pdf_refused()
	{
		var docx = new FileUpload("notes.docx", () => new MemoryStream(DocxBytes));

		var error = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent10), docx));
		Assert.True(error.Errors.ContainsKey("Files"));
		// A PDF accepted first, then a refused file: the first is purged again, nothing is saved.
		var fakePdf = new FileUpload("renamed.pdf", () => new MemoryStream(DocxBytes)); // content check
		await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent10), Pdf(), fakePdf));
		await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent10), Pdf(), docx));

		Assert.Empty(_cch.StoredFiles());
		Assert.Equal(0, Count("Sessions"));
		Assert.Equal(0, Count("Attachments"));
		Assert.Equal(0, Count("Signatures"));
	}

	[Fact]
	public async Task BR_CCH_003_pdfs_are_stored_with_their_name_size_and_hash()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10), Pdf("C:\\Users\\me\\Week 48 audit.pdf"), Pdf("second.pdf"))).Data!;

		Assert.Equal(["Week 48 audit.pdf", "second.pdf"], created.Attachments.Select(a => a.FileName));
		Assert.All(created.Attachments, a => Assert.Equal(PdfBytes.Length, a.SizeBytes));
		Assert.Equal(2, _cch.StoredFiles().Length);
		Assert.Equal(2, Count("Attachments", $"ContentType = 'application/pdf' AND LENGTH(Checksum) = 64 AND CreatedBy = {TlA} " +
			"AND CreatedAt = '2026-12-03 10:00:00' AND UpdatedAt IS NULL"));
		Assert.Null(created.MigratedAttachmentFileName);
	}

	[Fact]
	public async Task BR_CCH_003_sixth_pdf_refused()
	{
		var six = Enumerable.Range(1, 6).Select(i => Pdf($"{i}.pdf")).ToArray();
		var error = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent10), six));
		Assert.Equal([CoachingMessages.TooManyFiles], error.Errors["Files"]);
		Assert.Empty(_cch.StoredFiles());

		// Five live: an edit adding a sixth is refused; removing one and adding one is accepted (live after the edit).
		var created = (await CreateAsync(TlA, NewLog(Agent10), six[..5])).Data!;
		await Assert.ThrowsAsync<ValidationException>(() => UpdateAsync(TlA, created.Id, Edit(), Pdf("6.pdf")));
		Assert.Equal(5, _cch.StoredFiles().Length);

		var edited = (await UpdateAsync(TlA, created.Id, Edit(removed: [created.Attachments[0].AttachmentId]), Pdf("6.pdf"))).Data!;
		Assert.Equal(["2.pdf", "3.pdf", "4.pdf", "5.pdf", "6.pdf"], edited.Attachments.Select(a => a.FileName));
		// Ruling R11: the removed one is soft-deleted and its file kept.
		Assert.Equal(1, Count("Attachments", "IsDeleted = 1"));
		Assert.Equal(6, _cch.StoredFiles().Length);
	}

	[Fact]
	public async Task SEC_M1_a_log_takes_at_most_twenty_uploads_over_its_life_removed_ones_included()
	{
		FileUpload[] Five(int batch) => Enumerable.Range(1, 5).Select(i => Pdf($"{batch}-{i}.pdf")).ToArray();
		var id = (await CreateAsync(TlA, NewLog(Agent10), Five(1))).Data!.Id;

		// Three edits each replace the five live documents: 20 uploads, 5 live.
		for (var batch = 2; batch <= 4; batch++)
		{
			var live = (await DetailAsync(TlA, id)).Attachments.Select(a => a.AttachmentId).ToList();
			await UpdateAsync(TlA, id, Edit(removed: live), Five(batch));
		}
		Assert.Equal(20, Count("Attachments", $"CoachingId = {id}"));

		// The 21st is refused although only one would be live; nothing is written.
		var current = (await DetailAsync(TlA, id)).Attachments.Select(a => a.AttachmentId).ToList();
		var error = await Assert.ThrowsAsync<ValidationException>(() => UpdateAsync(TlA, id, Edit(removed: current), Pdf("21.pdf")));
		Assert.Equal([CoachingMessages.TooManyUploads], error.Errors["Files"]);
		Assert.Equal(20, _cch.StoredFiles().Length);
		Assert.Equal(5, Count("Attachments", $"CoachingId = {id} AND IsDeleted = 0"));

		// At the limit an edit without new files still saves, and removing still works.
		var edited = (await UpdateAsync(TlA, id, Edit(removed: current[..1]))).Data!;
		Assert.Equal(4, edited.Attachments.Count);
	}

	[Fact]
	public async Task SEC_L1_two_concurrent_edits_cannot_pass_the_five_document_cap()
	{
		var id = (await CreateAsync(TlA, NewLog(Agent10), Pdf("1.pdf"), Pdf("2.pdf"), Pdf("3.pdf"))).Data!.Id;
		// Edit B (two more PDFs) commits between edit A's read (three live) and A's save (two more).
		_db.BeforeNextSave = async () =>
		{
			_db.SetNow(Now.AddMinutes(1));
			await UpdateAsync(TlA, id, Edit(), Pdf("b1.pdf"), Pdf("b2.pdf"));
		};

		var error = await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(Admin, id, Edit(), Pdf("a1.pdf"), Pdf("a2.pdf")));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(5, Count("Attachments", $"CoachingId = {id} AND IsDeleted = 0"));
		Assert.Equal(5, _cch.StoredFiles().Length); // A's two files were purged
	}

	[Fact]
	public async Task BR_CCH_003_pdf_over_10_mb_refused()
	{
		var big = new byte[FilePurposes.DocumentMaxBytes + 1];
		PdfBytes.CopyTo(big, 0);

		await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlA, NewLog(Agent10), new FileUpload("big.pdf", () => new MemoryStream(big))));

		Assert.Empty(_cch.StoredFiles());
		Assert.Equal(0, Count("Sessions"));
	}

	[Fact]
	public async Task BR_CCH_003_removing_an_attachment_of_another_log_is_refused()
	{
		var other = (await CreateAsync(TlA, NewLog(Agent11), Pdf())).Data!;
		var id = await CreateIdAsync(TlA, Agent10);

		var error = await Assert.ThrowsAsync<ValidationException>(() =>
			UpdateAsync(TlA, id, Edit(removed: [other.Attachments[0].AttachmentId])));

		Assert.Equal([CoachingMessages.AttachmentNotFound], error.Errors["RemovedAttachmentIds"]);
		Assert.Equal(0, Count("Attachments", "IsDeleted = 1"));
	}

	[Fact]
	public async Task BR_CCH_003_a_failed_save_purges_the_files_it_wrote()
	{
		_db.BeforeNextSave = () => Task.FromException(new InvalidOperationException("The database is unavailable."));

		await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(TlA, NewLog(Agent10), Pdf(), Pdf("b.pdf")));

		Assert.Empty(_cch.StoredFiles());
		Assert.Equal(0, Count("Sessions"));
	}

	[Fact]
	public async Task BR_CCH_003_coaching_date_is_the_server_save_date_and_no_request_carries_a_date()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		_db.SetNow(Now.AddDays(2));
		var edited = (await UpdateAsync(TlA, id, Edit())).Data!;

		Assert.Equal(Now, edited.CoachingDate);
		Assert.Equal(Now, edited.CreatedAt);
		Assert.Equal(Now.AddDays(2), edited.Version);
		// Ruling R10: no create or edit field is a date (the acknowledgement's Version is the log's stamp, sent back).
		foreach (var type in new[] { typeof(CreateCoachingRequest), typeof(UpdateCoachingRequest), typeof(CoachingTickRequest) })
			Assert.DoesNotContain(type.GetProperties(), p =>
				Nullable.GetUnderlyingType(p.PropertyType) is { } t ? t == typeof(DateTime) || t == typeof(DateOnly)
					: p.PropertyType == typeof(DateTime) || p.PropertyType == typeof(DateOnly));
	}

	[Fact]
	public async Task BR_CCH_003_download_checks_the_log_scope_first()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10), Pdf("Week 48.pdf"))).Data!;
		var other = (await CreateAsync(TlB, NewLog(Agent20), Pdf())).Data!;
		var fileId = created.Attachments[0].AttachmentId;

		var file = await Docs(TlA, d => d.GetAttachmentAsync(created.Id, fileId));
		await using (var content = file.Content)
		using (var copy = new MemoryStream())
		{
			await content.CopyToAsync(copy);
			Assert.Equal(PdfBytes, copy.ToArray());
		}
		Assert.Equal(("Week 48.pdf", "application/pdf"), (file.FileName, file.ContentType));
		// The coached employee can download it too (BR-ACC-002).
		(await Docs(Agent10, d => d.GetAttachmentAsync(created.Id, fileId))).Content.Dispose();

		var thrown = new List<NotFoundException>
		{
			// Out of scope (TlB): 404 before the disk is touched.
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.GetAttachmentAsync(created.Id, fileId))),
			// Another log's file named under this log: the same 404.
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlA, d => d.GetAttachmentAsync(created.Id, other.Attachments[0].AttachmentId))),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlA, d => d.GetAttachmentAsync(created.Id, 999))),
		};

		// A removed attachment and a deleted log: the same 404.
		await UpdateAsync(TlA, created.Id, Edit(removed: [fileId]));
		thrown.Add(await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlA, d => d.GetAttachmentAsync(created.Id, fileId))));
		var second = (await CreateAsync(TlA, NewLog(Agent11), Pdf())).Data!;
		await As(TlA, s => s.DeleteAsync(second.Id));
		thrown.Add(await Assert.ThrowsAsync<NotFoundException>(() =>
			Docs(Admin, d => d.GetAttachmentAsync(second.Id, second.Attachments[0].AttachmentId))));

		Assert.Equal(Missing(created.Id), thrown[0].Message);
		Assert.All(thrown.Take(4), e => Assert.Equal(Missing(created.Id), e.Message));
		Assert.Equal(Missing(second.Id), thrown[4].Message);
	}

	[Fact]
	public async Task BR_CCH_003_a_migrated_attachment_name_is_display_only()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		_db.Exec($"UPDATE cch.Sessions SET AttachmentFileName = 'old scan.pdf', StartDoing = 'Arrive early', StopDoing = '  ' WHERE CoachingId = {id}");

		var detail = await DetailAsync(TlA, id);

		Assert.Equal("old scan.pdf", detail.MigratedAttachmentFileName);
		Assert.Empty(detail.Attachments);
		// Ruling R6: Start/Stop/Continue show only when they hold something.
		Assert.Equal(("Arrive early", (string?)null, (string?)null), (detail.StartDoing, detail.StopDoing, detail.ContinueDoing));
	}

	// ---- BR-CCH-004: acknowledgement and lock ------------------------------------------------------

	[Fact]
	public async Task BR_CCH_004_acknowledge_completes_and_locks_the_log()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		Assert.True((await AcknowledgeAsync(Agent10, id)).IsSuccess);

		var detail = await DetailAsync(Agent10, id);
		Assert.Equal(RecordStatus.Completed, detail.Status);
		Assert.True(detail.IsSignedByEmployee);
		Assert.Equal(("<p>Understood</p>", "<p>I will log in on time</p>"), (detail.EmployeeResponse, detail.EmployeeCommitment));
		var employee = Assert.Single(detail.Signatures, g => g.Role == CoachingSigning.Employee);
		Assert.Equal((Agent10, Now), (employee.SignedByEmployeeId, employee.SignedAt));
	}

	[Fact]
	public void BR_CCH_004_response_commitment_and_signature_are_required()
	{
		var validator = new AcknowledgeCoachingRequestValidator();

		var result = validator.Validate(new AcknowledgeCoachingRequest { EmployeeResponse = " ", Version = Now });

		Assert.Equal(["Employee response is required"], result.ToDictionary()["EmployeeResponse"]);
		Assert.Equal(["Employee commitment is required"], result.ToDictionary()["EmployeeCommitment"]);
		Assert.Equal(["Employee signature is required"], result.ToDictionary()["Signature"]);
		Assert.True(validator.Validate(new AcknowledgeCoachingRequest
		{
			EmployeeResponse = "a", EmployeeCommitment = "b", Signature = Png, Version = Now
		}).IsValid);
	}

	[Fact]
	public async Task BR_CCH_004_a_response_with_no_visible_content_is_refused_and_the_log_stays_pending()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		var error = await Assert.ThrowsAsync<ValidationException>(() =>
			As(Agent10, s => s.AcknowledgeAsync(id, Ack(id) with { EmployeeResponse = "<p></p>" })));

		Assert.Equal(["Employee response is required"], error.Errors["EmployeeResponse"]);
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal(0, Count("Signatures", $"CoachingId = {id} AND Role = 'employee'"));
	}

	[Fact]
	public async Task BR_CCH_004_edit_after_completed_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		// The creator and an Admin alike, even with a refused body (the lock wins over the 400).
		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));
		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(Admin, id, Edit([Tick(Ftc, FtcOthers)]), Pdf()));

		Assert.Equal("<p>Discussed the schedule.</p>", Column(id, "SupervisorNotes"));
		Assert.Empty(_cch.StoredFiles());
	}

	[Fact]
	public async Task BR_CCH_004_acknowledge_with_a_stale_version_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var opened = (await DetailAsync(Agent10, id)).Version;
		Assert.Equal(Now, opened);

		_db.SetNow(Now.AddMinutes(5));
		await UpdateAsync(TlA, id, Edit(notes: "Changed after you read it."));

		var error = await Assert.ThrowsAsync<ConflictException>(() => As(Agent10, s => s.AcknowledgeAsync(id, Ack(id, opened))));
		Assert.Equal(RecordVersion.ChangedMessage, error.Message);
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal(0, Count("Signatures", $"CoachingId = {id} AND Role = 'employee'"));

		var reloaded = await DetailAsync(Agent10, id);
		Assert.True((await As(Agent10, s => s.AcknowledgeAsync(id, Ack(id, reloaded.Version)))).IsSuccess);
	}

	[Fact]
	public async Task BR_CCH_004_an_edit_of_ticks_or_files_only_moves_the_version()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10, Tick(Ftc, FtcPeerCoaching)), Pdf("a.pdf"), Pdf("b.pdf"))).Data!;

		// Same text, one tick removed and one file removed: the employee must still re-read it.
		_db.SetNow(Now.AddMinutes(5));
		var edited = (await UpdateAsync(TlA, created.Id, Edit(notes: "Discussed the schedule.",
			removed: [created.Attachments[0].AttachmentId]))).Data!;

		Assert.Equal(Now.AddMinutes(5), edited.Version);
		Assert.Empty(Ticked(edited));
		await Assert.ThrowsAsync<ConflictException>(() => As(Agent10, s => s.AcknowledgeAsync(created.Id, Ack(created.Id, created.Version))));
		// Only the removed attachment is stamped; the kept one, the signatures and CreatedBy/CreatedAt are untouched.
		Assert.Equal(1, Count("Attachments", "UpdatedAt IS NOT NULL"));
		Assert.Equal(1, Count("Attachments", $"IsDeleted = 1 AND UpdatedBy = {TlA}"));
		Assert.Equal((Now.ToString("yyyy-MM-dd HH:mm:ss"), TlA.ToString()), (Column(created.Id, "CreatedAt"), Column(created.Id, "CreatedBy")));
	}

	// ---- BR-CCH-005: items in settings -------------------------------------------------------

	[Fact]
	public async Task BR_CCH_005_retired_item_hidden_on_new_kept_on_old()
	{
		var id = (await CreateAsync(TlA, NewLog(Agent10, Tick(Opc, OpcAuditError), Tick(Opc, OpcMishandledCases)))).Data!.Id;
		_db.Exec($"UPDATE cch.Items SET IsActive = 0 WHERE CoachingItemId = {OpcAuditError}");

		// Not offered on a new form...
		var form = (await As(TlA, s => s.GetFormAsync(Sfr3Department))).Data!;
		Assert.DoesNotContain(form.Categories.Single(c => c.CategoryId == Opc).Items, i => i.ItemId == OpcAuditError);
		// ...and refused as a new tick (400).
		var error = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent11, Tick(Opc, OpcAuditError))));
		Assert.Equal([CoachingMessages.ItemNotOffered], error.Errors["Ticks[0]"]);

		// Still ticked on the log that used it, shown as retired.
		var audit = (await DetailAsync(TlA, id)).Checklist.Single(c => c.CategoryId == Opc).Items.Single(i => i.ItemId == OpcAuditError);
		Assert.True(audit.IsTicked);
		Assert.False(audit.IsActive);

		// An edit may keep it; it cannot be added to a log that did not have it.
		var edited = (await UpdateAsync(TlA, id, Edit([Tick(Opc, OpcAuditError)]))).Data!;
		Assert.Equal([(Opc, OpcAuditError)], Ticked(edited));
		var other = await CreateIdAsync(TlA, Agent11);
		await Assert.ThrowsAsync<ValidationException>(() => UpdateAsync(TlA, other, Edit([Tick(Opc, OpcAuditError)])));

		// A retired category leaves new forms; a log with a tick in it keeps showing it.
		_db.Exec($"UPDATE cch.Categories SET IsActive = 0 WHERE CoachingCategoryId = {Opc}");
		Assert.DoesNotContain((await As(TlA, s => s.GetFormAsync(Sfr3Department))).Data!.Categories, c => c.CategoryId == Opc);
		var category = (await DetailAsync(TlA, id)).Checklist.Single(c => c.CategoryId == Opc);
		Assert.False(category.IsActive);
		Assert.Equal([OpcAuditError], category.Items.Select(i => i.ItemId));
		Assert.DoesNotContain((await DetailAsync(TlA, other)).Checklist, c => c.CategoryId == Opc);
	}

	[Fact]
	public async Task BR_CCH_005_department_limits_and_the_empty_map_fallback()
	{
		// Audit Error limited to department 7.
		_db.Exec($"INSERT INTO cch.DepartmentItemMap (DepartmentId, CoachingItemId) VALUES ({OtherDepartment}, {OpcAuditError})");

		async Task<IEnumerable<int>> OpcItems(int department) =>
			(await As(TlA, s => s.GetFormAsync(department))).Data!.Categories.Single(c => c.CategoryId == Opc).Items.Select(i => i.ItemId);

		Assert.Contains(OpcAuditError, await OpcItems(OtherDepartment));
		Assert.DoesNotContain(OpcAuditError, await OpcItems(Sfr3Department));
		// An item with no department rows shows for both.
		Assert.Contains(OpcMishandledCases, await OpcItems(OtherDepartment));
		Assert.Contains(OpcMishandledCases, await OpcItems(Sfr3Department));

		// Create: an item that does not fit the employee's department is refused (Agent10 is in 19, Agent20 in 7).
		await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent10, Tick(Opc, OpcAuditError))));
		Assert.True((await CreateAsync(TlB, NewLog(Agent20, Tick(Opc, OpcAuditError)))).IsSuccess);

		// A tick under a category the item is not a member of is refused.
		await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent10, Tick(Ftc, OpcMishandledCases))));

		// Ruling R7: a category with no map rows falls back to Items.CoachingCategoryId...
		_db.Exec($"DELETE FROM cch.CategoryItemMap WHERE CoachingCategoryId = {Ftc}");
		var ftc = (await As(TlA, s => s.GetFormAsync(Sfr3Department))).Data!.Categories.Single(c => c.CategoryId == Ftc);
		Assert.Equal([FtcQualityAssurance, FtcPeerCoaching, FtcSideBySide, FtcClientRequest, FtcOthers], ftc.Items.Select(i => i.ItemId));
		// ...and a category with map rows holds exactly those, in the map's order (a shared item appears in both).
		_db.Exec($"INSERT INTO cch.CategoryItemMap (CoachingCategoryId, CoachingItemId, DisplayOrder) VALUES ({Pip}, {OpcAuditError}, 0)");
		var pip = (await As(TlB, s => s.GetFormAsync(OtherDepartment))).Data!.Categories.Single(c => c.CategoryId == Pip);
		Assert.Equal([OpcAuditError, PipQualityAssurance, PipMonthlyScorecard, PipOverallPerformance, PipOthers], pip.Items.Select(i => i.ItemId));
		Assert.True((await CreateAsync(TlB, NewLog(Agent20, Tick(Pip, OpcAuditError)))).IsSuccess);
	}

	[Fact]
	public async Task BR_CCH_005_form_by_employee_uses_the_placement_department_and_the_create_rules()
	{
		_db.Exec($"INSERT INTO cch.DepartmentItemMap (DepartmentId, CoachingItemId) VALUES ({OtherDepartment}, {OpcAuditError})");

		// Ruling R9: employeeId wins over the picker's department.
		var form = (await As(TlB, s => s.GetFormAsync(Sfr3Department, Agent20))).Data!;
		Assert.Equal((OtherDepartment, "Department7"), (form.DepartmentId, form.DepartmentName));
		Assert.Contains(OpcAuditError, form.Categories.Single(c => c.CategoryId == Opc).Items.Select(i => i.ItemId));

		// The create scope: a hidden employee is 404, yourself 409; without coaching.create 403 before anything.
		await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.GetFormAsync(null, Agent10)));
		await Assert.ThrowsAsync<ConflictException>(() => As(TlB, s => s.GetFormAsync(null, TlB)));
		await using var viewer = _db.RequestWithPermissions(TlB, ["coaching.view"]);
		await Assert.ThrowsAsync<ForbiddenException>(() =>
			viewer.ServiceProvider.GetRequiredService<ICoachingService>().GetFormAsync(null, Agent20));
	}

	// ---- BR-CCH-006: department saved -------------------------------------------------------------

	[Fact]
	public async Task BR_CCH_006_department_saved_at_create_and_not_changed_by_an_edit()
	{
		var created = (await CreateAsync(TlB, NewLog(Agent20) with { DepartmentId = OtherDepartment })).Data!;
		Assert.Equal((OtherDepartment, "Department7"), (created.DepartmentId, created.DepartmentName));
		Assert.Equal(OtherDepartment.ToString(), Column(created.Id, "DepartmentId"));

		// HRIS moves the employee; the log keeps the department it was saved with.
		_db.Exec($"UPDATE app.OperationEmployeeView SET DepartmentId = 12, DepartmentName = 'Department12' WHERE EmployeeId = {Agent20}");
		var edited = (await UpdateAsync(TlB, created.Id, Edit())).Data!;
		Assert.Equal((OtherDepartment, "Department7"), (edited.DepartmentId, edited.DepartmentName));
	}

	[Fact]
	public async Task BR_CCH_006_a_department_other_than_the_server_resolved_one_is_400()
	{
		var error = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlB, NewLog(Agent20) with { DepartmentId = 12 }));

		Assert.Equal([CoachingMessages.DepartmentMismatch], error.Errors["DepartmentId"]);
		Assert.Equal(0, Count("Sessions"));
	}

	// ---- BR-CCH-007: delete ------------------------------------------------------------------

	[Fact]
	public async Task BR_CCH_007_creator_cannot_delete_signed()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));

		Assert.Equal("0", Column(id, "IsDeleted"));
	}

	[Theory]
	[InlineData(AccessTypeCodes.Admin)]
	[InlineData(AccessTypeCodes.OperationsManager)]
	[InlineData(AccessTypeCodes.BusinessProcessManager)]
	public async Task BR_CCH_007_admin_can_delete_signed(string code)
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		Assert.True((await As(Admin, s => s.DeleteAsync(id), code)).IsSuccess);

		Assert.Equal("1", Column(id, "IsDeleted"));                                          // BR-SIG-007: soft
		await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Admin, id));            // ADR 0002
	}

	[Theory]
	[InlineData(AccessTypeCodes.DepartmentLead)]
	[InlineData(AccessTypeCodes.SeniorTeamLead)]
	public async Task BR_CCH_007_dl_and_stl_delete_their_own_pending_log_but_not_their_own_completed_one(string code)
	{
		var pending = (await As(TlA, s => s.CreateAsync(NewLog(Agent10), []), code)).Data!.Id;
		var completed = (await As(TlA, s => s.CreateAsync(NewLog(Agent11), []), code)).Data!.Id;
		await AcknowledgeAsync(Agent11, completed);

		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(completed), code));
		Assert.True((await As(TlA, s => s.DeleteAsync(pending), code)).IsSuccess);

		Assert.Equal(("1", "0"), (Column(pending, "IsDeleted"), Column(completed, "IsDeleted")));
	}

	[Fact]
	public async Task BR_CCH_007_creator_deletes_own_pending_and_the_attachments_are_kept()
	{
		var id = await CreateIdAsync(TlA, Agent10, Pdf());

		await As(TlA, s => s.DeleteAsync(id));

		Assert.Equal("1", Column(id, "IsDeleted"));
		Assert.Equal(1, Count("Attachments", $"CoachingId = {id} AND IsDeleted = 0"));
		Assert.Single(_cch.StoredFiles());
	}

	// ---- BR-ACC / BR-SIG (the Scorecard and Performance Evaluation set) -------------------------------

	[Fact]
	public async Task BR_SIG_001_create_is_pending_with_the_supervisor_signature()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10))).Data!;

		Assert.Equal(RecordStatus.Pending, created.Status);
		Assert.False(created.IsSignedByEmployee);
		Assert.Equal((TlA, TlA, Now, Now), (created.CreatedBy, created.SupervisorId, created.CreatedAt, created.CoachingDate));
		Assert.Equal(("First10 Last10", "First2 Last2", "Position10", "RosterAlpha"),
			(created.EmployeeName, created.SupervisorName, created.EmployeePosition, created.BusinessUnit));
		var signature = Assert.Single(created.Signatures);
		Assert.Equal((CoachingSigning.Supervisor, TlA, Now, Png), (signature.Role, signature.SignedByEmployeeId, signature.SignedAt, signature.Signature));
		Assert.Equal(("<p>Late logins on 2026-11-30.</p>", "<p>Discussed the schedule.</p>"), (created.PerfConcerns, created.SupervisorNotes));
	}

	[Fact]
	public async Task BR_SIG_002_tl_cannot_edit_or_delete_another_creators_log_admin_can_edit_pending()
	{
		var id = await CreateIdAsync(Admin, Agent10); // in TlA's team, written by Admin

		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));

		var edited = (await UpdateAsync(Admin, id, Edit(notes: "By admin."))).Data!;
		Assert.Equal("<p>By admin.</p>", edited.SupervisorNotes);
	}

	[Fact]
	public async Task BR_SCR_007_pattern_rich_fields_are_sanitised_and_hostile_markup_refused()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10) with { PerfConcerns = "<p>Late <strong>twice</strong></p>" })).Data!;
		Assert.Equal("<p>Late <strong>twice</strong></p>", created.PerfConcerns);

		// Markup outside the editor's grammar is refused, not silently stripped (BR-SCR-007 order: PreCheck first).
		var hostile = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent11) with
		{
			PerfConcerns = "<p>Late</p><script>alert(1)</script>"
		}));
		Assert.Equal([CoachingMessages.PerfConcerns.Unsupported], hostile.Errors["PerfConcerns"]);

		var img = $"<img src=\"{Png}\">";
		var error = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewLog(Agent11) with
		{
			SupervisorNotes = "<p>" + string.Concat(Enumerable.Repeat(img, 7)) + "</p>"
		}));
		Assert.Equal(["Supervisor notes can hold at most 6 images."], error.Errors["SupervisorNotes"]);
	}

	[Fact]
	public async Task BR_ACC_004_cannot_create_about_self()
	{
		await Assert.ThrowsAsync<ConflictException>(() => CreateAsync(TlA, NewLog(TlA), Pdf()));
		await Assert.ThrowsAsync<ConflictException>(() => CreateAsync(Admin, NewLog(Admin)));

		Assert.Equal(0, Count("Sessions"));
		Assert.Equal(0, Count("Signatures"));
		Assert.Empty(_cch.StoredFiles());
	}

	[Fact]
	public async Task BR_ACC_002_only_the_coached_employee_acknowledges()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		// TlA sees the log but is not the employee: 409. Agent11 cannot see it: 404.
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(TlA, id));
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(Agent11, id));
		Assert.Equal("Pending", Column(id, "Status"));

		Assert.True((await AcknowledgeAsync(Agent10, id)).IsSuccess);
	}

	[Fact]
	public async Task BR_ACC_001_hr_reaches_no_coaching_log()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		// Decision #2 = D2: HR's reach in EmployeeRecord is None, so every log is the missing-record 404.
		Assert.Equal(Missing(id), (await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Hr, id))).Message);
		Assert.Empty((await As(Hr, s => s.GetTableAsync(new CoachingTableRequest { Length = 10 }))).Data!.Data);
		await Assert.ThrowsAsync<NotFoundException>(() => CreateAsync(Hr, NewLog(Agent10)));
		Assert.Equal(1, Count("Sessions"));
	}

	[Fact]
	public async Task BR_ACC_005_other_team_returns_404()
	{
		var created = (await CreateAsync(TlA, NewLog(Agent10), Pdf())).Data!;
		var id = created.Id;

		var thrown = new List<NotFoundException>
		{
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => UpdateAsync(TlB, id, Edit(), Pdf())),
			await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.DeleteAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.GetPdfAsync(id, null))),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.GetAttachmentAsync(id, created.Attachments[0].AttachmentId))),
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Agent20, id)),
		};
		Assert.All(thrown, e => Assert.Equal(Missing(id), e.Message));

		var table = await As(TlB, s => s.GetTableAsync(new CoachingTableRequest { Length = 50 }));
		Assert.Empty(table.Data!.Data);
		Assert.Equal(0, table.Data.RecordsTotal);
		Assert.Empty(_db.Pdf.Rendered);
		Assert.Single(_cch.StoredFiles()); // the refused edit wrote nothing
		Assert.Equal(0, Count("Sessions", "IsDeleted = 1 OR UpdatedAt IS NOT NULL"));
	}

	[Fact]
	public async Task BR_SIG_006_second_employee_signature_refused()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal("This record is completed and can no longer be signed.", error.Message);
		Assert.Equal(1, Count("Signatures", $"CoachingId = {id} AND Role = 'employee'"));
	}

	[Fact]
	public async Task BR_SIG_006_migrated_employee_signature_on_a_pending_row_blocks_another()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		_db.Exec($"INSERT INTO cch.Signatures (CoachingId, Role, SignedByEmployeeId, Signature, SignedAt) " +
			$"VALUES ({id}, 'Employee', {Agent10}, '{Png}', '2025-01-01 00:00:00')");

		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));
		// Signed means locked for edit too (BR-SIG-002).
		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));

		Assert.Equal(2, Count("Signatures", $"CoachingId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_006_double_acknowledgement_race_stores_one_signature()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		// Request B acknowledges between request A's read (Pending, unsigned) and A's write.
		_db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(1, Count("Signatures", $"CoachingId = {id} AND Role = 'employee'"));
		Assert.Equal("Completed", Column(id, "Status"));
	}

	[Fact]
	public async Task BR_SIG_002_edit_loaded_before_signing_and_saved_after_is_refused_and_its_files_purged()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		_db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit(notes: "Too late."), Pdf()));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("<p>Discussed the schedule.</p>", Column(id, "SupervisorNotes"));
		Assert.Equal("Completed", Column(id, "Status"));
		Assert.Equal(0, Count("Attachments"));
		Assert.Empty(_cch.StoredFiles());
	}

	[Fact]
	public async Task SEC_M4_an_edit_committed_between_the_acknowledgements_read_and_its_save_is_refused()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		// The acknowledgement's version check passes (it read the log before the edit); the edit commits before its save.
		_db.BeforeNextSave = async () =>
		{
			_db.SetNow(Now.AddMinutes(1));
			await UpdateAsync(TlA, id, Edit(notes: "Changed while you signed."));
		};

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal("<p>Changed while you signed.</p>", Column(id, "SupervisorNotes"));
		Assert.Equal(0, Count("Signatures", $"CoachingId = {id} AND Role = 'employee'"));
	}

	[Fact]
	public async Task BR_SIG_007_acknowledgement_loaded_before_a_delete_and_saved_after_is_refused()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		_db.BeforeNextSave = () => As(Admin, s => s.DeleteAsync(id));

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("1", Column(id, "IsDeleted"));
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal(0, Count("Signatures", $"CoachingId = {id} AND Role = 'employee'"));
	}

	// ---- lists, PDF, templates, Home ------------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_001_table_and_tiles_are_scoped_and_filtered()
	{
		var a = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(TlA, Agent11);
		await CreateIdAsync(TlB, Agent20);
		await AcknowledgeAsync(Agent10, a);

		var mine = (await As(TlA, s => s.GetTableAsync(new CoachingTableRequest { Length = 10, SortColumn = "EmployeeName" }))).Data!;
		Assert.Equal(["First10 Last10", "First11 Last11"], mine.Data.Select(r => r.EmployeeName));
		Assert.Equal(2, mine.RecordsTotal);
		Assert.Equal(("Department19", "First2 Last2", "Position10", Now),
			(mine.Data[0].DepartmentName, mine.Data[0].SupervisorName, mine.Data[0].EmployeePosition, mine.Data[0].CoachingDate));

		var all = (await As(Admin, s => s.GetTableAsync(new CoachingTableRequest { Length = 10, DepartmentId = OtherDepartment }))).Data!;
		Assert.Equal([Agent20], all.Data.Select(r => r.EmployeeId));
		var searched = (await As(Admin, s => s.GetTableAsync(new CoachingTableRequest { Length = 10, Search = "Last11" }))).Data!;
		Assert.Equal([Agent11], searched.Data.Select(r => r.EmployeeId));

		var tiles = (await As(TlA, s => s.GetDashboardSummaryAsync(new CoachingDashboardSummaryRequest()))).Data!;
		Assert.Equal((2, 1, 1), (tiles.Records, tiles.Pending, tiles.Completed));
	}

	[Fact]
	public async Task Mine_lists_only_logs_about_me_in_every_status()
	{
		var first = await CreateIdAsync(TlA, Agent10);
		_db.SetNow(Now.AddDays(1));
		var second = await CreateIdAsync(Admin, Agent10);
		await CreateIdAsync(TlA, Agent11);
		await AcknowledgeAsync(Agent10, first);

		var mine = (await As(Agent10, s => s.GetMineAsync())).Data!;

		Assert.Equal([second, first], mine.Select(r => r.Id));
		Assert.Equal(["Pending", "Completed"], mine.Select(r => r.Status));
	}

	[Fact]
	public async Task Pdf_renders_the_log_with_an_active_template_and_is_named_after_the_employee()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		var pdf = await Docs(TlA, d => d.GetPdfAsync(id, null));
		Assert.Equal($"C-{id}-Last10 First10.pdf", pdf.FileName);
		var (template, model) = Assert.Single(_db.Pdf.Rendered);
		Assert.Equal(CoachingDocumentService.PdfTemplate, template);
		var document = Assert.IsType<CoachingDocumentModel>(model);
		Assert.Equal((id, ActiveTemplate), (document.Log.Id, document.Template?.TemplateId)); // omitted = the first active

		await Docs(Agent10, d => d.GetPdfAsync(id, SecondTemplate));
		Assert.Equal(SecondTemplate, ((CoachingDocumentModel)_db.Pdf.Rendered[1].Model!).Template?.TemplateId);

		Assert.Equal(CoachingDocumentService.TemplateUnavailableMessage,
			(await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.GetPdfAsync(id, RetiredTemplate)))).Message);
		// The log's scope comes first: a hidden log is 404 whatever the template.
		await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.GetPdfAsync(id, RetiredTemplate)));
	}

	[Fact]
	public async Task BR_SIG_009_with_no_active_template_the_pdf_renders_the_default_layout()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		_db.Exec("UPDATE cch.Templates SET IsActive = 0");

		// FR I2: an empty template list behaves as today: the dialog lists nothing and the default layout renders.
		Assert.Empty((await Docs(TlA, d => d.GetTemplatesAsync())).Data!);
		var pdf = await Docs(TlA, d => d.GetPdfAsync(id, null));
		Assert.Equal($"C-{id}-Last10 First10.pdf", pdf.FileName);
		var model = Assert.IsType<CoachingDocumentModel>(Assert.Single(_db.Pdf.Rendered).Model);
		Assert.Null(model.Template);
		Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(await RealPdfAsync(model), 0, 4));

		// An explicit template must still be an active one (409), even when none is.
		Assert.Equal(CoachingDocumentService.TemplateUnavailableMessage,
			(await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.GetPdfAsync(id, ActiveTemplate)))).Message);
		_db.Exec("DELETE FROM cch.Templates");
		await Docs(TlA, d => d.GetPdfAsync(id, null));
		Assert.Null(((CoachingDocumentModel)_db.Pdf.Rendered[^1].Model!).Template);
	}

	/// <summary>The model rendered by the real QuestPDF renderer and the real coaching document.</summary>
	private static Task<byte[]> RealPdfAsync(CoachingDocumentModel model)
	{
		QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
		return new QuestPdfRenderer().RenderAsync(CoachingDocumentService.PdfTemplate, model);
	}

	[Fact]
	public async Task SEC_H1_an_agents_response_full_of_no_break_spaces_still_renders_the_pdf_quickly()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		// The auditor's value (a no-break space run counts as one visible character, so the service accepts it; the PDF's
		// check refuses its escaped form) and one just inside the PDF's check (drawn as HTML).
		var request = Ack(id) with
		{
			EmployeeResponse = "<p>a" + new string('\u00A0', 1_666_000) + "</p>",
			EmployeeCommitment = "<p>a" + new string('\u00A0', 999_000) + "</p>",
		};
		Assert.True((await As(Agent10, s => s.AcknowledgeAsync(id, request))).IsSuccess);

		await Docs(Agent10, d => d.GetPdfAsync(id, null));
		var model = Assert.IsType<CoachingDocumentModel>(Assert.Single(_db.Pdf.Rendered).Model);
		Assert.False(RichTextPdf.RendersAsHtml(model.Log.EmployeeResponse));   // the bounded fallback
		Assert.True(RichTextPdf.RendersAsHtml(model.Log.EmployeeCommitment));  // the HTML path, run capped

		var started = Stopwatch.StartNew();
		var bytes = await RealPdfAsync(model);

		Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
		Assert.True(started.Elapsed < TimeSpan.FromSeconds(5), $"the PDF took {started.Elapsed}");
	}

	[Fact]
	public void The_dropdowns_use_the_roster_picker_with_the_coaching_policy()
	{
		// CoachingController's dropdowns/* call IRosterPickerService with CoachingReader.Policy. The Scorecard picker
		// tests pin ScorecardReader.Policy, so they speak for Coaching only while the two are the same policy
		// (both readers are internal, hence reflection).
		static object Policy(string reader) =>
			typeof(ICoachingService).Assembly.GetType($"CAS.CoreTrack.Application.Features.{reader}", throwOnError: true)!
				.GetField("Policy", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!.GetValue(null)!;

		Assert.Same(Policy("Scorecards.ScorecardReader"), Policy("Coaching.CoachingReader"));
		Assert.Same(ScopePolicies.EmployeeRecord, Policy("Coaching.CoachingReader"));
	}

	[Fact]
	public async Task Templates_lists_the_active_ones_by_name()
	{
		var templates = (await Docs(Agent10, d => d.GetTemplatesAsync())).Data!;

		Assert.Equal([(ActiveTemplate, "OPS F002 2025 OPS Follow Through Coaching Template"), (SecondTemplate, "Second Template")],
			templates.Select(t => (t.TemplateId, t.Name)));
	}

	[Fact]
	public async Task BR_ACC_007_home_awaiting_counts_pending_logs_about_me()
	{
		var first = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(Admin, Agent10);
		await CreateIdAsync(TlA, Agent11);

		Task<int> AwaitingAsync(int employeeId) => HomeAsync<IAwaitingSignatureSource, int>(employeeId, s => s.CountAsync());

		Assert.Equal(2, await AwaitingAsync(Agent10));
		await AcknowledgeAsync(Agent10, first);
		Assert.Equal(1, await AwaitingAsync(Agent10));
		Assert.Equal(0, await AwaitingAsync(TlA)); // logs they wrote are not about them
	}

	[Fact]
	public async Task BR_ACC_008_home_recent_activity_is_scoped()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		_db.SetNow(Now.AddMinutes(1));
		await AcknowledgeAsync(Agent10, id);

		var mine = await HomeAsync<IRecentActivitySource, IReadOnlyList<RecentActivityRow>>(TlA, s => s.GetRecentAsync(8));
		var row = Assert.Single(mine);
		Assert.Equal((id, "First10 Last10", "acknowledged", (string?)null, Now.AddMinutes(1)),
			(row.RecordId, row.SubjectName, row.Action, row.ActorName, row.At));
		Assert.Empty(await HomeAsync<IRecentActivitySource, IReadOnlyList<RecentActivityRow>>(TlB, s => s.GetRecentAsync(8)));
	}

	private async Task<TResult> HomeAsync<TSource, TResult>(int employeeId, Func<TSource, Task<TResult>> call)
		where TSource : class
	{
		await using var request = _db.Request(employeeId);
		var source = request.ServiceProvider.GetServices<TSource>()
			.Single(s => s is CoachingAwaitingSource or CoachingRecentSource);
		return await call(source);
	}

	[Fact]
	public async Task Coaching_dashboard_business_unit_filter_uses_the_roster_team()
	{
		// ISS-001 / ADR 0011 section 6: Business Unit = the Team Roster team (500 holds Agent10), not the HRIS team (100).
		var a = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(TlB, Agent20);

		var byRoster = (await As(Admin, s => s.GetTableAsync(new CoachingTableRequest { Length = 50, BusinessUnitId = RosterAlpha }))).Data!;
		Assert.Equal([a], byRoster.Data.Select(r => r.Id));
		Assert.Empty((await As(Admin, s => s.GetTableAsync(new CoachingTableRequest { Length = 50, BusinessUnitId = AlphaTeam }))).Data!.Data);
	}
}
