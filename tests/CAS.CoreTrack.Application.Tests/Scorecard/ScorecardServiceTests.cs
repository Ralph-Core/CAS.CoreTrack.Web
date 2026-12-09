using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Scorecard;

/// <summary>
/// ScorecardService and ScorecardDocumentService on SQLite (see <see cref="ScorecardDb"/>): record scope
/// (BR-ACC-*), the signature lifecycle (BR-SIG-*), the frozen Summary Report (BR-SCR-005) and the
/// acknowledgement email (BR-SCR-004). Each call is its own request, so every read is from the database.
/// </summary>
public sealed class ScorecardServiceTests : IDisposable
{
	private const string Png = Records.TestPngs.DataUrl;
	private static readonly DateOnly Start = new(2026, 11, 1);
	private static readonly DateOnly End = new(2026, 11, 30);

	private readonly ScorecardDb _db = new();

	public void Dispose() => _db.Dispose();

	// ---- helpers: one request per call ------------------------------------------------------

	private async Task<T> As<T>(int employeeId, Func<IScorecardService, Task<T>> call)
	{
		await using var request = _db.Request(employeeId);
		return await call(request.ServiceProvider.GetRequiredService<IScorecardService>());
	}

	private async Task<T> Docs<T>(int employeeId, Func<IScorecardDocumentService, Task<T>> call)
	{
		await using var request = _db.Request(employeeId);
		return await call(request.ServiceProvider.GetRequiredService<IScorecardDocumentService>());
	}

	private static CreateScorecardRequest NewScorecard(int employeeId) => new()
	{
		DepartmentId = Sfr3Department,
		EmployeeId = employeeId,
		EvaluationDate = new DateOnly(2026, 12, 3),
		PeriodStartDate = Start,
		PeriodEndDate = End,
		SupervisorComments = "Keep it up.",
		SupervisorSignature = Png
	};

	private async Task<int> CreateAsync(int creator, int employeeId) =>
		(await As(creator, s => s.CreateAsync(NewScorecard(employeeId)))).Data!.Id;

	private Task<ApiResponse> AcknowledgeAsync(int employeeId, int id, string comments = "I will arrive on time") =>
		As(employeeId, s => s.AcknowledgeAsync(id, new AcknowledgeScorecardRequest { AgentComments = comments, Signature = Png, Version = _db.ScorecardVersion(id) }));

	private Task<ScorecardDetailDto> DetailAsync(int caller, int id) =>
		As(caller, async s => (await s.GetByIdAsync(id)).Data!);

	private static UpdateScorecardRequest Edit(string comments = "Edited.") => new()
	{
		EvaluationDate = new DateOnly(2026, 12, 4),
		PeriodStartDate = Start,
		PeriodEndDate = End,
		SupervisorComments = comments
	};

	// ---- BR-SCR-007: rich Supervisor Comments ----------------------------------------------

	private static string Img => $"<img src=\"{Png}\">";

	private async Task<ValidationException> RefusedAsync(string comments)
	{
		var ex = await Assert.ThrowsAsync<ValidationException>(
			() => As(TlA, s => s.CreateAsync(NewScorecard(Agent10) with { SupervisorComments = comments })));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM scr.Scorecards"));
		return ex;
	}

	private string? Stored(int id) => _db.Text($"SELECT SupervisorComments FROM scr.Scorecards WHERE ScorecardId = {id}");

	[Fact]
	public async Task BR_SCR_007_create_stores_the_sanitised_comment()
	{
		var id = (await As(TlA, s => s.CreateAsync(NewScorecard(Agent10) with
		{
			SupervisorComments = "<p>Keep <span class=\"x\">it</span> up</p>"
		}))).Data!.Id;

		Assert.Equal("<p>Keep it up</p>", Stored(id));
	}

	[Fact]
	public async Task BR_SCR_007_hostile_markup_is_refused_as_unsupported()
	{
		var ex = await RefusedAsync("<p onclick=x>Keep <script>x</script>it up</p>");

		Assert.Equal([ScorecardMessages.SupervisorCommentsUnsupported], ex.Errors["SupervisorComments"]);
	}

	[Fact]
	public async Task BR_SCR_007_too_deep_markup_is_refused_as_too_large()
	{
		var deep = "<p>" + string.Concat(Enumerable.Repeat("<span>", 101)) + "x" + string.Concat(Enumerable.Repeat("</span>", 101)) + "</p>";

		var ex = await RefusedAsync(deep);

		Assert.Equal([ScorecardMessages.SupervisorCommentsTooLarge], ex.Errors["SupervisorComments"]);
	}

	[Fact]
	public async Task BR_SCR_007_image_only_comment_is_accepted()
	{
		var id = (await As(TlA, s => s.CreateAsync(NewScorecard(Agent10) with { SupervisorComments = $"<p>{Img}</p>" }))).Data!.Id;

		Assert.Contains("<img", Stored(id));
	}

	[Fact]
	public async Task BR_SCR_007_table_only_comment_is_accepted()
	{
		var id = (await As(TlA, s => s.CreateAsync(NewScorecard(Agent10) with
		{
			SupervisorComments = "<table><tbody><tr><td>a</td></tr></tbody></table>"
		}))).Data!.Id;

		Assert.Contains("<table", Stored(id));
	}

	[Fact]
	public async Task BR_SCR_007_seven_images_are_refused()
	{
		var ex = await RefusedAsync("<p>" + string.Concat(Enumerable.Repeat(Img, 7)) + "</p>");

		Assert.Equal([ScorecardMessages.SupervisorCommentsTooManyImages], ex.Errors["SupervisorComments"]);
	}

	[Fact]
	public async Task BR_SCR_007_update_with_seven_images_is_refused_and_unchanged()
	{
		var id = await CreateAsync(TlA, Agent10);
		var before = Stored(id);

		var ex = await Assert.ThrowsAsync<ValidationException>(() =>
			As(TlA, s => s.UpdateAsync(id, Edit("<p>" + string.Concat(Enumerable.Repeat(Img, 7)) + "</p>"))));

		Assert.Equal([ScorecardMessages.SupervisorCommentsTooManyImages], ex.Errors["SupervisorComments"]);
		Assert.Equal("<p>Keep it up.</p>", before);
		Assert.Equal(before, Stored(id));
	}

	public static TheoryData<string> EscapingFloods() => Text.RichTextTests.EscapingFloodNames();

	// R19: the escaping floods (the review measured 770 MB to 1.1 GB allocated for three of them) are refused before
	// the sanitiser runs.
	[Theory]
	[MemberData(nameof(EscapingFloods))]
	public async Task BR_SCR_007_escaping_flood_is_refused_before_sanitising(string flood)
	{
		var ex = await RefusedAsync(Text.RichTextTests.EscapingFlood(flood));

		Assert.Equal([ScorecardMessages.SupervisorCommentsTooLarge], ex.Errors["SupervisorComments"]);
		Assert.Equal(0, _db.Sanitizer.Calls);
	}

