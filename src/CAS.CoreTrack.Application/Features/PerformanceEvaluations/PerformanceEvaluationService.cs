using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Mapster;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// pev.Evaluations (Plan 03), in the shape of ScorecardService. Access is <see cref="IRecordScope"/> under
/// <see cref="ScopePolicies.PerformanceEvaluation"/> on every call (ADR 0006; HR sees SFR3 evaluations only,
/// read-only, BR-PEV-011); signatures go through <see cref="IRecordLifecycle"/>; the score, weights and band label
/// are saved with the evaluation (BR-PEV-008); the Summary Report is copied on at submit and each edit until the
/// employee signs (BR-PEV-010).
/// </summary>
public sealed class PerformanceEvaluationService(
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
	ICurrentUser currentUser,
	IEnumerable<IEvaluationCompletedHandler> completedHandlers,
	ILogger<PerformanceEvaluationService> logger) : IPerformanceEvaluationService
{
	private static readonly ScopePolicy Policy = EvaluationReader.Policy;

	/// <summary>The controller's Create permission; <see cref="GetTemplateAsync"/> asks for it on the employee branch.</summary>
	private const string CreatePermission = "performanceevaluation.create";

	/// <summary>Server-owned, named against <see cref="EvaluationListItemDto"/>; searchable = string columns only.</summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "EvaluationDate",
		SortableColumns = ["EvaluationDate", "PeriodStartDate", "PeriodEndDate", "EmployeeName", "EvaluatorName",
			"DepartmentName", "OverallScore", "RatingLabel", "Status", "CreatedAt"],
		SearchableColumns = ["EmployeeName", "EvaluatorName", "DepartmentName", "RatingLabel", "Status"]
	};

	private readonly EvaluationReader _reader = new(unitOfWork, executor);
	private readonly EvaluationTemplateReader _templates = new(unitOfWork, executor);

	private IGenericRepository<Evaluation> Repository => unitOfWork.Repository<Evaluation>();

	public async Task<ApiResponse<DataTableResponse<EvaluationListItemDto>>> GetTableAsync(
		EvaluationTableRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);
		return ApiResponses.Ok(await dataTable.BuildProjectedAsync(_reader.ListItems(scoped), request, TableOptions, ct));
	}

	public async Task<ApiResponse<EvaluationDashboardSummaryDto>> GetDashboardSummaryAsync(
		EvaluationDashboardSummaryRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);

		return ApiResponses.Ok(new EvaluationDashboardSummaryDto
		{
			Records = await executor.CountAsync(scoped, ct),
			Completed = await executor.CountAsync(scoped.Where(e => e.Status == RecordStatus.Completed), ct),
			Pending = await executor.CountAsync(scoped.Where(e => e.Status == RecordStatus.Pending), ct),
			Sfr3Employees = await executor.CountAsync(
				scoped.Where(e => e.HasSfr3MetricsCard || e.HasSfr3AggregateCard).Select(e => e.EmployeeId).Distinct(), ct)
		});
	}

	/// <summary>
	/// The dashboard's rows: the old filters on the employee's CURRENT HRIS department and current active roster team (Business Unit, ADR 0011), then scope. The
	/// scope names the STORED department, so HR's list holds SFR3 evaluations only (BR-PEV-011).
	/// </summary>
	private async Task<IQueryable<Evaluation>> DashboardRowsAsync(int? departmentId, int? teamId, CancellationToken ct)
	{
		var evaluations = _reader.Available();

		var employees = _reader.Employees();
		if (departmentId is { } department)
			evaluations = evaluations.Where(e => employees.Any(x => x.EmployeeId == e.EmployeeId && x.DepartmentId == department));
		if (teamId is { } team)
		{
			// ISS-001 / ADR 0011 section 6: the Business Unit is the Team Roster team (the department above stays HRIS).
			var rosterMembers = Shared.Roster.RosterTeamNames.MemberIds(unitOfWork, team);
			evaluations = evaluations.Where(e => rosterMembers.Contains(e.EmployeeId));
		}

		// ADR 0006: scope before paging, so the counts never include hidden rows.
		return await scope.ApplyAsync(evaluations, Policy, e => e.EmployeeId, e => e.DepartmentId, ct);
	}

	public async Task<ApiResponse<List<EvaluationListItemDto>>> GetMineAsync(CancellationToken ct = default)
	{
		// BR-ACC-007 / My records: about me, every status. A login with no employee has none.
		if (await directory.CurrentEmployeeIdAsync(ct) is not { } me)
			return ApiResponses.Ok(new List<EvaluationListItemDto>());

		var scoped = await scope.ApplyAsync(_reader.Available().Where(e => e.EmployeeId == me), Policy,
			e => e.EmployeeId, e => e.DepartmentId, ct);
		var data = await executor.ToListAsync(
			_reader.ListItems(scoped.OrderByDescending(e => e.EvaluationDate).ThenByDescending(e => e.EvaluationId)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<EvaluationDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var header = await _reader.HeaderAsync(id, ct);
		// BR-PEV-011: HR opening a non-SFR3 evaluation gets exactly the missing-record 404.
		await scope.EnsureCanViewAsync(Policy, EvaluationReader.Ref(id), header, ct);

		return ApiResponses.Ok(await _reader.DetailAsync(header, ct));
	}

	public async Task<ApiResponse<EvaluationTemplateDto>> GetTemplateAsync(int? departmentId, int? employeeId = null, CancellationToken ct = default)
	{
		if (employeeId is { } employee)
		{
			// SEC L1: the endpoint needs only .view (the department-only form), but the employee's placement, and
			// through the template their SFR3 membership, is for someone about to create: 403 without create, before
			// any scope check, so a view-only caller (HR) cannot probe employees one id at a time.
			if (!await currentUser.HasPermissionAsync(CreatePermission, ct))
				throw new ForbiddenException($"Missing permission '{CreatePermission}'.");

			// The placement is personal data: the create scope first, before any lookup (BR-ACC-004 / BR-ACC-005).
			await scope.EnsureCanCreateAboutAsync(Policy, employee, ct);

			// FR I4: the SAME placement lookup CreateAsync uses, so this is the form create scores against; it wins
			// over the picker's department (an employee HRIS lists under several departments has one placement).
			departmentId = (await _reader.PlacementAsync(employee, ct))?.DepartmentId;
		}

		// BR-PEV-009: the mapped active template, else the default.
		var form = await _templates.ForDepartmentAsync(departmentId, ct);
		return ApiResponses.Ok(EvaluationTemplateReader.ToDto(form, await _templates.BandsAsync(form.TemplateId, ct), departmentId));
	}

	public async Task<ApiResponse<ScorecardSummaryReportDto>> GetSummaryReportAsync(
		EvaluationSummaryReportRequest request, CancellationToken ct = default)
	{
		// The preview is for an evaluation the caller could create (BR-ACC-004, BR-ACC-005, BR-PEV-011).
		await scope.EnsureCanCreateAboutAsync(Policy, request.EmployeeId, ct);

		// FR I4: the department create would store, so the preview shows the cards the evaluation will get.
		var placement = await _reader.PlacementAsync(request.EmployeeId, ct);
		var report = await summaryReport.BuildAsync(
			request.EmployeeId, placement?.DepartmentId, request.PeriodStartDate!.Value, request.PeriodEndDate!.Value, ct);

		return ApiResponses.Ok(ScorecardReader.FromBuilt(report));
	}

	public async Task<ApiResponse<EvaluationDetailDto>> CreateAsync(CreateEvaluationRequest request, CancellationToken ct = default)
	{
		// BR-ACC-004 / BR-ACC-005 / BR-PEV-011: before any lookup of the employee, so a hidden id reveals nothing.
		await scope.EnsureCanCreateAboutAsync(Policy, request.EmployeeId, ct);

		// The evaluator is the signed-in employee (BR-SIG-001), never a request value.
		var evaluatorId = await directory.CurrentEmployeeIdAsync(ct)
			?? throw new ConflictException("Only an employee can submit a performance evaluation; this login is not linked to an employee.");

		// BR-SIG-008 / FR I4: position and department copied from HRIS once; the template (BR-PEV-009) and the SFR3
		// cards (BR-PEV-010) are both decided from this same stored department.
		var placement = await _reader.PlacementAsync(request.EmployeeId, ct);
		var form = await _templates.ForDepartmentAsync(placement?.DepartmentId, ct);
		var now = clock.Now;

		// BR-PEV-001 / BR-PEV-008 (S3): every criterion scored once, weights copied, overall rounded once, band picked.
		var (responses, overall) = EvaluationScoreSheet.Score(form, request.Responses!, now);
		var band = EvaluationScoreSheet.Band(overall, await _templates.BandsAsync(form.TemplateId, ct));

		// BR-PEV-006: the Developmental Action Plan.
		var plan = CleanActionPlan(request.Strengths, request.AreasForImprovement, request.AdditionalRemarks);

		var evaluation = new Evaluation
		{
			TemplateId = form.TemplateId,
			EmployeeId = request.EmployeeId,
			EmployeePosition = placement?.Position,
			DepartmentId = placement?.DepartmentId,
			DepartmentName = placement?.DepartmentName,
			EvaluatorId = evaluatorId,
			EvaluationDate = request.EvaluationDate!.Value,
			PeriodStartDate = request.PeriodStartDate!.Value,
			PeriodEndDate = request.PeriodEndDate!.Value,
			OverallScore = overall,
			RatingId = band.RatingId,
			RatingLabel = band.Label, // BR-PEV-008: the label snapshot
			Strengths = plan.Strengths,
			AreasForImprovement = plan.Areas,
			AdditionalRemarks = plan.Remarks,
			Status = RecordStatus.Pending,
			IsDeleted = false,
			Responses = responses
		};

		// BR-SIG-001: the supervisor signs at submit; the lifecycle checks who may sign and stamps SignedAt (D6).
		await lifecycle.AddSignatureAsync(Policy, EvaluationReader.Ref(0), EvaluationSignedRecord.Of(evaluation),
			EvaluationSigning.Supervisor, EvaluationSigning.Roles, request.SupervisorSignature!, ct);

		// BR-PEV-010: the Summary Report is copied onto the evaluation at submit.
		await WriteSnapshotAsync(evaluation, now, ct);

		await Repository.AddAsync(evaluation, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(evaluation.EvaluationId, ct), "Performance evaluation submitted successfully!");
	}

	public async Task<ApiResponse<EvaluationDetailDto>> UpdateAsync(int id, UpdateEvaluationRequest request, CancellationToken ct = default)
	{
		var evaluation = await LoadTrackedAsync(id, ct,
			e => e.Signatures, e => e.Responses, e => e.AttendanceRecords, e => e.ScoreRecords);

		// BR-SIG-002: Admin/OM/BPM any, DL/STL/TL their own, only until the employee signs (409 after);
		// BR-PEV-011: seen only through HR, 409 "Your access is view-only.".
		await scope.EnsureCanEditAsync(Policy, EvaluationReader.Ref(id), EvaluationSignedRecord.Of(evaluation), ct);

		// After the scope and signed checks, so a 404 or 409 wins over a 400.
		var now = clock.Now;
		// BR-PEV-008: re-scored on the SAVED rows and weights; the live template is never read.
		var overall = EvaluationScoreSheet.Rescore(evaluation!.Responses, request.Responses!, now);
		var plan = CleanActionPlan(request.Strengths, request.AreasForImprovement, request.AdditionalRemarks);

		// BR-PEV-008: an unchanged overall keeps its saved band and label, so a later band edit never relabels an
		// evaluation; a changed overall is banded on the template's current bands, as a new evaluation would be.
		if (evaluation.OverallScore != overall || evaluation.RatingId is null)
		{
			var band = EvaluationScoreSheet.Band(overall, await _templates.BandsAsync(evaluation.TemplateId, ct));
			evaluation.OverallScore = overall;
			evaluation.RatingId = band.RatingId;
			evaluation.RatingLabel = band.Label;
		}

		evaluation.EvaluationDate = request.EvaluationDate!.Value;
		evaluation.PeriodStartDate = request.PeriodStartDate!.Value;
		evaluation.PeriodEndDate = request.PeriodEndDate!.Value;
		evaluation.Strengths = plan.Strengths;
		evaluation.AreasForImprovement = plan.Areas;
		evaluation.AdditionalRemarks = plan.Remarks;

		// BR-PEV-010: refreshed on each edit while unsigned (the edit check above guarantees unsigned). The
		// snapshot rows are derived data with no IsDeleted: they are replaced, not soft-deleted.
		foreach (var row in evaluation.AttendanceRecords.ToList())
			unitOfWork.Repository<EvaluationAttendanceRecord>().Remove(row);
		foreach (var row in evaluation.ScoreRecords.ToList())
			unitOfWork.Repository<EvaluationScoreRecord>().Remove(row);
		await WriteSnapshotAsync(evaluation, now, ct);

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(id, ct), "Performance evaluation updated successfully.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var evaluation = await LoadTrackedAsync(id, ct, e => e.Signatures);

		// BR-SIG-002: Admin/OM/BPM any, even signed; DL/STL/TL their own, unsigned only. BR-PEV-011: HR 409.
		await scope.EnsureCanDeleteAsync(Policy, EvaluationReader.Ref(id), EvaluationSignedRecord.Of(evaluation), ct);

		// BR-SIG-007 / ADR 0002: kept as history, no longer available.
		evaluation!.IsDeleted = true;
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Performance evaluation has been successfully deleted.");
	}

	public async Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeEvaluationRequest request, CancellationToken ct = default)
	{
		var evaluation = await LoadTrackedAsync(id, ct, e => e.Signatures);
		var record = EvaluationSignedRecord.Of(evaluation);

		// BR-PEV-005 / BR-SIG-001: only the subject signs as the employee (404 hidden, 409 not the subject); a
		// Completed evaluation is locked and a second employee signature is refused (BR-SIG-006).
		var signature = await lifecycle.AddSignatureAsync(Policy, EvaluationReader.Ref(id), record,
			EvaluationSigning.Employee, EvaluationSigning.Roles, request.Signature!, ct);

		// BR-SIG-001 / BR-SIG-008 (SEC M4): the employee signs the evaluation they read. After the checks above (a hidden
		// record stays 404, a completed one keeps its own 409); the signature just added is never saved.
		RecordVersion.EnsureUnchanged(evaluation!, request.Version);

		// BR-SIG-005: Completed in the same unit of work as the signature (Status is a concurrency token: a race is
		// 409). BR-PEV-010: the snapshot rows are left as they are, frozen from here on.
		lifecycle.Complete(record!, EvaluationSigning.Completion);
		await unitOfWork.SaveChangesAsync(ct);

		// Everything below runs AFTER the commit, best-effort, and never undoes or masks the signature (S6).
		// CancellationToken.None inside: a client that disconnects now must not cancel what the others are owed.
		await NotifyCompletedAsync(new EvaluationCompleted(evaluation!.EvaluationId, evaluation.EmployeeId,
			evaluation.EvaluatorId, evaluation.DepartmentId, signature.SignedAt));
		await SendSignedEmailAsync(id);

		return ApiResponses.Ok("Performance evaluation acknowledged.");
	}

	// ---- helpers ------------------------------------------------------------------------------

	/// <summary>Plan 12's hook (S6): every registered handler, each on its own; failures logged by type only.</summary>
	private async Task NotifyCompletedAsync(EvaluationCompleted completed)
	{
		foreach (var handler in completedHandlers)
		{
			try
			{
				await handler.HandleAsync(completed, CancellationToken.None);
			}
			catch (Exception ex)
			{
				// SEC L6: the type only; a handler's text (SMTP, queue) can carry addresses.
				logger.LogError(
					"An evaluation-completed handler ({Handler}) failed for evaluation {EvaluationId} ({ExceptionType}); the acknowledgement is saved.",
					handler.GetType().Name, completed.EvaluationId, ex.GetType().Name);
			}
		}
	}

	/// <summary>BR-PEV-007: the signed PDF To the evaluator, Cc the employee; best-effort (old PerformanceEvaluationService.cs:284).</summary>
	private async Task SendSignedEmailAsync(int id)
	{
		try
		{
			// Null only when a delete committed after this acknowledgement: then there is nothing to send.
			if (await _reader.HeaderAsync(id, CancellationToken.None) is { } header)
			{
				var mail = new EvaluationMail(_reader, directory, pdfRenderer, emailSender, emailTemplate, emailLinks);
				await mail.SendSignedAsync(await _reader.DetailAsync(header, CancellationToken.None), CancellationToken.None);
			}
		}
		catch (Exception ex)
		{
			// SEC L6: the type and the SMTP status only, never the exception (its text can carry addresses).
			logger.LogError(
				"The signed performance evaluation PDF or email failed for evaluation {EvaluationId} ({ExceptionType}, SMTP status {SmtpStatusCode}); the acknowledgement is saved.",
				id, ex.GetType().Name, (ex as EmailDeliveryException)?.SmtpStatusCode);
		}
	}

	private sealed record ActionPlan(string Strengths, string Areas, string? Remarks);

	/// <summary>BR-PEV-006: Strengths and Areas required in visible content (text, image or table); Remarks optional.</summary>
	private ActionPlan CleanActionPlan(string? strengths, string? areas, string? remarks) => new(
		CleanRichText("Strengths", strengths, EvaluationMessages.Strengths, required: true)!,
		CleanRichText("AreasForImprovement", areas, EvaluationMessages.AreasForImprovement, required: true)!,
		CleanRichText("AdditionalRemarks", remarks, EvaluationMessages.AdditionalRemarks, required: false));

	/// <summary>
	/// The Scorecard's rich-text order (BR-SCR-007, rulings R7-R9): PreCheck the raw value, sanitise (an
	/// <see cref="ArgumentException"/> is the guard refusing it: TooLarge), then the limits. An optional field that
	/// sanitises to nothing is stored as null.
	/// </summary>
	private string? CleanRichText(string field, string? raw, RichTextMessages messages, bool required)
	{
		if (!required && string.IsNullOrWhiteSpace(raw)) return null;

		var limits = EvaluationRules.RichTextLimits;
		if (RichText.PreCheck(raw, limits, messages) is { } refused) throw Refused(field, refused);

		RichTextContent content;
		try
		{
			content = sanitizer.Sanitize(raw);
		}
		catch (ArgumentException)
		{
			throw Refused(field, messages.TooLarge);
		}

		if (!required && RichText.IsEmpty(content)) return null;
		if (RichText.Check(content, limits, messages) is { } message) throw Refused(field, message);

		return content.Html;
	}

	private static ValidationException Refused(string field, string message) =>
		new(new Dictionary<string, string[]> { [field] = [message] });

	/// <summary>Tracked with the given children; null when missing or deleted (ADR 0002), passed straight to the scope.</summary>
	private Task<Evaluation?> LoadTrackedAsync(int id, CancellationToken ct,
		params System.Linq.Expressions.Expression<Func<Evaluation, object>>[] includes) =>
		Repository.GetTrackedAsync(e => e.EvaluationId == id && !e.IsDeleted, ct, includes);

	/// <summary>
	/// BR-PEV-010: builds the Summary Report and adds its rows to the (tracked or new) evaluation. The SFR3 cards
	/// follow the evaluation's STORED department (set at create, never changed by an edit) and are frozen with the rows.
	/// </summary>
	private async Task WriteSnapshotAsync(Evaluation evaluation, DateTime now, CancellationToken ct)
	{
		var report = await summaryReport.BuildAsync(
			evaluation.EmployeeId, evaluation.DepartmentId, evaluation.PeriodStartDate, evaluation.PeriodEndDate, ct);

		foreach (var row in report.Attendance)
		{
			var record = row.Adapt<EvaluationAttendanceRecord>();
			record.CreatedAt = now; // D6
			evaluation.AttendanceRecords.Add(record);
		}

		foreach (var row in report.Scores)
		{
			var record = row.Adapt<EvaluationScoreRecord>();
			record.CreatedAt = now;
			evaluation.ScoreRecords.Add(record);
		}

		// BR-SCR-003 / BR-PEV-010: the card decision is frozen with the rows; reads never consult the setting.
		evaluation.HasSfr3MetricsCard = report.Cards.ShowMetrics;
		evaluation.HasSfr3AggregateCard = report.Cards.ShowAggregates;
		evaluation.SnapshotAt = now;
	}

	private async Task<EvaluationDetailDto> DetailAsync(int id, CancellationToken ct) =>
		await _reader.DetailAsync((await _reader.HeaderAsync(id, ct))!, ct);
}
