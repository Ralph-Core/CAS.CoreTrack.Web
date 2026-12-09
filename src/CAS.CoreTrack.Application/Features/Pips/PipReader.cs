using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>The PIP header with its scope fields (<see cref="IScopedRecord"/>).</summary>
internal sealed record PipHeader : IScopedRecord
{
	public int SessionId { get; init; }
	public int SubjectEmployeeId { get; init; }
	public int? CreatedBy { get; init; }
	public DateTime CreatedAt { get; init; }

	/// <summary>UpdatedAt ?? CreatedAt (RecordVersion).</summary>
	public DateTime Version { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }
	public string? PositionTitle { get; init; }
	public int? L1ManagerId { get; init; }
	public string? L1PositionTitle { get; init; }
	public int? L2ManagerId { get; init; }
	public string? L2PositionTitle { get; init; }
	public DateOnly? PeriodStart { get; init; }
	public DateOnly? PeriodEnd { get; init; }
	public decimal? ReviewLength { get; init; }
	public DateOnly? DurationStart { get; init; }
	public DateOnly? DurationEnd { get; init; }
	public DateOnly? FirstMonthEndReview { get; init; }
	public DateOnly? SecondMonthEndReview { get; init; }
	public string Status { get; init; } = string.Empty;

	/// <summary>The employee signed the PIP itself ("Signed", glossary); check-ins do not count.</summary>
	public bool IsSignedByEmployee { get; init; }

	/// <summary>BR-PIP-008 (FR I2): the employee signed at least one live check-in (the delete rule counts it).</summary>
	public bool AnyCheckInSignedByEmployee { get; init; }
}

/// <summary>
/// Reads for the PIP services: available rows only (pip.Sessions and pip.WeeklyCheckInLogs have no query filter, so
/// every read filters IsDeleted here, ADR 0002; the migration also stamps Status on deleted PIPs), names from HRIS
/// through the Scorecard's reader (one placement lookup for every module, FR I4). No scope check here: callers pass
/// what they read to <see cref="IRecordScope"/> first.
/// </summary>
internal sealed class PipReader(IUnitOfWork unitOfWork, IQueryExecutor executor)
{
	/// <summary>PIP is an EmployeeRecord module: HR reaches nothing (decision #2 = D2).</summary>
	public static readonly ScopePolicy Policy = ScopePolicies.EmployeeRecord;

	/// <summary>
	/// BR-PIP-005 / ruling R11: check-ins follow <see cref="ScopePolicies.EmployeeRecord"/> plus ONE extra editor, the
	/// PIP's creator, whatever their type (the old <c>CanAddCheckin = !subject &amp;&amp; (admin || creator)</c>,
	/// AccessPolicy.cs:52-58). The record handed to the scope carries the PIP's creator as its CreatedBy
	/// (<see cref="PipCheckInSignedRecord"/>), so another Team Lead of the same team is refused (409). ExtraEditors only
	/// adds an editor: visibility (404), the no-self rule and the until-signed lock (per check-in) still apply.
	/// </summary>
	public static readonly ScopePolicy CheckInPolicy = ScopePolicies.EmployeeRecord with
	{
		ExtraEditors = (record, caller) => record.CreatedBy is { } creator && caller.EmployeeId == creator
	};

	public static RecordRef Ref(int id) => new(nameof(PipSession), id);

	/// <summary>Every check-in route reports the check-in: a missing PIP, a hidden one and a missing check-in look alike.</summary>
	public static RecordRef CheckInRef(int checkInId) => new(nameof(PipWeeklyCheckIn), checkInId);

	private readonly ScorecardReader _people = new(unitOfWork, executor);

	/// <summary>ADR 0002: a deleted PIP is the same 404 as a missing one.</summary>
	public IQueryable<PipSession> Available() => unitOfWork.Repository<PipSession>().Query().Where(s => !s.IsDeleted);

	/// <summary>ADR 0002 / ruling R12: a deleted check-in, or any check-in of a deleted PIP, is not available.</summary>
	public IQueryable<PipWeeklyCheckIn> LiveCheckIns() =>
		unitOfWork.Repository<PipWeeklyCheckIn>().Query().Where(c => !c.IsDeleted && !c.Session.IsDeleted);

