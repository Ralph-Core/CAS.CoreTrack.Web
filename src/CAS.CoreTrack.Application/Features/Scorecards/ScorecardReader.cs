using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>The scorecard header with its scope fields (<see cref="IScopedRecord"/>).</summary>
internal sealed record ScorecardHeader : IScopedRecord
{
	public int ScorecardId { get; init; }
	public int SubjectEmployeeId { get; init; }
	public int EvaluatorId { get; init; }
	public int? CreatedBy { get; init; }
	public DateTime CreatedAt { get; init; }

	/// <summary>UpdatedAt ?? CreatedAt (RecordVersion, SEC M4).</summary>
	public DateTime Version { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }
	public string? EmployeePosition { get; init; }
	public DateOnly EvaluationDate { get; init; }
	public DateOnly PeriodStartDate { get; init; }
	public DateOnly PeriodEndDate { get; init; }
	public string? SupervisorComments { get; init; }
	public string? AgentComments { get; init; }
	public string Status { get; init; } = string.Empty;
	public DateTime? SnapshotAt { get; init; }

	/// <summary>BR-SCR-003 / BR-SCR-005: the SFR3 cards as frozen with the snapshot (scr.Scorecards.HasSfr3*Card).</summary>
	public bool HasSfr3MetricsCard { get; init; }
	public bool HasSfr3AggregateCard { get; init; }
	public bool IsSignedByEmployee { get; init; }
}

/// <summary>An employee's HRIS position and department, as a new scorecard copies them (BR-SIG-008).</summary>
internal sealed record ScorecardPlacement
{
	public string? Position { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }
}

/// <summary>An HRIS employee as the scorecard shows and emails them (app.OperationEmployeeView, as the old portal).</summary>
internal sealed record ScorecardPerson(int EmployeeId, string FirstName, string LastName, string? CompanyEmail)
{
	public string FullName => $"{FirstName} {LastName}";
}

/// <summary>
/// Reads for the scorecard services: available rows only (ADR 0002), the stored snapshot only
/// (BR-SCR-005), names from HRIS. No scope check here: callers pass what they read to
/// <see cref="IRecordScope"/> first.
/// </summary>
internal sealed class ScorecardReader(IUnitOfWork unitOfWork, IQueryExecutor executor)
{
	public static readonly ScopePolicy Policy = ScopePolicies.EmployeeRecord;

	public static RecordRef Ref(int id) => new(nameof(Scorecard), id);

	/// <summary>ADR 0002: a deleted scorecard is the same 404 as a missing one.</summary>
	public IQueryable<Scorecard> Available() => unitOfWork.Repository<Scorecard>().Query().Where(s => !s.IsDeleted);

	public IQueryable<VwOperationEmployee> Employees() => unitOfWork.Repository<VwOperationEmployee>().Query();

	/// <summary>
	/// FR I4: the ONE lookup of an employee's department, for create (stored on the record) and for the
	/// Summary Report preview alike, so both decide the same SFR3 cards. The view may repeat an employee:
	/// an active row first, then the lowest department id, so the answer never depends on row order.
	/// Null when HRIS has no row.
	/// </summary>
	public Task<ScorecardPlacement?> PlacementAsync(int employeeId, CancellationToken ct) =>
		executor.FirstOrDefaultAsync(
			Employees().Where(e => e.EmployeeId == employeeId)
				.OrderByDescending(e => e.IsActive).ThenBy(e => e.DepartmentId)
				.Select(e => new ScorecardPlacement
				{
					Position = e.Position,
					DepartmentId = e.DepartmentId,
					DepartmentName = e.DepartmentName
				}), ct);

	/// <summary>The header with its scope fields, or null when missing or deleted (pass it straight to the scope).</summary>
	public Task<ScorecardHeader?> HeaderAsync(int id, CancellationToken ct) =>
		executor.FirstOrDefaultAsync(
			Available().Where(s => s.ScorecardId == id).Select(s => new ScorecardHeader
			{
				ScorecardId = s.ScorecardId,
				SubjectEmployeeId = s.EmployeeId,
				EvaluatorId = s.EvaluatorId,
				CreatedBy = s.CreatedBy,
				CreatedAt = s.CreatedAt,
				Version = s.UpdatedAt ?? s.CreatedAt,
				DepartmentId = s.DepartmentId,
				DepartmentName = s.DepartmentName,
				EmployeePosition = s.EmployeePosition,
				EvaluationDate = s.EvaluationDate,
				PeriodStartDate = s.PeriodStartDate,
				PeriodEndDate = s.PeriodEndDate,
				SupervisorComments = s.SupervisorComments,
				AgentComments = s.AgentComments,
				Status = s.Status,
				SnapshotAt = s.SnapshotAt,
				HasSfr3MetricsCard = s.HasSfr3MetricsCard,
				HasSfr3AggregateCard = s.HasSfr3AggregateCard,
				// Same rule as ScorecardSigning.IsSignedByEmployee, in SQL (ToLower: migrated roles vary in case).
				IsSignedByEmployee = s.Status == RecordStatus.Completed
					|| s.Signatures.Any(g => !g.IsDeleted && g.Role.ToLower() == ScorecardSigning.Employee)
			}), ct);