	// R19 / review Minor 1: an empty line is two tags ("<p><br></p>"), so 3,000 of them (over 6,000 tags) are over the
	// 5,000-tag cap.
	[Fact]
	public async Task BR_SCR_007_empty_line_flood_is_refused_as_too_large()
	{
		var ex = await RefusedAsync("a\n" + new string('\n', 3_000));

		Assert.Equal([ScorecardMessages.SupervisorCommentsTooLarge], ex.Errors["SupervisorComments"]);
		Assert.Equal(0, _db.Sanitizer.Calls);
	}

	[Fact]
	public async Task BR_SCR_007_comment_that_sanitises_to_nothing_is_required()
	{
		var ex = await RefusedAsync("<p><span></span></p>");

		Assert.Equal([ScorecardMessages.SupervisorCommentsRequired], ex.Errors["SupervisorComments"]);
	}

	[Fact]
	public async Task BR_SCR_007_legacy_plain_text_edit_is_stored_as_escaped_html()
	{
		var id = await CreateAsync(TlA, Agent10);

		await As(TlA, s => s.UpdateAsync(id, Edit("Score < 80\nok")));

		Assert.Equal("<p>Score &lt; 80</p><p>ok</p>", Stored(id));
	}

	[Fact]
	public async Task BR_SIG_002_edit_after_signing_is_409_even_with_bad_comments()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await Assert.ThrowsAsync<ConflictException>(() =>
			As(TlA, s => s.UpdateAsync(id, Edit("<p>" + string.Concat(Enumerable.Repeat(Img, 7)) + "</p>"))));
	}

	// ---- the seven named tests (Task 4 brief) -----------------------------------------------

	[Fact]
	public async Task BR_SIG_002_edit_after_employee_signs_is_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		// The creator and an Admin alike: edit stops when the employee signs (409, not 403; question (r)).
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.UpdateAsync(id, Edit())));
		await Assert.ThrowsAsync<ConflictException>(() => As(Admin, s => s.UpdateAsync(id, Edit())));

		Assert.Equal("<p>Keep it up.</p>", _db.Text($"SELECT SupervisorComments FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_002_tl_cannot_delete_signed()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));

		Assert.Equal(0, _db.Scalar($"SELECT IsDeleted FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_002_admin_can_delete_signed()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await As(Admin, s => s.DeleteAsync(id));

		// BR-SIG-007: kept as history; ADR 0002: then answered as missing.
		Assert.Equal(1, _db.Scalar($"SELECT IsDeleted FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM scr.Scorecards"));
		await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Admin, id));
	}

	[Fact]
	public async Task BR_ACC_004_cannot_create_about_self()
	{
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.CreateAsync(NewScorecard(TlA))));
		await Assert.ThrowsAsync<ConflictException>(() => As(Admin, s => s.CreateAsync(NewScorecard(Admin))));

		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM scr.Scorecards"));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM scr.Signatures"));
	}

	[Fact]
	public async Task BR_ACC_005_other_team_returns_404()
	{
		var id = await CreateAsync(TlA, Agent10);
		var missing = NotFoundException.For(nameof(Domain.Entities.CurrentApplication.Tables.Scr.Scorecard), id).Message;

		// Review focus 2: another team's TL cannot open, edit, delete, download, email or sign it: each is 404
		// with exactly the message of a missing id.
		var thrown = new List<NotFoundException>
		{
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.UpdateAsync(id, Edit()))),
			await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.DeleteAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.GetPdfAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.SendEmailAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Agent20, id)),
		};
		Assert.All(thrown, e => Assert.Equal(missing, e.Message));

		// Nor is it listed, and the counts never include it.
		var table = await As(TlB, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50 }));
		Assert.Empty(table.Data!.Data);
		Assert.Equal(0, table.Data.RecordsTotal);
		Assert.Empty(_db.Pdf.Rendered);
		Assert.Empty(_db.Email.Sent);
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM scr.Scorecards WHERE IsDeleted = 1 OR UpdatedAt IS NOT NULL"));
	}

	[Fact]
	public async Task BR_SCR_005_snapshot_frozen_after_acknowledge()
	{
		_db.Staffing(Agent10, "2026-11-03", "ABSENT");
		_db.Staffing(Agent10, "2026-11-04", "ABSENT");
		_db.Metric(1, Agent10, "2026-11-02", 91.5m);
		_db.Aggregate(1, Agent10, "2026-11-01", 88m);
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);
		var signed = await DetailAsync(TlA, id);

		// Later: more absences, and the SFR3 files re-uploaded (the current rows flipped, new rows inserted).
		_db.Staffing(Agent10, "2026-11-05", "ABSENT");
		_db.Staffing(Agent10, "2026-11-06", "ABSENT");
		_db.Exec("UPDATE sfr3.PerformanceMetrics SET IsCurrent = 0; UPDATE sfr3.ScorecardAggregates SET IsCurrent = 0;");
		_db.Metric(2, Agent10, "2026-11-02", 40m);
		_db.Aggregate(2, Agent10, "2026-11-01", 41m);

		// Review focus 1: opening and downloading show what the employee signed.
		var reopened = await DetailAsync(TlA, id);
		await Docs(TlA, d => d.GetPdfAsync(id));

		Assert.Equal(2, signed.SummaryReport.AbsenceCount);
		Assert.Equal([new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 4)], reopened.SummaryReport.Attendance.Select(a => a.ShiftDate));
		Assert.Equal(2, reopened.SummaryReport.AbsenceCount);
		Assert.Equal([91.5m], reopened.SummaryReport.Sfr3Metrics.Select(m => m.PerformanceScore));
		Assert.Equal([88m], reopened.SummaryReport.Sfr3Aggregates.Select(m => m.PerformanceScore));
		Assert.True(reopened.SummaryReport.ShowSfr3Metrics);
		var pdfModel = Assert.IsType<ScorecardDetailDto>(_db.Pdf.Rendered.Last().Model);
		Assert.Equal(2, pdfModel.SummaryReport.Attendance.Count);
		Assert.Equal([91.5m], pdfModel.SummaryReport.Sfr3Metrics.Select(m => m.PerformanceScore));
		Assert.Equal(signed.SnapshotAt, reopened.SnapshotAt);
	}

	[Fact]
	public async Task BR_SIG_006_second_employee_signature_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id, "Again"));

		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM scr.Signatures WHERE ScorecardId = {id} AND Role = 'employee'"));
		Assert.Equal("I will arrive on time", _db.Text($"SELECT AgentComments FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_006_migrated_employee_signature_on_a_pending_row_blocks_another()
	{
		var id = await CreateAsync(TlA, Agent10);
		// A migrated row: Pending, yet already signed by the employee (role spelled differently).
		_db.Exec($"INSERT INTO scr.Signatures (ScorecardId, Role, SignedByEmployeeId, Signature, SignedAt) " +
			$"VALUES ({id}, 'Employee', {Agent10}, '{Png}', '2025-01-01 00:00:00')");

		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(2, _db.Scalar($"SELECT COUNT(*) FROM scr.Signatures WHERE ScorecardId = {id}"));
	}

	// ---- BR-SCR-005: the SFR3 card decision is frozen with the snapshot (fix round 1, I1) -----

	/// <summary>Maps SFR3 department 7 to both cards, so 19 no longer qualifies by default (BR-SCR-003).</summary>
	private void MapBothCardsToDepartment7() =>
		_db.Exec($"INSERT INTO scr.DepartmentScoreSourceMap (MapId, DepartmentId, ScoreSourceId) VALUES " +
			$"(1, {OtherDepartment}, 1), (2, {OtherDepartment}, 2)");

	[Fact]
	public async Task BR_SCR_005_signed_empty_card_survives_a_setting_change()
	{
		// Department 19, default setting: both cards apply, and the aggregate card has no rows.
		_db.Metric(1, Agent10, "2026-11-02", 91.5m);
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);
		Assert.Equal((1L, 1L), (_db.Scalar($"SELECT HasSfr3MetricsCard FROM scr.Scorecards WHERE ScorecardId = {id}"),
			_db.Scalar($"SELECT HasSfr3AggregateCard FROM scr.Scorecards WHERE ScorecardId = {id}")));

		// The setting moves the cards to department 7 only.
		MapBothCardsToDepartment7();

		var detail = await DetailAsync(TlA, id);
		await Docs(TlA, d => d.GetPdfAsync(id));
		var pdfModel = Assert.IsType<ScorecardDetailDto>(_db.Pdf.Rendered.Last().Model);

		foreach (var report in new[] { detail.SummaryReport, pdfModel.SummaryReport })
		{
			Assert.True(report.ShowSfr3Aggregates);   // the empty card it was signed with ("No available report")
			Assert.Empty(report.Sfr3Aggregates);
			Assert.True(report.ShowSfr3Metrics);
			Assert.Equal([91.5m], report.Sfr3Metrics.Select(m => m.PerformanceScore));
		}
	}

	[Fact]
	public async Task BR_SCR_005_signed_record_gains_no_card_from_a_later_mapping()
	{
		// Department 7, default setting: no card.
		var id = await CreateAsync(TlB, Agent20);
		await AcknowledgeAsync(Agent20, id);

		// The setting now maps department 7.
		MapBothCardsToDepartment7();

		var detail = await DetailAsync(TlB, id);
		await Docs(TlB, d => d.GetPdfAsync(id));
		var pdfModel = Assert.IsType<ScorecardDetailDto>(_db.Pdf.Rendered.Last().Model);

		foreach (var report in new[] { detail.SummaryReport, pdfModel.SummaryReport })
		{
			Assert.False(report.ShowSfr3Metrics);
			Assert.False(report.ShowSfr3Aggregates);
		}
	}

	[Fact]
	public async Task BR_SCR_005_unsigned_edit_refreshes_the_card_decision()
	{
		var id = await CreateAsync(TlB, Agent20);
		Assert.False((await DetailAsync(TlB, id)).SummaryReport.ShowSfr3Metrics);
		MapBothCardsToDepartment7();

		var edited = (await As(TlB, s => s.UpdateAsync(id, Edit()))).Data!;

		Assert.True(edited.SummaryReport.ShowSfr3Metrics);
		Assert.True(edited.SummaryReport.ShowSfr3Aggregates);
		Assert.Equal(1, _db.Scalar($"SELECT HasSfr3MetricsCard FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public void BR_SCR_005_no_read_path_consults_the_live_setting()
	{
		// The reader builds detail, PDF model and email from the stored flags only: it has no builder to ask.
		var reader = typeof(IScorecardService).Assembly.GetType("CAS.CoreTrack.Application.Features.Scorecards.ScorecardReader")!;
		Assert.DoesNotContain(reader.GetConstructors().Single().GetParameters(),
			p => p.ParameterType == typeof(Features.Shared.SummaryReport.ISummaryReportBuilder));
	}

	// ---- races (fix round 1, I3): two requests interleaved on the real database ----------------

	[Fact]
	public async Task BR_SIG_006_double_acknowledgement_race_stores_one_signature_and_sends_one_email()
	{
		var id = await CreateAsync(TlA, Agent10);
		// Request B acknowledges between request A's read (Pending, unsigned) and A's write.
		_db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id, "From B");

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id, "From A"));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM scr.Signatures WHERE ScorecardId = {id} AND Role = 'employee'"));
		Assert.Equal("From B", _db.Text($"SELECT AgentComments FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Equal("Completed", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Single(_db.Email.Sent);
	}

	[Fact]
	public async Task BR_SIG_002_edit_loaded_before_signing_and_saved_after_is_refused()
	{
		_db.Staffing(Agent10, "2026-11-03", "ABSENT");
		var id = await CreateAsync(TlA, Agent10);
		// The edit would grow the snapshot to 3 rows if it were saved.
		_db.Staffing(Agent10, "2026-11-04", "ABSENT");
		_db.Staffing(Agent10, "2026-11-05", "ABSENT");
		var snapshotAt = _db.Text($"SELECT SnapshotAt FROM scr.Scorecards WHERE ScorecardId = {id}");
		// The employee signs between the supervisor's read and the supervisor's write.
		_db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.UpdateAsync(id, Edit("Too late."))));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("<p>Keep it up.</p>", _db.Text($"SELECT SupervisorComments FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM scr.AttendanceRecords WHERE ScorecardId = {id}"));
		Assert.Equal(snapshotAt, _db.Text($"SELECT SnapshotAt FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Equal("Completed", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_007_acknowledgement_loaded_before_a_delete_and_saved_after_is_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		// SEC L4: an Admin deletes between the employee's read (available, Pending) and the employee's write.
		_db.BeforeNextSave = () => As(Admin, s => s.DeleteAsync(id));

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(1, _db.Scalar($"SELECT IsDeleted FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Equal("Pending", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Null(_db.Text($"SELECT AgentComments FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Equal(0, _db.Scalar($"SELECT COUNT(*) FROM scr.Signatures WHERE ScorecardId = {id} AND Role = 'employee'"));
		Assert.Empty(_db.Email.Sent);
	}

	[Fact]
	public void Signed_email_is_not_reachable_through_a_public_contract()
	{
		// Minor 1: the unscoped "send the signed email" lives only in the internal ScorecardMail.
		var publicMethods = typeof(IScorecardService).Assembly.GetExportedTypes()
			.Where(t => t.Namespace == typeof(IScorecardService).Namespace)
			.SelectMany(t => t.GetMethods())
			.Select(m => m.Name);
		Assert.DoesNotContain("SendSignedAsync", publicMethods);
	}

	// ---- create, edit, acknowledge ----------------------------------------------------------

	[Fact]
	public async Task BR_SIG_001_create_is_pending_with_supervisor_signature_and_snapshot()
	{
		_db.Staffing(Agent10, "2026-11-01", "ABSENT");     // period start: in
		_db.Staffing(Agent10, "2026-11-30", "UNDERTIME");  // period end: in
		_db.Staffing(Agent10, "2026-12-01", "ABSENT");     // after: out
		_db.Staffing(Agent10, "2026-11-10", "LATE", "00:00:45"); // under 1 minute: dropped
		_db.Metric(1, Agent10, "2026-11-02", 91.5m);

		var created = (await As(TlA, s => s.CreateAsync(NewScorecard(Agent10)))).Data!;

		Assert.Equal(RecordStatus.Pending, created.Status);
		Assert.False(created.IsSignedByEmployee);
		Assert.Equal(TlA, created.EvaluatorId);         // the caller, never a request value
		Assert.Equal(TlA, created.CreatedBy);           // stamped by the interceptor (ADR 0010)
		Assert.Equal(Now, created.CreatedAt);
		Assert.Equal(Now, created.SnapshotAt);
		Assert.Equal("Position10", created.EmployeePosition);  // copied at submit (BR-SIG-008)
		Assert.Equal((Sfr3Department, "Department19"), (created.DepartmentId, created.DepartmentName));
		Assert.Equal("First10 Last10", created.EmployeeName);
		Assert.Equal("First2 Last2", created.EvaluatorName);
		var signature = Assert.Single(created.Signatures);
		Assert.Equal((ScorecardSigning.Supervisor, TlA, Now, Png), (signature.Role, signature.SignedByEmployeeId, signature.SignedAt, signature.Signature));
		Assert.Equal([new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)], created.SummaryReport.Attendance.Select(a => a.ShiftDate));
		Assert.Equal(2, _db.Scalar($"SELECT COUNT(*) FROM scr.AttendanceRecords WHERE ScorecardId = {created.Id} AND CreatedAt = '2026-12-03 10:00:00'"));
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM scr.ScoreRecords WHERE ScorecardId = {created.Id} AND ScoreSourceId = 1"));
		// BR-SCR-003: department 19 with an empty setting gets both cards, the aggregate one empty.
		Assert.True(created.SummaryReport.ShowSfr3Metrics);
		Assert.True(created.SummaryReport.ShowSfr3Aggregates);
		Assert.Empty(created.SummaryReport.Sfr3Aggregates);
	}

	[Fact]
	public async Task BR_SCR_003_no_sfr3_cards_outside_the_sfr3_departments()
	{
		_db.Metric(1, Agent20, "2026-11-02", 91.5m);

		var created = (await As(TlB, s => s.CreateAsync(NewScorecard(Agent20) with { DepartmentId = OtherDepartment }))).Data!;

		Assert.False(created.SummaryReport.ShowSfr3Metrics);
		Assert.False(created.SummaryReport.ShowSfr3Aggregates);
		Assert.Empty(created.SummaryReport.Sfr3Metrics);
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM scr.ScoreRecords"));
	}

	// ---- FR I4: one department per record, for the stored value and the card decision alike ---

	/// <summary>
	/// The view repeats Agent10: an INACTIVE row in department 7 first, then the active row in 19 (SFR3).
	/// An unordered lookup reads the first row; the ordered one (active first) reads 19.
	/// </summary>
	private void Agent10HasAnInactiveRowInDepartment7First() =>
		_db.Exec($"""
			DELETE FROM app.OperationEmployeeView WHERE EmployeeId = {Agent10};
			INSERT INTO app.OperationEmployeeView VALUES (0, {Agent10}, 'First10', 'Last10', 'Old position', NULL,
				{OtherDepartment}, {BravoTeam}, 2, 'Department{OtherDepartment}', 'Team{BravoTeam}', 'e10@corp.test', 2);
			INSERT INTO app.OperationEmployeeView VALUES (1, {Agent10}, 'First10', 'Last10', 'Position10', NULL,
				{Sfr3Department}, {AlphaTeam}, 2, 'Department{Sfr3Department}', 'Team{AlphaTeam}', 'e10@corp.test', 2);
			""");

	[Fact]
	public async Task BR_SCR_003_create_decides_the_cards_from_the_department_it_stores()
	{
		Agent10HasAnInactiveRowInDepartment7First();
		_db.Metric(1, Agent10, "2026-11-02", 91.5m);

		var created = (await As(TlA, s => s.CreateAsync(NewScorecard(Agent10)))).Data!;

		Assert.Equal((Sfr3Department, "Position10"), (created.DepartmentId, created.EmployeePosition));
		Assert.True(created.SummaryReport.ShowSfr3Metrics);   // department 19's cards, not department 7's none
		Assert.Equal([91.5m], created.SummaryReport.Sfr3Metrics.Select(m => m.PerformanceScore));
		Assert.Equal(1, _db.Scalar($"SELECT HasSfr3MetricsCard FROM scr.Scorecards WHERE ScorecardId = {created.Id}"));
	}

	[Fact]
	public async Task BR_SCR_003_summary_report_preview_uses_the_same_ordered_department_as_create()
	{
		Agent10HasAnInactiveRowInDepartment7First();

		var preview = (await As(TlA, s => s.GetSummaryReportAsync(
			new ScorecardSummaryReportRequest { EmployeeId = Agent10, PeriodStartDate = Start, PeriodEndDate = End }))).Data!;

		Assert.True(preview.ShowSfr3Metrics);
		Assert.True(preview.ShowSfr3Aggregates);
	}

	[Fact]
	public async Task BR_SCR_003_edit_decides_the_cards_from_the_stored_department()
	{
		var id = await CreateAsync(TlA, Agent10); // stored department 19, both cards
		// Later HRIS moves Agent10 to department 7 (no SFR3 cards there).
		_db.Exec($"UPDATE app.OperationEmployeeView SET DepartmentId = {OtherDepartment} WHERE EmployeeId = {Agent10}");

		var edited = (await As(TlA, s => s.UpdateAsync(id, Edit()))).Data!;

		Assert.Equal(Sfr3Department, edited.DepartmentId);
		Assert.True(edited.SummaryReport.ShowSfr3Metrics);    // the cards follow the stored department
		Assert.True(edited.SummaryReport.ShowSfr3Aggregates);
	}

	// ---- dashboard tiles --------------------------------------------------------------------

	[Fact]
	public async Task Dashboard_summary_counts_the_table_rows_and_distinct_sfr3_employees()
	{
		// Team A (department 19, SFR3): Agent10 twice (one signed), Agent11 once. Team B: Agent20, no SFR3 cards.
		var first = await CreateAsync(TlA, Agent10);
		await CreateAsync(TlA, Agent10);
		await CreateAsync(TlA, Agent11);
		await As(TlB, s => s.CreateAsync(NewScorecard(Agent20) with { DepartmentId = OtherDepartment }));
		await AcknowledgeAsync(Agent10, first);

		var admin = (await As(Admin, s => s.GetDashboardSummaryAsync(new ScorecardDashboardSummaryRequest()))).Data!;
		Assert.Equal(new ScorecardDashboardSummaryDto { Records = 4, Completed = 1, Pending = 3, Sfr3Employees = 2 }, admin);

		// Scope: TL B sees only team B's record, which has no SFR3 card.
		var tlB = (await As(TlB, s => s.GetDashboardSummaryAsync(new ScorecardDashboardSummaryRequest()))).Data!;
		Assert.Equal(new ScorecardDashboardSummaryDto { Records = 1, Completed = 0, Pending = 1, Sfr3Employees = 0 }, tlB);

		// Filters: the same rows as the table for the same department.
		var filtered = (await As(Admin, s => s.GetDashboardSummaryAsync(
			new ScorecardDashboardSummaryRequest { DepartmentId = OtherDepartment }))).Data!;
		var table = (await As(Admin, s => s.GetTableAsync(
			new ScorecardTableRequest { Length = 50, DepartmentId = OtherDepartment }))).Data!;
		Assert.Equal(table.RecordsFiltered, filtered.Records);
		Assert.Equal(0, filtered.Sfr3Employees);
	}

	[Fact]
	public async Task Dashboard_summary_reads_the_frozen_card_flags()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);
		// The SFR3 setting is later emptied for department 19; the signed record keeps its cards (BR-SCR-005).
		_db.Exec("DELETE FROM scr.DepartmentScoreSourceMap");
		_db.Exec($"INSERT INTO scr.DepartmentScoreSourceMap (DepartmentId, ScoreSourceId) VALUES ({OtherDepartment}, 1)");

		var summary = (await As(Admin, s => s.GetDashboardSummaryAsync(new ScorecardDashboardSummaryRequest()))).Data!;

		Assert.Equal(1, summary.Sfr3Employees);
	}

	[Fact]
	public async Task BR_ACC_001_hr_cannot_create()
	{
		// Decision #2 = D2 (BR-PEV-011): HR reaches no scorecard subject, so the employee is the BR-ACC-005 404.
		await Assert.ThrowsAsync<NotFoundException>(() => As(Hr, s => s.CreateAsync(NewScorecard(Agent10))));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM scr.Scorecards"));
	}

	[Fact]
	public async Task BR_SCR_005_edit_before_signing_refreshes_snapshot()
	{
		_db.Staffing(Agent10, "2026-11-03", "ABSENT");
		_db.Staffing(Agent10, "2026-11-04", "ABSENT");
		var id = await CreateAsync(TlA, Agent10);
		_db.Staffing(Agent10, "2026-11-05", "ABSENT");
		_db.Staffing(Agent10, "2026-11-06", "ABSENT");
		_db.Staffing(Agent10, "2026-11-07", "ABSENT");

		var edited = (await As(TlA, s => s.UpdateAsync(id, Edit()))).Data!;

		Assert.Equal(5, edited.SummaryReport.AbsenceCount);
		Assert.Equal(5, _db.Scalar($"SELECT COUNT(*) FROM scr.AttendanceRecords WHERE ScorecardId = {id}"));
		Assert.Equal("<p>Edited.</p>", edited.SupervisorComments);
		Assert.Equal(new DateOnly(2026, 12, 4), edited.EvaluationDate);
		Assert.Equal(RecordStatus.Pending, edited.Status);
		Assert.Equal(TlA, edited.CreatedBy); // kept on update
	}

	[Fact]
	public async Task BR_SIG_002_tl_cannot_edit_or_delete_another_creators_record_admin_can_edit_unsigned()
	{
		var id = await CreateAsync(Admin, Agent10); // in TlA's team, created by Admin

		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.UpdateAsync(id, Edit())));
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));

		var edited = (await As(Admin, s => s.UpdateAsync(id, Edit("By admin.")))).Data!;
		Assert.Equal("<p>By admin.</p>", edited.SupervisorComments);
	}

	[Fact]
	public async Task BR_SIG_002_tl_deletes_own_unsigned()
	{
		var id = await CreateAsync(TlA, Agent10);

		await As(TlA, s => s.DeleteAsync(id));

		Assert.Equal(1, _db.Scalar($"SELECT IsDeleted FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public async Task BR_SCR_004_acknowledge_completes_and_saves_comments()
	{
		var id = await CreateAsync(TlA, Agent10);

		var result = await AcknowledgeAsync(Agent10, id);

		Assert.True(result.IsSuccess);
		var detail = await DetailAsync(Agent10, id);
		Assert.Equal(RecordStatus.Completed, detail.Status);
		Assert.True(detail.IsSignedByEmployee);
		Assert.Equal("I will arrive on time", detail.AgentComments);
		var employee = Assert.Single(detail.Signatures, s => s.Role == ScorecardSigning.Employee);
		Assert.Equal((Agent10, Now), (employee.SignedByEmployeeId, employee.SignedAt));
	}

	[Fact]
	public async Task BR_SCR_004_only_the_subject_acknowledges()
	{
		var id = await CreateAsync(TlA, Agent10);

		// TlA sees the record but is not the employee: 409. Agent11 cannot see it: 404.
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(TlA, id));
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(Agent11, id));
		Assert.Equal("Pending", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	private Task<ApiResponse> AcknowledgeSeenAsync(int employeeId, int id, DateTime? seen) =>
		As(employeeId, s => s.AcknowledgeAsync(id,
			new AcknowledgeScorecardRequest { AgentComments = "Noted", Signature = Png, Version = seen }));

	[Fact]
	public async Task BR_SIG_001_SEC_M4_acknowledging_a_scorecard_edited_since_it_was_opened_is_409()
	{
		var id = await CreateAsync(TlA, Agent10);
		var opened = (await DetailAsync(Agent10, id)).Version;
		Assert.Equal(Now, opened); // never edited: CreatedAt

		// The supervisor edits after the employee opened the page.
		_db.SetNow(Now.AddMinutes(5));
		await As(TlA, s => s.UpdateAsync(id, Edit("Changed after you read it.")));

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeSeenAsync(Agent10, id, opened));
		Assert.Equal("This record changed after you opened it. Reload and review it before signing.", error.Message);
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeSeenAsync(Agent10, id, null));
		Assert.Equal(0, _db.Scalar($"SELECT COUNT(*) FROM scr.Signatures WHERE ScorecardId = {id} AND Role = 'employee'"));
		Assert.Equal(("Pending", (string?)null),
			(_db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"),
			 _db.Text($"SELECT AgentComments FROM scr.Scorecards WHERE ScorecardId = {id}")));
		Assert.Empty(_db.Email.Sent);

		// Reloaded: the new version (UpdatedAt) signs what the employee now sees.
		var reloaded = await DetailAsync(Agent10, id);
		Assert.Equal(Now.AddMinutes(5), reloaded.Version);
		Assert.True((await AcknowledgeSeenAsync(Agent10, id, reloaded.Version)).IsSuccess);
		Assert.Equal("Completed", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_001_SEC_M4_a_hidden_or_completed_scorecard_keeps_its_own_answer_whatever_the_version()
	{
		var id = await CreateAsync(TlA, Agent10);
		var stale = Now.AddDays(-1);

		// Out of scope stays 404 (ADR 0006), not the version's 409.
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeSeenAsync(Agent11, id, stale));

		await AcknowledgeAsync(Agent10, id);
		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeSeenAsync(Agent10, id, stale));
		Assert.Equal("This record is completed and can no longer be signed.", error.Message);
	}

	[Fact]
	public async Task BR_SCR_004_signed_email_goes_to_evaluator_cc_employee_with_pdf()
	{
		var id = await CreateAsync(TlA, Agent10);

		await AcknowledgeAsync(Agent10, id);

		var message = Assert.Single(_db.Email.Sent);
		Assert.Equal(["e2@corp.test"], message.To);       // the evaluator
		Assert.Equal(["e10@corp.test"], message.Cc!);     // the employee
		Assert.Equal("Scorecard Acknowledgement | First10 Last10", message.Subject);
		Assert.Contains("Hi First2,", message.HtmlBody);
		Assert.Contains("First10 Last10 has completed the acknowledgement.", message.HtmlBody);
		Assert.Contains("SCORECARD ACKNOWLEDGEMENT", message.HtmlBody); // the layout's heading
		var attachment = Assert.Single(message.Attachments!);
		Assert.Equal(("Last10 First10 - 12032026" + id + ".pdf", "application/pdf"), (attachment.FileName, attachment.ContentType));
		Assert.Equal(FakePdfRenderer.Bytes, attachment.Content);
		Assert.Equal(ScorecardDocumentService.PdfTemplate, _db.Pdf.Rendered.Single().Template);
	}

	[Fact]
	public async Task BR_SCR_004_acknowledgement_email_is_best_effort()
	{
		var id = await CreateAsync(TlA, Agent10);
		_db.Pdf.Fail = new InvalidOperationException("renderer down");

		var result = await AcknowledgeAsync(Agent10, id);

		Assert.True(result.IsSuccess);
		Assert.Equal("Completed", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"));
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM scr.Signatures WHERE ScorecardId = {id} AND Role = 'employee'"));
		Assert.Empty(_db.Email.Sent);
		Assert.Contains(_db.Logs.Entries, e => e.Level == LogLevel.Error && e.Message.Contains($"scorecard {id}"));

		// The sender failing is the same: the signature stays.
		var second = await CreateAsync(TlA, Agent11);
		_db.Pdf.Fail = null;
		_db.Email.Fail = new InvalidOperationException("smtp down");
		Assert.True((await AcknowledgeAsync(Agent11, second)).IsSuccess);
		Assert.Equal("Completed", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {second}"));
	}

	[Fact]
	public async Task BR_SCR_004_a_failed_signed_email_logs_the_type_and_smtp_status_never_the_message()
	{
		var first = await CreateAsync(TlA, Agent10);
		var second = await CreateAsync(TlA, Agent11);

		// SEC L6: an SMTP error text can carry addresses.
		_db.Email.Fail = new InvalidOperationException("5.1.1 <e2@corp.test>: Recipient address rejected");
		Assert.True((await AcknowledgeAsync(Agent10, first)).IsSuccess);
		_db.Email.Fail = new EmailDeliveryException(550, new InvalidOperationException("550 <e2@corp.test> unknown user"));
		Assert.True((await AcknowledgeAsync(Agent11, second)).IsSuccess);

		var errors = _db.Logs.Entries.Where(e => e.Level == LogLevel.Error).ToList();
		Assert.Equal(2, errors.Count);
		Assert.All(errors, e =>
		{
			Assert.Null(e.Exception);                               // no message or stack trace reaches the sink
			Assert.DoesNotContain("@", e.Message);
			Assert.DoesNotContain("rejected", e.Message);
		});
		Assert.Contains(nameof(InvalidOperationException), errors[0].Message);
		Assert.Contains($"scorecard {first}", errors[0].Message);
		Assert.Contains(nameof(EmailDeliveryException), errors[1].Message);
		Assert.Contains("550", errors[1].Message);
	}

	// ---- POST /{id}/email (addendum ruling 2) -------------------------------------------------

	[Fact]
	public async Task BR_SCR_004_email_pending_sends_the_to_sign_email_to_employee_cc_sender()
	{
		var id = await CreateAsync(TlA, Agent10);

		await Docs(Admin, d => d.SendEmailAsync(id));

		var message = Assert.Single(_db.Email.Sent);
		Assert.Equal(["e10@corp.test"], message.To);  // the employee
		Assert.Equal(["e1@corp.test"], message.Cc!);  // the requesting user
		Assert.Equal("Scorecard Acknowledgement | First10 Last10", message.Subject);
		Assert.Contains("Hi First10,", message.HtmlBody);
		Assert.Contains("Please review and acknowledge the scorecard by logging in to CoreTrack using the link below", message.HtmlBody);
		// The link is the configured Email:AppUrl, never a URL written in Application; the product is CoreTrack.
		Assert.Contains("<a href=\"https://coretrack.example.test/cas/coretrack/\">", message.HtmlBody);
		Assert.DoesNotContain("onecoredevit.com/cas/app", message.HtmlBody);
		Assert.DoesNotContain("OPS Portal", message.HtmlBody);
		Assert.Null(message.Attachments);
		Assert.Empty(_db.Pdf.Rendered);
	}

	[Fact]
	public async Task BR_SCR_004_email_pending_leaves_the_link_out_when_no_app_url_is_configured()
	{
		var id = await CreateAsync(TlA, Agent10);
		_db.Links.AppUrl = null;

		await Docs(TlA, d => d.SendEmailAsync(id));

		var body = Assert.Single(_db.Email.Sent).HtmlBody;
		Assert.Contains("Please review and acknowledge the scorecard by logging in to CoreTrack.", body);
		Assert.DoesNotContain("<a href", body[body.IndexOf("Hi First10,", StringComparison.Ordinal)..]);
		Assert.DoesNotContain("link below", body);
	}

	[Fact]
	public async Task BR_SCR_004_email_pending_without_employee_email_is_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		_db.Exec($"UPDATE app.OperationEmployeeView SET CompanyEmail = NULL WHERE EmployeeId = {Agent10}");

		var error = await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.SendEmailAsync(id)));

		Assert.Equal($"Cannot send scorecard acknowledgement: employee (ID {Agent10}) has no company email on record.", error.Message);
		Assert.Empty(_db.Email.Sent);
	}

	[Fact]
	public async Task BR_SCR_004_email_completed_resends_the_signed_email_and_failures_surface()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);
		_db.Email.Sent.Clear();

		await Docs(TlA, d => d.SendEmailAsync(id));

		var message = Assert.Single(_db.Email.Sent);
		Assert.Equal(["e2@corp.test"], message.To);
		Assert.Equal(["e10@corp.test"], message.Cc!);
		Assert.Single(message.Attachments!);

		_db.Email.Fail = new InvalidOperationException("smtp down");
		var error = await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.SendEmailAsync(id)));
		Assert.Equal(ScorecardDocumentService.EmailFailedMessage, error.Message); // failures surface, generically
	}

	[Fact]
	public async Task BR_SCR_004_a_failed_explicit_email_shows_a_generic_message_and_logs_no_server_text()
	{
		var pending = await CreateAsync(TlA, Agent10);
		var signed = await CreateAsync(TlA, Agent11);
		await AcknowledgeAsync(Agent11, signed);
		_db.Email.Sent.Clear();

		// SEC L6 / L3 follow-up: the SMTP server's text can carry addresses; neither the caller nor the logs see it.
		_db.Email.Fail = new EmailDeliveryException(550, new InvalidOperationException("550 5.1.1 <e10@corp.test>: unknown user"));
		var toSign = await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.SendEmailAsync(pending)));
		_db.Email.Fail = new InvalidOperationException("5.7.1 <e2@corp.test>: Relay access denied");
		var resend = await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.SendEmailAsync(signed)));

		Assert.Equal("The email could not be sent. Try again later or contact the administrator.", toSign.Message);
		Assert.Equal(toSign.Message, resend.Message);
		Assert.Null(toSign.InnerException);
		Assert.Null(resend.InnerException);
		var errors = _db.Logs.Entries.Where(e => e.Level == LogLevel.Error).ToList();
		Assert.Equal(2, errors.Count);
		Assert.All(errors, e =>
		{
			Assert.Null(e.Exception);
			Assert.DoesNotContain("@", e.Message);
			Assert.DoesNotContain("unknown user", e.Message);
			Assert.DoesNotContain("Relay", e.Message);
		});
		Assert.Contains(nameof(EmailDeliveryException), errors[0].Message);
		Assert.Contains("550", errors[0].Message);
		Assert.Contains($"scorecard {pending}", errors[0].Message);
		Assert.Contains(nameof(InvalidOperationException), errors[1].Message);
	}

	[Fact]
	public async Task BR_SCR_004_the_no_company_email_refusal_keeps_its_own_message()
	{
		var id = await CreateAsync(TlA, Agent10);
		_db.Exec($"UPDATE app.OperationEmployeeView SET CompanyEmail = NULL WHERE EmployeeId = {Agent10}");

		var error = await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.SendEmailAsync(id)));

		Assert.StartsWith("Cannot send scorecard acknowledgement", error.Message);
		Assert.DoesNotContain(_db.Logs.Entries, e => e.Level == LogLevel.Error);
	}

	[Fact]
	public async Task BR_SCR_004_email_on_a_migrated_pending_row_the_employee_signed_resends_the_signed_pdf()
	{
		var id = await CreateAsync(TlA, Agent10);
		// FR Minor 6: a migrated row, still Pending, that the employee has already signed.
		_db.Exec($"INSERT INTO scr.Signatures (ScorecardId, Role, SignedByEmployeeId, Signature, SignedAt) " +
			$"VALUES ({id}, 'Employee', {Agent10}, '{Png}', '2025-01-01 00:00:00')");

		var result = await Docs(TlA, d => d.SendEmailAsync(id));

		Assert.Equal("The signed scorecard was emailed.", result.Message);
		var message = Assert.Single(_db.Email.Sent);
		Assert.Equal(["e2@corp.test"], message.To);   // the evaluator, not "please acknowledge" to the employee
		Assert.Equal(["e10@corp.test"], message.Cc!);
		Assert.Single(message.Attachments!);
		Assert.Equal("Pending", _db.Text($"SELECT Status FROM scr.Scorecards WHERE ScorecardId = {id}"));
	}

	[Fact]
	public async Task BR_SCR_004_email_recipients_resolved_server_side_from_hris()
	{
		var id = await CreateAsync(TlA, Agent10);
		// The addresses are read from HRIS when the email is sent, never taken from a request.
		_db.Exec($"UPDATE app.OperationEmployeeView SET CompanyEmail = 'moved10@corp.test' WHERE EmployeeId = {Agent10}");
		_db.Exec($"UPDATE app.OperationEmployeeView SET CompanyEmail = 'moved2@corp.test' WHERE EmployeeId = {TlA}");

		await Docs(TlA, d => d.SendEmailAsync(id));
		await AcknowledgeAsync(Agent10, id);

		Assert.Equal(["moved10@corp.test"], _db.Email.Sent[0].To);
		Assert.Equal(["moved2@corp.test"], _db.Email.Sent[0].Cc!);
		Assert.Equal(["moved2@corp.test"], _db.Email.Sent[1].To);
		Assert.Equal(["moved10@corp.test"], _db.Email.Sent[1].Cc!);
		// The request types carry no recipient at all.
		Assert.DoesNotContain(typeof(AcknowledgeScorecardRequest).GetProperties(), p => p.Name.Contains("mail", StringComparison.OrdinalIgnoreCase));
	}

	[Fact]
	public async Task Pdf_is_named_after_the_employee()
	{
		var id = await CreateAsync(TlA, Agent10);

		var pdf = await Docs(TlA, d => d.GetPdfAsync(id));

		Assert.Equal("Last10 First10 - Scorecard.pdf", pdf.FileName);
		Assert.Equal(FakePdfRenderer.Bytes, pdf.Content);
	}

	// ---- lists and dropdowns -----------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_001_table_is_scoped_and_its_filters_run_in_sql()
	{
		var a = await CreateAsync(TlA, Agent10);
		var b = await CreateAsync(TlA, Agent11);
		var c = await CreateAsync(TlB, Agent20);
		await As(Admin, s => s.DeleteAsync(b));

		var mine = await As(TlA, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50 }));
		Assert.Equal([a], mine.Data!.Data.Select(r => r.Id));
		Assert.Equal(1, mine.Data.RecordsTotal);

		var all = await As(Admin, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50, SortColumn = "EmployeeName", SortDirection = "desc" }));
		Assert.Equal([c, a], all.Data!.Data.Select(r => r.Id));
		Assert.Equal(("First10 Last10", "First2 Last2"), (all.Data.Data[1].EmployeeName, all.Data.Data[1].EvaluatorName));

		var search = await As(Admin, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50, Search = "First20" }));
		Assert.Equal([c], search.Data!.Data.Select(r => r.Id));
		Assert.Equal((2, 1), (search.Data.RecordsTotal, search.Data.RecordsFiltered));

		var department = await As(Admin, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50, DepartmentId = Sfr3Department }));
		Assert.Equal([a], department.Data!.Data.Select(r => r.Id));

		var team = await As(Admin, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50, BusinessUnitId = RosterBravo }));
		Assert.Equal([c], team.Data!.Data.Select(r => r.Id));
	}

	[Fact]
	public async Task Mine_lists_only_records_about_me_in_every_status()
	{
		var a = await CreateAsync(TlA, Agent10);
		var b = await CreateAsync(Admin, Agent10);
		await CreateAsync(TlA, Agent11);
		await AcknowledgeAsync(Agent10, a);

		var mine = (await As(Agent10, s => s.GetMineAsync())).Data!;

		Assert.Equal([a, b], mine.Select(r => r.Id).Order());
		Assert.Contains(mine, r => r.Status == RecordStatus.Completed);
		Assert.Empty((await As(TlA, s => s.GetMineAsync())).Data!);
	}

	[Fact]
	public async Task GetSummaryReport_previews_without_saving_and_uses_the_create_scope()
	{
		_db.Staffing(Agent10, "2026-11-03", "ABSENT");

		var preview = (await As(TlA, s => s.GetSummaryReportAsync(
			new ScorecardSummaryReportRequest { EmployeeId = Agent10, PeriodStartDate = Start, PeriodEndDate = End }))).Data!;

		Assert.Equal(1, preview.AbsenceCount);
		Assert.True(preview.ShowSfr3Metrics);
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM scr.Scorecards"));
		await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.GetSummaryReportAsync(
			new ScorecardSummaryReportRequest { EmployeeId = Agent10, PeriodStartDate = Start, PeriodEndDate = End })));
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.GetSummaryReportAsync(
			new ScorecardSummaryReportRequest { EmployeeId = TlA, PeriodStartDate = Start, PeriodEndDate = End })));
	}

	[Fact]
	public async Task Dropdowns_offer_only_reachable_employees_never_the_caller()
	{
		await using var request = _db.Request(TlA);
		var pickers = request.ServiceProvider.GetRequiredService<IRosterPickerService>();
		var policy = ScopePolicies.EmployeeRecord; // == ScorecardReader.Policy (internal reader; pinned in CoachingServiceTests)

		var departments = (await pickers.GetDepartmentsAsync(policy)).Data!;
		var units = (await pickers.GetBusinessUnitsAsync(policy, Sfr3Department)).Data!;
		var employees = (await pickers.GetEmployeesAsync(policy, Sfr3Department, RosterAlpha)).Data!;

		Assert.Equal([new DropDownDto(Sfr3Department, "Department19")], departments);
		Assert.Equal([new DropDownDto(RosterAlpha, "RosterAlpha")], units);
		Assert.Equal([Agent10, Agent11], employees.Select(e => e.Id));   // TlA (the caller) excluded
		Assert.Equal("Last10, First10", employees[0].Name);              // the roster's EmployeeName
		Assert.Empty((await pickers.GetEmployeesAsync(policy, OtherDepartment, RosterBravo)).Data!);
	}

	[Fact]
	public async Task Dropdowns_for_admin_list_every_roster_department()
	{
		await using var request = _db.Request(Admin);
		var pickers = request.ServiceProvider.GetRequiredService<IRosterPickerService>();
		var policy = ScopePolicies.EmployeeRecord; // == ScorecardReader.Policy (internal reader; pinned in CoachingServiceTests)

		var departments = (await pickers.GetDepartmentsAsync(policy)).Data!;
		var employees = (await pickers.GetEmployeesAsync(policy, OtherDepartment, RosterBravo)).Data!;

		Assert.Equal([Sfr3Department, OtherDepartment], departments.Select(d => d.Id)); // by name: "Department19" < "Department7"
		Assert.Equal([Agent20], employees.Select(e => e.Id)); // everyone rostered on RosterBravo (the harness rosters only the team members)
	}

	[Fact]
	public async Task Scorecard_dashboard_business_unit_filter_uses_the_roster_team()
	{
		// ISS-001 / ADR 0011 section 6: Business Unit = the Team Roster team (500 holds Agent10), not the HRIS team (100).
		var a = await CreateAsync(TlA, Agent10);
		await CreateAsync(TlB, Agent20);

		var byRoster = (await As(Admin, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50, BusinessUnitId = RosterAlpha }))).Data!;
		Assert.Equal([a], byRoster.Data.Select(r => r.Id));
		Assert.Empty((await As(Admin, s => s.GetTableAsync(new ScorecardTableRequest { Length = 50, BusinessUnitId = AlphaTeam }))).Data!.Data);
	}

	[Fact]
	public async Task Scorecard_detail_business_unit_is_the_roster_team_name()
	{
		var id = await CreateAsync(TlA, Agent10);

		var detail = await DetailAsync(Admin, id);

		Assert.Equal("RosterAlpha", detail.BusinessUnit); // not the HRIS team name "Team100"
	}

	[Fact]
	public async Task Business_unit_is_the_latest_active_roster_row()
	{
		// The production unique index allows one active row per employee; this is the guard when data says otherwise.
		var id = await CreateAsync(TlA, Agent10);

		_db.Roster(Agent10, RosterBravo, TlB); // a second active row, same CreatedAt, higher EmployeeRosterId
		Assert.Equal("RosterBravo", (await DetailAsync(Admin, id)).BusinessUnit);

		_db.Exec("UPDATE app.EmployeeRosters SET UpdatedAt = '2026-06-01 00:00:00' WHERE TeamId = 500 AND EmployeeId = 10"); // newer UpdatedAt ?? CreatedAt wins first
		Assert.Equal("RosterAlpha", (await DetailAsync(Admin, id)).BusinessUnit);

		_db.Exec("UPDATE app.RosterTeams SET IsActive = 0 WHERE TeamId = 500"); // an inactive team does not count
		Assert.Equal("RosterBravo", (await DetailAsync(Admin, id)).BusinessUnit);
	}

	[Fact]
	public async Task Business_unit_is_null_when_the_subject_has_no_active_roster_row()
	{
		var id = await CreateAsync(TlA, Agent10);
		_db.Exec("UPDATE app.EmployeeRosters SET IsActive = 0 WHERE EmployeeId = 10");

		Assert.Null((await DetailAsync(Admin, id)).BusinessUnit); // ADR 0011 section 6: no fallback to the HRIS team
	}
}