	public IQueryable<VwOperationEmployee> Employees() => _people.Employees();

	/// <summary>
	/// Ruling R7 / old EmployeeRepository.cs:42-55: the L1 / L2 Manager picker's set, active operations employees whose
	/// position names a Team Lead or a Manager (independent of any department). The picker lists it and create / edit
	/// accept only an id in it (SEC L1).
	/// </summary>
	public IQueryable<VwOperationEmployee> ManagerCandidates() =>
		Employees()
			.Where(e => e.IsActive && (e.DepartmentId == OperationsEmployees.ExtraDepartmentId
				|| e.CoreServiceId == OperationsEmployees.CoreServiceId))
			.Where(e => e.Position != null && (e.Position.Contains("Team Lead") || e.Position.Contains("Manager")));

	/// <summary>BR-PIP-007 / FR I4: the ONE ordered lookup of an employee's position and department (Scorecard, PEV, Coaching).</summary>
	public Task<ScorecardPlacement?> PlacementAsync(int employeeId, CancellationToken ct) => _people.PlacementAsync(employeeId, ct);

	public Task<Dictionary<int, ScorecardPerson>> PeopleAsync(IEnumerable<int> ids, CancellationToken ct) => _people.PeopleAsync(ids, ct);

	/// <summary>BR-PIP-003: the active review objectives, in display order.</summary>
	public Task<List<PipReviewObjective>> ActiveObjectivesAsync(CancellationToken ct) =>
		executor.ToListAsync(
			unitOfWork.Repository<PipReviewObjective>().Query().Where(o => o.IsActive) // ADR 0002
				.OrderBy(o => o.DisplayOrder ?? int.MaxValue).ThenBy(o => o.ObjectiveId), ct);

	/// <summary>
	/// BR-PIP-004: for each live check-in of the PIP except <paramref name="exceptCheckInId"/>, whether the employee
	/// signed it. The caller adds the state of the check-in it is changing (in memory, before the one save).
	/// </summary>
	public Task<List<bool>> CheckInSignedStatesAsync(int sessionId, int? exceptCheckInId, CancellationToken ct) =>
		executor.ToListAsync(
			LiveCheckIns().Where(c => c.SessionId == sessionId && c.WeeklyCheckInId != (exceptCheckInId ?? 0))
				.Select(c => c.Signatures.Any(g => g.Role == PipSigning.Employee)), ct);

	/// <summary>The header with its scope fields, or null when missing or deleted (pass it straight to the scope).</summary>
	public Task<PipHeader?> HeaderAsync(int id, CancellationToken ct)
	{
		var checkIns = LiveCheckIns();
		return executor.FirstOrDefaultAsync(
			Available().Where(s => s.SessionId == id).Select(s => new PipHeader
			{
				SessionId = s.SessionId,
				SubjectEmployeeId = s.EmployeeId,
				CreatedBy = s.CreatedBy,
				CreatedAt = s.CreatedAt,
				Version = s.UpdatedAt ?? s.CreatedAt,
				DepartmentId = s.DepartmentId,
				DepartmentName = s.DepartmentName,
				PositionTitle = s.PositionTitle,
				L1ManagerId = s.L1ManagerId,
				L1PositionTitle = s.L1PositionTitle,
				L2ManagerId = s.L2ManagerId,
				L2PositionTitle = s.L2PositionTitle,
				PeriodStart = s.PeriodStart,
				PeriodEnd = s.PeriodEnd,
				ReviewLength = s.ReviewLength,
				DurationStart = s.DurationStart,
				DurationEnd = s.DurationEnd,
				FirstMonthEndReview = s.FirstMonthEndReview,
				SecondMonthEndReview = s.SecondMonthEndReview,
				Status = s.Status,
				// Same rule as PipSigning.IsSignedByEmployee, in SQL (the column is case-insensitive in SQL Server).
				IsSignedByEmployee = s.Signatures.Any(g => g.Role == PipSigning.Employee),
				// BR-PIP-008 (FR I2): live check-ins only, as CheckInSignedStatesAsync.
				AnyCheckInSignedByEmployee = checkIns.Any(c => c.SessionId == s.SessionId
					&& c.Signatures.Any(g => g.Role == PipSigning.Employee))
			}), ct);
	}