	/// <summary>The table / My records row, names by correlated subquery (the view may repeat an employee).</summary>
	public IQueryable<ScorecardListItemDto> ListItems(IQueryable<Scorecard> scorecards)
	{
		var employees = Employees();
		return scorecards.Select(s => new ScorecardListItemDto
		{
			Id = s.ScorecardId,
			EmployeeId = s.EmployeeId,
			EmployeeName = employees.Where(e => e.EmployeeId == s.EmployeeId)
				.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
			EvaluatorId = s.EvaluatorId,
			EvaluatorName = employees.Where(e => e.EmployeeId == s.EvaluatorId)
				.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
			DepartmentName = s.DepartmentName,
			EvaluationDate = s.EvaluationDate,
			PeriodStartDate = s.PeriodStartDate,
			PeriodEndDate = s.PeriodEndDate,
			Status = s.Status,
			CreatedAt = s.CreatedAt
		});
	}

	/// <summary>HRIS people by id; one row each (an active row wins when the view repeats an employee).</summary>
	public async Task<Dictionary<int, ScorecardPerson>> PeopleAsync(IEnumerable<int> ids, CancellationToken ct)
	{
		var wanted = ids.Distinct().ToList();
		var rows = await executor.ToListAsync(
			Employees().Where(e => wanted.Contains(e.EmployeeId))
				.Select(e => new { e.EmployeeId, e.FirstName, e.LastName, e.CompanyEmail, e.IsActive }), ct);

		return rows.GroupBy(r => r.EmployeeId)
			.Select(g => g.OrderByDescending(r => r.IsActive).First())
			.ToDictionary(r => r.EmployeeId, r => new ScorecardPerson(r.EmployeeId, r.FirstName, r.LastName, r.CompanyEmail));
	}

	/// <summary>The full detail of a header the caller has already scope-checked.</summary>
	public async Task<ScorecardDetailDto> DetailAsync(ScorecardHeader header, CancellationToken ct)
	{
		var signatures = await executor.ToListAsync(
			unitOfWork.Repository<ScorecardSignature>().Query()
				.Where(g => g.ScorecardId == header.ScorecardId && !g.IsDeleted)
				.OrderBy(g => g.SignedAt).ThenBy(g => g.ScorecardSignatureId), ct);

		var people = await PeopleAsync(
			[header.SubjectEmployeeId, header.EvaluatorId, .. signatures.Select(g => g.SignedByEmployeeId)], ct);
		var employee = people.GetValueOrDefault(header.SubjectEmployeeId);
		var businessUnit = (await Shared.Roster.RosterTeamNames.CurrentTeamNamesAsync(unitOfWork, executor, [header.SubjectEmployeeId], ct))
			.GetValueOrDefault(header.SubjectEmployeeId); // ISS-001: the roster team, not the HRIS one

		return new ScorecardDetailDto
		{
			Id = header.ScorecardId,
			EmployeeId = header.SubjectEmployeeId,
			EmployeeFirstName = employee?.FirstName,
			EmployeeLastName = employee?.LastName,
			EmployeeName = employee?.FullName,
			EmployeePosition = header.EmployeePosition,
			DepartmentId = header.DepartmentId,
			DepartmentName = header.DepartmentName,
			BusinessUnit = businessUnit,
			EvaluatorId = header.EvaluatorId,
			EvaluatorName = people.GetValueOrDefault(header.EvaluatorId)?.FullName,
			EvaluationDate = header.EvaluationDate,
			PeriodStartDate = header.PeriodStartDate,
			PeriodEndDate = header.PeriodEndDate,
			SupervisorComments = header.SupervisorComments,
			AgentComments = header.AgentComments,
			Status = header.Status,
			IsSignedByEmployee = header.IsSignedByEmployee,
			SnapshotAt = header.SnapshotAt,
			CreatedAt = header.CreatedAt,
			CreatedBy = header.CreatedBy,
			Version = header.Version,
			Signatures = signatures.Select(g => new ScorecardSignatureDto
			{
				Role = g.Role,
				SignedByEmployeeId = g.SignedByEmployeeId,
				SignerName = people.GetValueOrDefault(g.SignedByEmployeeId)?.FullName,
				Signature = g.Signature,
				SignedAt = g.SignedAt
			}).ToList(),
			SummaryReport = await StoredSummaryAsync(header, ct)
		};
	}

