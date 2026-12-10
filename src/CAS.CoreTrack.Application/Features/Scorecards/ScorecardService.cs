using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using Mapster;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// scr.Scorecards (Plan 02). Access is <see cref="IRecordScope"/> under <see cref="ScopePolicies.EmployeeRecord"/>
/// on every call (ADR 0006); signatures go through <see cref="IRecordLifecycle"/>; the Summary Report is
/// copied onto the record at submit and on each edit until the employee signs (BR-SCR-005).
/// </summary>
public sealed class ScorecardService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable,
	IRecordScope scope,
	IRecordLifecycle lifecycle,
	IEmployeeDirectory directory,
	ISummaryReportBuilder summaryReport,
	IPdfRenderer pdfRenderer,
	IEmailSender emailSender,
	IEmailTemplate emailTemplate,
	IEmailLinks emailLinks,
	IDateTimeProvider clock,
	IRichTextSanitizer sanitizer,
	ILogger<ScorecardService> logger) : IScorecardService
{
	private static readonly ScopePolicy Policy = ScorecardReader.Policy;

	/// <summary>
	/// Server-owned, named against <see cref="ScorecardListItemDto"/> (the table is built from the
	/// projection). The two names are correlated subqueries; the relational tests prove they sort and
	/// search in SQL.
	/// </summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "EvaluationDate",
		SortableColumns = ["EvaluationDate", "PeriodStartDate", "PeriodEndDate", "EmployeeName", "EvaluatorName",
			"DepartmentName", "Status", "CreatedAt"],
		SearchableColumns = ["EmployeeName", "EvaluatorName", "DepartmentName", "Status"]
	};

	private readonly ScorecardReader _reader = new(unitOfWork, executor);

	// The signed email after acknowledgement; internal, so it is reachable only from here and the document service.
	private readonly ScorecardMail _mail = new(unitOfWork, executor, directory, pdfRenderer, emailSender, emailTemplate, emailLinks);

	private IGenericRepository<Scorecard> Repository => unitOfWork.Repository<Scorecard>();

	public async Task<ApiResponse<DataTableResponse<ScorecardListItemDto>>> GetTableAsync(
		ScorecardTableRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);
		var result = await dataTable.BuildProjectedAsync(_reader.ListItems(scoped), request, TableOptions, ct);

		return ApiResponses.Ok(result);
	}

	public async Task<ApiResponse<ScorecardDashboardSummaryDto>> GetDashboardSummaryAsync(
		ScorecardDashboardSummaryRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);

		var summary = new ScorecardDashboardSummaryDto
		{
			Records = await executor.CountAsync(scoped, ct),
			Completed = await executor.CountAsync(scoped.Where(s => s.Status == RecordStatus.Completed), ct),
			Pending = await executor.CountAsync(scoped.Where(s => s.Status == RecordStatus.Pending), ct),
			Sfr3Employees = await executor.CountAsync(
				scoped.Where(s => s.HasSfr3MetricsCard || s.HasSfr3AggregateCard).Select(s => s.EmployeeId).Distinct(), ct)
		};

		return ApiResponses.Ok(summary);
	}

	/// <summary>
	/// The dashboard's rows: the old dashboard's filters (ScorecardRecordRepository.cs:69-77; the employee's
	/// CURRENT HRIS department and current active roster team (Business Unit, ADR 0011), then scope. Shared by the table and the tiles so they always agree.
	/// </summary>
	private async Task<IQueryable<Scorecard>> DashboardRowsAsync(int? departmentId, int? teamId, CancellationToken ct)
	{
		var scorecards = _reader.Available();

		var employees = _reader.Employees();
		if (departmentId is { } department)
			scorecards = scorecards.Where(s => employees.Any(e => e.EmployeeId == s.EmployeeId && e.DepartmentId == department));
		if (teamId is { } team)
		{
			// ISS-001 / ADR 0011 section 6: the Business Unit is the Team Roster team (the department above stays HRIS).
			var rosterMembers = Shared.Roster.RosterTeamNames.MemberIds(unitOfWork, team);
			scorecards = scorecards.Where(s => rosterMembers.Contains(s.EmployeeId));
		}

		// ADR 0006: scope before paging, so the counts never include hidden rows.
		return await scope.ApplyAsync(scorecards, Policy, s => s.EmployeeId, ct);
	}

	public async Task<ApiResponse<List<ScorecardListItemDto>>> GetMineAsync(CancellationToken ct = default)
	{
		// BR-ACC-007 / My records: about me, every status. A login with no employee has none.
		if (await directory.CurrentEmployeeIdAsync(ct) is not { } me)
			return ApiResponses.Ok(new List<ScorecardListItemDto>());

		var scoped = await scope.ApplyAsync(_reader.Available().Where(s => s.EmployeeId == me), Policy, s => s.EmployeeId, ct);
		var data = await executor.ToListAsync(
			_reader.ListItems(scoped.OrderByDescending(s => s.EvaluationDate).ThenByDescending(s => s.ScorecardId)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<ScorecardDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(Policy, ScorecardReader.Ref(id), header, ct);

		return ApiResponses.Ok(await _reader.DetailAsync(header, ct));
	}

	public async Task<ApiResponse<ScorecardSummaryReportDto>> GetSummaryReportAsync(
		ScorecardSummaryReportRequest request, CancellationToken ct = default)
	{
		// The preview is for a scorecard the caller could create (BR-ACC-004, BR-ACC-005).
		await scope.EnsureCanCreateAboutAsync(Policy, request.EmployeeId, ct);

		// FR I4: the department create would store, so the preview shows the cards the record will get.
		var placement = await _reader.PlacementAsync(request.EmployeeId, ct);
		var report = await summaryReport.BuildAsync(
			request.EmployeeId, placement?.DepartmentId, request.PeriodStartDate!.Value, request.PeriodEndDate!.Value, ct);

		return ApiResponses.Ok(ScorecardReader.FromBuilt(report));
	}

	public async Task<ApiResponse<ScorecardDetailDto>> CreateAsync(CreateScorecardRequest request, CancellationToken ct = default)
	{
		// BR-ACC-004 / BR-ACC-005: before any lookup of the employee, so a hidden id reveals nothing.
		await scope.EnsureCanCreateAboutAsync(Policy, request.EmployeeId, ct);

		// The evaluator is the signed-in employee (BR-SIG-001), never a request value.
		var evaluatorId = await directory.CurrentEmployeeIdAsync(ct)
			?? throw new ConflictException("Only an employee can submit a scorecard; this login is not linked to an employee.");

		// BR-SIG-008: position and department are copied from HRIS at submit (old ScorecardRecordRepository.cs:17-34).
		// The request's DepartmentId only drove the picker; the stored one is the employee's own. FR I4: resolved
		// once; the snapshot below decides the SFR3 cards from this same stored value.
		var placement = await _reader.PlacementAsync(request.EmployeeId, ct);

		var comments = CleanSupervisorComments(request.SupervisorComments);

		var scorecard = new Scorecard
		{
			EmployeeId = request.EmployeeId,
			EmployeePosition = placement?.Position,
			DepartmentId = placement?.DepartmentId,
			DepartmentName = placement?.DepartmentName,
			EvaluatorId = evaluatorId,
			EvaluationDate = request.EvaluationDate!.Value,
			PeriodStartDate = request.PeriodStartDate!.Value,
			PeriodEndDate = request.PeriodEndDate!.Value,
			SupervisorComments = comments,
			Status = RecordStatus.Pending,
			IsDeleted = false
		};

		// BR-SIG-001: the supervisor signs at submit; the lifecycle checks who may sign and stamps SignedAt.
		await lifecycle.AddSignatureAsync(Policy, ScorecardReader.Ref(0), ScorecardSignedRecord.Of(scorecard),
			ScorecardSigning.Supervisor, ScorecardSigning.Roles, request.SupervisorSignature!, ct);

		// BR-SCR-005: the Summary Report is copied onto the record at submit.
		await WriteSnapshotAsync(scorecard, ct);

		await Repository.AddAsync(scorecard, ct);
		await unitOfWork.SaveChangesAsync(ct);

		// The DTO carries HRIS names and the stored snapshot: re-read it.
		return ApiResponses.Ok(await DetailAsync(scorecard.ScorecardId, ct), "Scorecard submitted successfully!");
	}

	public async Task<ApiResponse<ScorecardDetailDto>> UpdateAsync(int id, UpdateScorecardRequest request, CancellationToken ct = default)
	{
		var scorecard = await LoadTrackedAsync(id, ct, s => s.Signatures, s => s.AttendanceRecords, s => s.ScoreRecords);

		// BR-SIG-002: Admin/OM/BPM any, DL/STL/TL their own, only until the employee signs (409 after).
		await scope.EnsureCanEditAsync(Policy, ScorecardReader.Ref(id), ScorecardSignedRecord.Of(scorecard), ct);

		// BR-SCR-007: after the scope and signed checks, so a 404 or 409 wins over a 400.
		var comments = CleanSupervisorComments(request.SupervisorComments);

		// Not null past the scope check (a null record is its 404).
		scorecard!.EvaluationDate = request.EvaluationDate!.Value;
		scorecard.PeriodStartDate = request.PeriodStartDate!.Value;
		scorecard.PeriodEndDate = request.PeriodEndDate!.Value;
		scorecard.SupervisorComments = comments;

		// BR-SCR-005: refreshed on each edit while unsigned (the edit check above guarantees unsigned).
		// The snapshot rows are derived data with no IsDeleted: they are replaced, not soft-deleted.
		foreach (var row in scorecard.AttendanceRecords.ToList())
			unitOfWork.Repository<ScorecardAttendanceRecord>().Remove(row);
		foreach (var row in scorecard.ScoreRecords.ToList())
			unitOfWork.Repository<ScorecardScoreRecord>().Remove(row);
		await WriteSnapshotAsync(scorecard, ct);

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(id, ct), "Scorecard updated successfully.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var scorecard = await LoadTrackedAsync(id, ct, s => s.Signatures);

		// BR-SIG-002: Admin/OM/BPM any, even signed; DL/STL/TL their own, unsigned only.
		await scope.EnsureCanDeleteAsync(Policy, ScorecardReader.Ref(id), ScorecardSignedRecord.Of(scorecard), ct);

		// BR-SIG-007 / ADR 0002: kept as history, no longer available.
		scorecard!.IsDeleted = true; // not null past the scope check
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Scorecard has been successfully deleted.");
	}

	public async Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeScorecardRequest request, CancellationToken ct = default)
	{
		var scorecard = await LoadTrackedAsync(id, ct, s => s.Signatures);
		var record = ScorecardSignedRecord.Of(scorecard);

		// BR-SCR-004 / BR-SIG-001: only the subject signs as the employee (scope: 404 hidden, 409 not the
		// subject); a Completed record is locked and a second employee signature is refused (BR-SIG-006).
		await lifecycle.AddSignatureAsync(Policy, ScorecardReader.Ref(id), record,
			ScorecardSigning.Employee, ScorecardSigning.Roles, request.Signature!, ct);

		// BR-SIG-001 / BR-SIG-008 (SEC M4): the employee signs the scorecard they read. After the checks above (a hidden
		// record stays 404, a completed one keeps its own 409); the signature just added is never saved.
		RecordVersion.EnsureUnchanged(scorecard!, request.Version);

		scorecard!.AgentComments = request.AgentComments;
		// BR-SIG-005: Completed in the same unit of work as the signature. BR-SCR-005: the snapshot rows
		// are left as they are, frozen from here on (edit now answers 409).
		lifecycle.Complete(record!, ScorecardSigning.Completion);
		await unitOfWork.SaveChangesAsync(ct);

		// BR-SCR-004: the signed PDF email is best-effort AFTER the commit; a failure is logged and never
		// undoes or masks the saved signature (old ScorecardService.cs:208-218).
		try
		{
			// CancellationToken.None: the signature is committed; a client that disconnects now must not
			// cancel the email the evaluator is owed. The record was just loaded through the scope; it is null
			// only when a delete committed after this acknowledgement, and then there is nothing to send.
			if (await _reader.HeaderAsync(id, CancellationToken.None) is { } header)
				await _mail.SendSignedAsync(await _reader.DetailAsync(header, CancellationToken.None), CancellationToken.None);
		}
		catch (Exception ex)
		{
			// SEC L6: the type and the SMTP status only. The exception itself is not logged: a mail server's
			// text (and so the message and stack) can carry email addresses.
			logger.LogError(
				"The signed-scorecard PDF or email failed for scorecard {ScorecardId} ({ExceptionType}, SMTP status {SmtpStatusCode}); the acknowledgement is saved.",
				id, ex.GetType().Name, (ex as EmailDeliveryException)?.SmtpStatusCode);
		}

		return ApiResponses.Ok("Scorecard acknowledged.");
	}

	// ---- helpers ------------------------------------------------------------------------------

	/// <summary>
	/// BR-SCR-007: the stored Supervisor Comments. Order (rulings R7-R9): PreCheck the raw value (size, depth, grammar),
	/// sanitise (an <see cref="ArgumentException"/> is the guard refusing it, so the TooLarge message), then the limits.
	/// </summary>
	private string CleanSupervisorComments(string? raw)
	{
		var limits = ScorecardRules.SupervisorCommentLimits;
		var messages = ScorecardRules.SupervisorCommentMessages;

		if (RichText.PreCheck(raw, limits, messages) is { } refused) throw Refused(refused);

		RichTextContent content;
		try
		{
			content = sanitizer.Sanitize(raw);
		}
		catch (ArgumentException)
		{
			throw Refused(messages.TooLarge);
		}

		if (RichText.Check(content, limits, messages) is { } message) throw Refused(message);

		return content.Html;
	}

	private static ValidationException Refused(string message) =>
		new(new Dictionary<string, string[]> { ["SupervisorComments"] = [message] });

	/// <summary>Tracked with the given children; null when missing or deleted (ADR 0002), passed straight to the scope.</summary>
	private Task<Scorecard?> LoadTrackedAsync(int id, CancellationToken ct,
		params System.Linq.Expressions.Expression<Func<Scorecard, object>>[] includes) =>
		Repository.GetTrackedAsync(s => s.ScorecardId == id && !s.IsDeleted, ct, includes);

	/// <summary>
	/// BR-SCR-005: builds the Summary Report and adds its rows to the (tracked or new) scorecard. FR I4: the
	/// SFR3 cards follow the record's STORED department (set at create, never changed by an edit), so the
	/// cards and the department on the record never disagree.
	/// </summary>
	private async Task WriteSnapshotAsync(Scorecard scorecard, CancellationToken ct)
	{
		var report = await summaryReport.BuildAsync(
			scorecard.EmployeeId, scorecard.DepartmentId, scorecard.PeriodStartDate, scorecard.PeriodEndDate, ct);
		var now = clock.Now; // D6: never the column default

		foreach (var row in report.Attendance)
		{
			var record = row.Adapt<ScorecardAttendanceRecord>();
			record.CreatedAt = now;
			scorecard.AttendanceRecords.Add(record);
		}

		foreach (var row in report.Scores)
		{
			var record = row.Adapt<ScorecardScoreRecord>();
			record.CreatedAt = now;
			scorecard.ScoreRecords.Add(record);
		}

		// BR-SCR-003 / BR-SCR-005: the card decision is frozen with the rows; reads never consult the setting.
		scorecard.HasSfr3MetricsCard = report.Cards.ShowMetrics;
		scorecard.HasSfr3AggregateCard = report.Cards.ShowAggregates;
		scorecard.SnapshotAt = now;
	}

	private async Task<ScorecardDetailDto> DetailAsync(int id, CancellationToken ct) =>
		await _reader.DetailAsync((await _reader.HeaderAsync(id, ct))!, ct);
}