	/// <summary>The table / My records row (ruling R15), names by correlated subquery (the view may repeat an employee).</summary>
	public IQueryable<PipListItemDto> ListItems(IQueryable<PipSession> sessions)
	{
		var employees = Employees();
		var checkIns = LiveCheckIns();
		return sessions.Select(s => new PipListItemDto
		{
			Id = s.SessionId,
			EmployeeId = s.EmployeeId,
			EmployeeName = employees.Where(e => e.EmployeeId == s.EmployeeId)
				.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
			EmployeePosition = s.PositionTitle,
			DepartmentName = s.DepartmentName,
			ReportDate = s.CreatedAt,
			Status = s.Status,
			EvaluatorId = s.CreatedBy,
			EvaluatorName = employees.Where(e => e.EmployeeId == s.CreatedBy)
				.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
			// FR M3 / BR-PIP-008: the row's Delete rule. The PIP's own Employee signature, or one on a live check-in
			// (LiveCheckIns filters both the check-in's and its PIP's IsDeleted).
			HasEmployeeSignature = s.Signatures.Any(g => g.Role == PipSigning.Employee)
				|| checkIns.Any(c => c.SessionId == s.SessionId && c.Signatures.Any(g => g.Role == PipSigning.Employee))
		});
	}

	/// <summary>
	/// The full detail of a header the caller has already scope-checked, with every caller flag false (the service
	/// sets them). Check-ins are the live ones, oldest first (ruling R14's order).
	/// </summary>
	public async Task<PipDetailDto> DetailAsync(PipHeader header, CancellationToken ct)
	{
		var id = header.SessionId;

		var issues = await executor.ToListAsync(
			unitOfWork.Repository<PipIssue>().Query().Where(i => i.SessionId == id).OrderBy(i => i.IssueId)
				.Select(i => new PipIssueDto { IssueId = i.IssueId, Issue = i.Issue, IssueDetails = i.IssueDetails }), ct);

		var signatures = await executor.ToListAsync(
			unitOfWork.Repository<PipSignature>().Query().Where(g => g.SessionId == id)
				.OrderBy(g => g.SignedAt).ThenBy(g => g.SignatureId), ct);

		var checkIns = await executor.ToListAsync(
			LiveCheckIns().Where(c => c.SessionId == id).OrderBy(c => c.CreatedAt).ThenBy(c => c.WeeklyCheckInId), ct);
		var checkInIds = checkIns.Select(c => c.WeeklyCheckInId).ToList();

		var checkInSignatures = (await executor.ToListAsync(
				unitOfWork.Repository<PipCheckInSignature>().Query().Where(g => checkInIds.Contains(g.WeeklyCheckInId))
					.OrderBy(g => g.SignedAt).ThenBy(g => g.WeeklyCheckInSignatureId), ct))
			.ToLookup(g => g.WeeklyCheckInId);

		var notes = (await executor.ToListAsync(
				unitOfWork.Repository<PipObjectiveRecord>().Query().Where(r => checkInIds.Contains(r.WeeklyCheckInId))
					.OrderBy(r => r.Objective.DisplayOrder ?? int.MaxValue).ThenBy(r => r.ObjectiveId)
					.Select(r => new { r.WeeklyCheckInId, r.ObjectiveId, r.ObjectiveName, r.Notes }), ct))
			.ToLookup(r => r.WeeklyCheckInId);

		List<int> ids = [header.SubjectEmployeeId];
		ids.AddRange(new[] { header.CreatedBy, header.L1ManagerId, header.L2ManagerId }.OfType<int>());
		ids.AddRange(signatures.Select(g => g.SignedByEmployeeId).OfType<int>());
		ids.AddRange(checkIns.Select(c => c.ManagerId).OfType<int>());
		ids.AddRange(checkInSignatures.SelectMany(g => g).Select(g => g.SignedByEmployeeId).OfType<int>());
		var people = await PeopleAsync(ids, ct);
		string? Name(int? employeeId) => employeeId is { } e ? people.GetValueOrDefault(e)?.FullName : null;
		var employee = people.GetValueOrDefault(header.SubjectEmployeeId);
		var businessUnit = (await Shared.Roster.RosterTeamNames.CurrentTeamNamesAsync(unitOfWork, executor, [header.SubjectEmployeeId], ct))
			.GetValueOrDefault(header.SubjectEmployeeId); // ISS-001: the roster team, not the HRIS one

		return new PipDetailDto
		{
			Id = id,
			EmployeeId = header.SubjectEmployeeId,
			EmployeeFirstName = employee?.FirstName,
			EmployeeLastName = employee?.LastName,
			EmployeeName = employee?.FullName,
			PositionTitle = header.PositionTitle,
			BusinessUnit = businessUnit,
			DepartmentId = header.DepartmentId,
			DepartmentName = header.DepartmentName,
			L1ManagerId = header.L1ManagerId,
			L1ManagerName = Name(header.L1ManagerId),
			L1PositionTitle = header.L1PositionTitle,
			L2ManagerId = header.L2ManagerId,
			L2ManagerName = Name(header.L2ManagerId),
			L2PositionTitle = header.L2PositionTitle,
			PeriodStart = header.PeriodStart,
			PeriodEnd = header.PeriodEnd,
			ReviewLength = header.ReviewLength,
			DurationStart = header.DurationStart,
			DurationEnd = header.DurationEnd,
			FirstMonthEndReview = header.FirstMonthEndReview,
			SecondMonthEndReview = header.SecondMonthEndReview,
			Issues = issues,
			Status = header.Status,
			IsSignedByEmployee = header.IsSignedByEmployee,
			SupervisorId = header.CreatedBy,
			SupervisorName = Name(header.CreatedBy),
			CreatedAt = header.CreatedAt,
			CreatedBy = header.CreatedBy,
			Version = header.Version,
			Signatures = signatures.Select(g => Signature(g.Role, g.SignedByEmployeeId, g.Signature, g.SignedAt, Name)).ToList(),
			CheckIns = checkIns.Select(c => new PipCheckInDto
			{
				CheckInId = c.WeeklyCheckInId,
				CheckInDate = DateOf(c.CheckInDate),
				WeeklyCheckoutDate = DateOf(c.WeeklyCheckoutDate),
				EvaluationStart = DateOf(c.EvaluationStart),
				EvaluationEnd = DateOf(c.EvaluationEnd),
				ManagerId = c.ManagerId,
				ManagerName = Name(c.ManagerId),
				CreatedAt = c.CreatedAt,
				Version = RecordVersion.Of(c),
				IsSignedByEmployee = checkInSignatures[c.WeeklyCheckInId].Any(g => SignatureRoles.Same(g.Role, PipSigning.Employee)),
				Notes = notes[c.WeeklyCheckInId]
					.Select(n => new PipCheckInNoteDto { ObjectiveId = n.ObjectiveId, ObjectiveName = n.ObjectiveName, Notes = n.Notes })
					.ToList(),
				Signatures = checkInSignatures[c.WeeklyCheckInId]
					.Select(g => Signature(g.Role, g.SignedByEmployeeId, g.Signature, g.SignedAt, Name)).ToList()
			}).ToList()
		};
	}

	/// <summary>Ruling R11: check-in dates are stored as midnight DATETIMEs; the API speaks dates.</summary>
	public static DateOnly? DateOf(DateTime? value) => value is { } v ? DateOnly.FromDateTime(v) : null;

	private static PipSignatureDto Signature(string role, int? signer, string image, DateTime signedAt, Func<int?, string?> name) =>
		new() { Role = role, SignedByEmployeeId = signer, SignerName = name(signer), Signature = image, SignedAt = signedAt };
}