	private sealed record StoredScore(string SourceCode, ScorecardScoreDto Score);

	/// <summary>
	/// BR-SCR-005: the rows stored on the record, never recomputed (signed or not: an unsigned record's
	/// rows were refreshed at its last save). Which SFR3 cards show is the decision stored with the
	/// snapshot (HasSfr3MetricsCard / HasSfr3AggregateCard), so a later change of the setting changes nothing.
	/// </summary>
	private async Task<ScorecardSummaryReportDto> StoredSummaryAsync(ScorecardHeader header, CancellationToken ct)
	{
		var attendance = await executor.ToListAsync(
			unitOfWork.Repository<ScorecardAttendanceRecord>().Query()
				.Where(a => a.ScorecardId == header.ScorecardId)
				.OrderBy(a => a.ShiftDate).ThenBy(a => a.AttendanceRecordId)
				.Select(a => new SummaryAttendanceRow(a.ShiftDate, a.ShiftStart, a.ShiftEnd, a.ClockIn, a.ClockOut,
					a.AttendanceRemarks, a.Late, a.Undertime)), ct);

		var scores = await executor.ToListAsync(
			unitOfWork.Repository<ScorecardScoreRecord>().Query()
				.Where(r => r.ScorecardId == header.ScorecardId)
				.OrderBy(r => r.PeriodStartDate).ThenBy(r => r.ScoreRecordId)
				.Select(r => new StoredScore(r.ScoreSource.SourceCode, new ScorecardScoreDto
				{
					SourceRecordId = r.SourceRecordId,
					PeriodStartDate = r.PeriodStartDate,
					Cadence = r.Cadence,
					PerformanceScore = r.PerformanceScore,
					Color = r.Color,
					Notes = r.Notes
				})), ct);

		var metrics = scores.Where(s => s.SourceCode == ScoreSourceCodes.Sfr3PerformanceMetric).Select(s => s.Score).ToList();
		var aggregates = scores.Where(s => s.SourceCode == ScoreSourceCodes.Sfr3ScorecardAggregate).Select(s => s.Score).ToList();

		// BR-SCR-005: the card flags frozen with the snapshot, never the live setting.
		return Compose(attendance, header.HasSfr3MetricsCard, metrics, header.HasSfr3AggregateCard, aggregates);
	}

	/// <summary>A freshly built report (the entry form's preview), split into the two cards.</summary>
	public static ScorecardSummaryReportDto FromBuilt(SummaryReportDto report)
	{
		static ScorecardScoreDto Score(SummaryScoreRow r) => new()
		{
			SourceRecordId = r.SourceRecordId,
			PeriodStartDate = r.PeriodStartDate,
			Cadence = r.Cadence,
			PerformanceScore = r.PerformanceScore,
			Color = r.Color,
			Notes = r.Notes
		};

		var metrics = report.Scores.Where(s => s.ScoreSourceId == report.Cards.MetricsSourceId).Select(Score).ToList();
		var aggregates = report.Scores.Where(s => s.ScoreSourceId == report.Cards.AggregatesSourceId).Select(Score).ToList();
		return Compose(report.Attendance, report.Cards.ShowMetrics, metrics, report.Cards.ShowAggregates, aggregates);
	}

	private static ScorecardSummaryReportDto Compose(IReadOnlyList<SummaryAttendanceRow> attendance,
		bool showMetrics, List<ScorecardScoreDto> metrics, bool showAggregates, List<ScorecardScoreDto> aggregates)
	{
		// Counts as the old PDF prints them (SummaryReportDto.AbsenceCount / LateCount).
		var counts = new SummaryReportDto(attendance, []);
		return new ScorecardSummaryReportDto
		{
			Attendance = attendance,
			AbsenceCount = counts.AbsenceCount,
			LateCount = counts.LateCount,
			ShowSfr3Metrics = showMetrics,
			Sfr3Metrics = metrics,
			ShowSfr3Aggregates = showAggregates,
			Sfr3Aggregates = aggregates
		};
	}
}
