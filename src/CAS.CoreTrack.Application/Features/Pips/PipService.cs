using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// pip.Sessions (Plan 05), in the shape of CoachingService. Access is <see cref="IRecordScope"/> under
/// <see cref="ScopePolicies.EmployeeRecord"/> on every call (ADR 0006); signatures go through
/// <see cref="IRecordLifecycle"/>; the pure rules live in <see cref="PipRules"/>; the rich text in
/// <see cref="PipContent"/>. No email and no attachments (ruling R17).
/// </summary>
public sealed class PipService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable,
	IRecordScope scope,
	IRecordLifecycle lifecycle,
	IEmployeeDirectory directory,
	IDateTimeProvider clock,
	IRichTextSanitizer sanitizer,
	ICurrentUser currentUser) : IPipService
{
	private static readonly ScopePolicy Policy = PipReader.Policy;

	/// <summary>Server-owned, named against <see cref="PipListItemDto"/>; searchable = string columns only.</summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "ReportDate",
		SortableColumns = ["Id", "ReportDate", "EmployeeName", "EmployeePosition", "DepartmentName", "Status", "EvaluatorName"],
		SearchableColumns = ["EmployeeName", "EmployeePosition", "DepartmentName", "Status", "EvaluatorName"]
	};

	private readonly PipReader _reader = new(unitOfWork, executor);
	private readonly PipContent _content = new(sanitizer);
	private readonly PipAccess _access = new(scope, currentUser, directory);

	private IGenericRepository<PipSession> Repository => unitOfWork.Repository<PipSession>();

	public async Task<ApiResponse<DataTableResponse<PipListItemDto>>> GetTableAsync(PipTableRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);
		return ApiResponses.Ok(await dataTable.BuildProjectedAsync(_reader.ListItems(scoped), request, TableOptions, ct));
	}

	public async Task<ApiResponse<PipDashboardSummaryDto>> GetDashboardSummaryAsync(PipDashboardSummaryRequest request,
		CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);

		return ApiResponses.Ok(new PipDashboardSummaryDto
		{
			Records = await executor.CountAsync(scoped, ct),
			Pending = await executor.CountAsync(scoped.Where(s => s.Status == RecordStatus.Pending), ct),
			Completed = await executor.CountAsync(scoped.Where(s => s.Status == RecordStatus.Completed), ct)
		});
	}

	/// <summary>
	/// The dashboard's rows: available PIPs (the migration stamps Status on deleted ones too, so IsDeleted is filtered
	/// here), the old filters on the employee's CURRENT HRIS department and current active roster team (Business Unit, ADR 0011), then scope. Shared by the table and
	/// the tiles so they always agree.
	/// </summary>
	private async Task<IQueryable<PipSession>> DashboardRowsAsync(int? departmentId, int? teamId, CancellationToken ct)
	{
		var sessions = _reader.Available();

		var employees = _reader.Employees();
		if (departmentId is { } department)
			sessions = sessions.Where(s => employees.Any(e => e.EmployeeId == s.EmployeeId && e.DepartmentId == department));
		if (teamId is { } team)
		{
			// ISS-001 / ADR 0011 section 6: the Business Unit is the Team Roster team (the department above stays HRIS).
			var rosterMembers = Shared.Roster.RosterTeamNames.MemberIds(unitOfWork, team);
			sessions = sessions.Where(s => rosterMembers.Contains(s.EmployeeId));
		}

		// ADR 0006: scope before paging, so the counts never include hidden rows.
		return await scope.ApplyAsync(sessions, Policy, s => s.EmployeeId, ct);
	}

	public async Task<ApiResponse<List<PipListItemDto>>> GetMineAsync(CancellationToken ct = default)
	{
		// BR-ACC-002 / My records: about me, every status. A login with no employee has none.
		if (await directory.CurrentEmployeeIdAsync(ct) is not { } me)
			return ApiResponses.Ok(new List<PipListItemDto>());

		var scoped = await scope.ApplyAsync(_reader.Available().Where(s => s.EmployeeId == me), Policy, s => s.EmployeeId, ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			_reader.ListItems(scoped.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.SessionId)), ct));
	}

	public async Task<ApiResponse<PipDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(Policy, PipReader.Ref(id), header, ct);

		return ApiResponses.Ok(await DetailAsync(header, ct));
	}

	public async Task<ApiResponse<PipFormDto>> GetFormAsync(CancellationToken ct = default)
	{
		var objectives = await _reader.ActiveObjectivesAsync(ct);

		return ApiResponses.Ok(new PipFormDto
		{
			DefaultIssueCount = PipRules.DefaultIssueCount, // BR-PIP-002 / ruling R8
			MaxIssues = PipRules.MaxIssues,
			ReviewObjectives = objectives.Select(o => new PipReviewObjectiveDto
			{
				ObjectiveId = o.ObjectiveId,
				Name = o.ObjectiveName,
				DisplayOrder = o.DisplayOrder
			}).ToList()
		});
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetManagersAsync(CancellationToken ct = default)
	{
		// Ruling R7 / old EmployeeRepository.cs:42-55: active operations employees whose position names a Team Lead or a
		// Manager, independent of the selected department. Managers are not record subjects, so no record scope.
		var rows = await executor.ToListAsync(
			_reader.ManagerCandidates()
				.Select(e => new { e.EmployeeId, Name = e.FirstName + " " + e.LastName })
				.Distinct(), ct);

		return ApiResponses.Ok(rows.Select(r => new DropDownDto(r.EmployeeId, r.Name))
			.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id).ToList());
	}

	public async Task<ApiResponse<PipDetailDto>> CreateAsync(CreatePipRequest request, CancellationToken ct = default)
	{
		// BR-ACC-004 / BR-ACC-005: before any lookup of the employee, so a hidden id reveals nothing.
		await scope.EnsureCanCreateAboutAsync(Policy, request.EmployeeId, ct);

		// BR-PIP-007 / ruling R7: the department and the position titles come from HRIS, decided by the server.
		var placement = await _reader.PlacementAsync(request.EmployeeId, ct);
		var (l1, l2) = await ManagersAsync(request.EmployeeId, request.L1ManagerId, request.L2ManagerId, current: (null, null), ct);

		// BR-PIP-002: complete issues only, at least one; rich text sanitised and bounded.
		var issues = _content.Issues(request.Issues);

		var session = new PipSession
		{
			EmployeeId = request.EmployeeId,
			PositionTitle = placement?.Position,
			DepartmentId = placement?.DepartmentId,      // BR-PIP-007
			DepartmentName = placement?.DepartmentName,
			Status = RecordStatus.Pending,               // BR-SIG-001 / BR-PIP-004
			IsDeleted = false
		};
		Apply(session, l1, l2, request.L1ManagerId, request.L2ManagerId, request.PeriodStart!.Value, request.PeriodEnd!.Value,
			request.DurationStart, request.DurationEnd, request.FirstMonthEndReview, request.SecondMonthEndReview);
		AddIssues(session, issues);

		// BR-SIG-001 / BR-PIP-006: the supervisor signs at submit; the lifecycle checks who may sign, resolves the signer
		// from the session and stamps SignedAt (D6).
		await lifecycle.AddSignatureAsync(Policy, PipReader.Ref(0), PipSignedRecord.Of(session),
			PipSigning.Supervisor, PipSigning.PipRoles, request.SupervisorSignature!, ct);

		await Repository.AddAsync(session, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(session.SessionId, ct), "PIP submitted successfully!");
	}

	public async Task<ApiResponse<PipDetailDto>> UpdateAsync(int id, UpdatePipRequest request, CancellationToken ct = default)
	{
		var session = await LoadTrackedAsync(id, ct, s => s.Signatures, s => s.Issues);

		// BR-SIG-002 / ruling R9: Admin/OM/BPM any, DL/STL/TL their own, only until the employee signs the PIP itself.
		await scope.EnsureCanEditAsync(Policy, PipReader.Ref(id), PipSignedRecord.Of(session), ct);

		// R2: every edit moves the PIP's version, even one that only changes the issues (child rows), so an employee
		// who opened it before cannot sign it. UpdatedAt is a concurrency token: an acknowledgement, a check-in change or
		// a delete committed since this read makes the save 409.
		Repository.Update(session!);

		// After the scope and signed checks, so a 404 or 409 wins over a 400.
		var (l1, l2) = await ManagersAsync(session!.EmployeeId, request.L1ManagerId, request.L2ManagerId,
			current: (session.L1ManagerId, session.L2ManagerId), ct);
		var issues = _content.Issues(request.Issues);

		// Design §6.5 / ruling R7: the titles are refreshed on edit; the employee and department are not (BR-PIP-007).
		var placement = await _reader.PlacementAsync(session.EmployeeId, ct);
		session.PositionTitle = placement?.Position ?? session.PositionTitle;
		Apply(session, l1, l2, request.L1ManagerId, request.L2ManagerId, request.PeriodStart!.Value, request.PeriodEnd!.Value,
			request.DurationStart, request.DurationEnd, request.FirstMonthEndReview, request.SecondMonthEndReview);

		// Ruling R8: pip.Issues has no IsDeleted; the issue set of an unsigned PIP is replaced.
		foreach (var row in session.Issues.ToList())
			unitOfWork.Repository<PipIssue>().Remove(row);
		AddIssues(session, issues);

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(id, ct), "PIP updated successfully.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var session = await LoadTrackedAsync(id, ct, s => s.Signatures);

		// BR-PIP-008 (FR I2): Admin/OM/BPM any, even signed; DL/STL/TL their own, only while the employee has signed
		// neither the PIP nor any live check-in (409). The check-ins are read AFTER the PIP, so a check-in signed in
		// between has already moved the PIP's UpdatedAt token (its acknowledgement writes the PIP row) and the save 409s.
		var checkInSigned = session is not null
			&& (await _reader.CheckInSignedStatesAsync(id, exceptCheckInId: null, ct)).Any(signed => signed);
		await scope.EnsureCanDeleteAsync(Policy, PipReader.Ref(id), PipSigning.DeleteRecord(PipSignedRecord.Of(session), checkInSigned), ct);

		// BR-SIG-007 / ADR 0002: kept as history, no longer available; its check-ins are kept and unreachable with it.
		session!.IsDeleted = true;
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("PIP has been successfully deleted.");
	}

	public async Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgePipRequest request, CancellationToken ct = default)
	{
		var session = await LoadTrackedAsync(id, ct, s => s.Signatures);
		var record = PipSignedRecord.Of(session);

		// Ruling R10 / BR-ACC-002 / BR-PIP-006: only the subject signs as the employee (404 hidden, 409 not the subject);
		// a Completed PIP is locked and a second employee signature is refused (409).
		await lifecycle.AddSignatureAsync(Policy, PipReader.Ref(id), record,
			PipSigning.Employee, PipSigning.PipRoles, request.Signature!, ct);

		// BR-SIG-001: the employee signs the PIP they read. After the checks above (a hidden PIP stays 404, a signed one
		// keeps its own 409); the signature just added is never saved.
		RecordVersion.EnsureUnchanged(session!, request.Version);

		// BR-PIP-004 / ruling R13: Completed only when every live check-in is signed too. The PIP row is written whatever
		// the outcome (R2): its UpdatedAt token turns a race with a check-in change, an edit or a delete into a 409. The
		// check-ins are read AFTER the PIP, so one committed in between has already moved the token.
		Repository.Update(session!);
		var checkIns = await _reader.CheckInSignedStatesAsync(id, exceptCheckInId: null, ct);
		session!.Status = PipRules.IsCompleted(pipEmployeeSigned: true, checkIns) ? RecordStatus.Completed : RecordStatus.Pending;

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("PIP acknowledged.");
	}

	// ---- helpers ------------------------------------------------------------------------------

	/// <summary>
	/// Ruling R7: L1 and L2 must be employees HRIS knows (400); their placements give the position titles. SEC L1: a
	/// NEW value (every value on create; on edit one that differs from <paramref name="current"/>) must also be in the
	/// picker's set (<see cref="PipReader.ManagerCandidates"/>) and must not be the PIP's subject (400 keyed to the field).
	/// An unchanged value is kept as it is, even when it has left the set (migrated PIPs).
	/// </summary>
	private async Task<(ScorecardPlacement L1, ScorecardPlacement L2)> ManagersAsync(int subjectEmployeeId, int? l1Id, int? l2Id,
		(int? L1, int? L2) current, CancellationToken ct)
	{
		var l1 = await ManagerAsync(subjectEmployeeId, l1Id, current.L1, nameof(CreatePipRequest.L1ManagerId),
			PipMessages.L1ManagerIsSubject, PipMessages.L1ManagerUnknown, PipMessages.L1ManagerNotOffered, ct);
		var l2 = await ManagerAsync(subjectEmployeeId, l2Id, current.L2, nameof(CreatePipRequest.L2ManagerId),
			PipMessages.L2ManagerIsSubject, PipMessages.L2ManagerUnknown, PipMessages.L2ManagerNotOffered, ct);
		return (l1, l2);
	}

	private async Task<ScorecardPlacement> ManagerAsync(int subjectEmployeeId, int? id, int? current, string field,
		string isSubject, string unknown, string notOffered, CancellationToken ct)
	{
		var changed = id != current;

		// SEC L1: the employee is never their own manager on the PIP.
		if (changed && id == subjectEmployeeId) throw PipContent.Refused(field, isSubject);

		var placement = await _reader.PlacementAsync(id ?? 0, ct) ?? throw PipContent.Refused(field, unknown);

		// SEC L1: only an id the picker offers (GetManagersAsync), so a crafted id cannot name anyone else.
		if (changed && await executor.CountAsync(_reader.ManagerCandidates().Where(e => e.EmployeeId == id), ct) == 0)
			throw PipContent.Refused(field, notOffered);

		return placement;
	}

	/// <summary>The fields create and edit share; the review length is the server's (BR-PIP-001).</summary>
	private static void Apply(PipSession session, ScorecardPlacement l1, ScorecardPlacement l2, int? l1Id, int? l2Id,
		DateOnly periodStart, DateOnly periodEnd, DateOnly? durationStart, DateOnly? durationEnd,
		DateOnly? firstMonth, DateOnly? secondMonth)
	{
		session.L1ManagerId = l1Id;
		session.L1PositionTitle = l1.Position;
		session.L2ManagerId = l2Id;
		session.L2PositionTitle = l2.Position;
		session.PeriodStart = periodStart;
		session.PeriodEnd = periodEnd;
		// BR-PIP-001: inclusive weeks, 2 decimals; whatever a client computed is never read.
		session.ReviewLength = PipRules.ReviewLengthWeeks(periodStart, periodEnd);
		session.DurationStart = durationStart;
		session.DurationEnd = durationEnd;
		session.FirstMonthEndReview = firstMonth;
		session.SecondMonthEndReview = secondMonth;
	}

	private void AddIssues(PipSession session, IEnumerable<PipCleanIssue> issues)
	{
		var now = clock.Now; // D6: pip.Issues has no audit interceptor columns; never the GETDATE() default
		foreach (var issue in issues)
			session.Issues.Add(new PipIssue { Issue = issue.Issue, IssueDetails = issue.IssueDetails, CreatedAt = now });
	}

	/// <summary>Tracked with the given children; null when missing or deleted (ADR 0002), passed straight to the scope.</summary>
	private Task<PipSession?> LoadTrackedAsync(int id, CancellationToken ct,
		params System.Linq.Expressions.Expression<Func<PipSession, object>>[] includes) =>
		Repository.GetTrackedAsync(s => s.SessionId == id && !s.IsDeleted, ct, includes);

	private async Task<PipDetailDto> DetailAsync(int id, CancellationToken ct) => await DetailAsync((await _reader.HeaderAsync(id, ct))!, ct);

	private async Task<PipDetailDto> DetailAsync(PipHeader header, CancellationToken ct) =>
		await _access.WithFlagsAsync(await _reader.DetailAsync(header, ct), header, ct);
}
