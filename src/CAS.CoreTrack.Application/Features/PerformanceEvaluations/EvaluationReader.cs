using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// The evaluation header with its scope fields (<see cref="IScopedRecord"/>). <see cref="DepartmentId"/> is the
/// department STORED on the evaluation, which HR's SFR3 narrowing judges (BR-PEV-011).
/// </summary>
internal sealed record EvaluationHeader : IScopedRecord
{
	public int EvaluationId { get; init; }
	public int TemplateId { get; init; }
	public string? TemplateName { get; init; }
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
	public decimal? OverallScore { get; init; }
	public int? RatingId { get; init; }
	public string? RatingLabel { get; init; }
	public string? Strengths { get; init; }
	public string? AreasForImprovement { get; init; }
	public string? AdditionalRemarks { get; init; }
	public string Status { get; init; } = string.Empty;
	public DateTime? SnapshotAt { get; init; }

	/// <summary>BR-PEV-010: the SFR3 cards as frozen with the snapshot.</summary>
	public bool HasSfr3MetricsCard { get; init; }
	public bool HasSfr3AggregateCard { get; init; }
	public bool IsSignedByEmployee { get; init; }
}

/// <summary>
/// Reads for the evaluation services: available rows only (ADR 0002), the saved result and the stored snapshot
/// only (BR-PEV-008, BR-PEV-010), names from HRIS. No scope check here: callers pass what they read to
/// <see cref="IRecordScope"/> first. Placement and people come from the Scorecard's reader, so both modules copy
/// the same department and resolve the same recipients (FR I4).
/// </summary>
internal sealed class EvaluationReader(IUnitOfWork unitOfWork, IQueryExecutor executor)
{
	/// <summary>BR-PEV-011: HR's SFR3 narrowing lives in this policy; every evaluation call uses it.</summary>
	public static readonly ScopePolicy Policy = ScopePolicies.PerformanceEvaluation;

	public static RecordRef Ref(int id) => new(nameof(Evaluation), id);

	private readonly ScorecardReader _people = new(unitOfWork, executor);
	private readonly EvaluationTemplateReader _templates = new(unitOfWork, executor);

	/// <summary>ADR 0002: a deleted evaluation is the same 404 as a missing one.</summary>
	public IQueryable<Evaluation> Available() => unitOfWork.Repository<Evaluation>().Query().Where(e => !e.IsDeleted);

	public IQueryable<VwOperationEmployee> Employees() => _people.Employees();

	/// <summary>FR I4: the ONE ordered lookup of an employee's department (shared with Scorecard).</summary>
	public Task<ScorecardPlacement?> PlacementAsync(int employeeId, CancellationToken ct) => _people.PlacementAsync(employeeId, ct);

	public Task<Dictionary<int, ScorecardPerson>> PeopleAsync(IEnumerable<int> ids, CancellationToken ct) => _people.PeopleAsync(ids, ct);

	/// <summary>The header with its scope fields, or null when missing or deleted (pass it straight to the scope).</summary>
	public Task<EvaluationHeader?> HeaderAsync(int id, CancellationToken ct) =>
		executor.FirstOrDefaultAsync(
			Available().Where(e => e.EvaluationId == id).Select(e => new EvaluationHeader
			{
				EvaluationId = e.EvaluationId,
				TemplateId = e.TemplateId,
				TemplateName = e.Template.TemplateName,
				SubjectEmployeeId = e.EmployeeId,
				EvaluatorId = e.EvaluatorId,
				CreatedBy = e.CreatedBy,
				CreatedAt = e.CreatedAt,
				Version = e.UpdatedAt ?? e.CreatedAt,
				DepartmentId = e.DepartmentId,
				DepartmentName = e.DepartmentName,
				EmployeePosition = e.EmployeePosition,
				EvaluationDate = e.EvaluationDate,
				PeriodStartDate = e.PeriodStartDate,
				PeriodEndDate = e.PeriodEndDate,
				OverallScore = e.OverallScore,
				RatingId = e.RatingId,
				RatingLabel = e.RatingLabel,
				Strengths = e.Strengths,
				AreasForImprovement = e.AreasForImprovement,
				AdditionalRemarks = e.AdditionalRemarks,
				Status = e.Status,
				SnapshotAt = e.SnapshotAt,
				HasSfr3MetricsCard = e.HasSfr3MetricsCard,
				HasSfr3AggregateCard = e.HasSfr3AggregateCard,
				// Same rule as EvaluationSigning.IsSignedByEmployee, in SQL (ToLower: migrated roles vary in case).
				IsSignedByEmployee = e.Status == RecordStatus.Completed
					|| e.Signatures.Any(g => g.Role.ToLower() == EvaluationSigning.Employee)
			}), ct);

	/// <summary>The table / My records row, names by correlated subquery (the view may repeat an employee).</summary>
	public IQueryable<EvaluationListItemDto> ListItems(IQueryable<Evaluation> evaluations)
	{
		var employees = Employees();
		return evaluations.Select(e => new EvaluationListItemDto
		{
			Id = e.EvaluationId,
			EmployeeId = e.EmployeeId,
			EmployeeName = employees.Where(x => x.EmployeeId == e.EmployeeId)
				.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault(),
			EvaluatorId = e.EvaluatorId,
			EvaluatorName = employees.Where(x => x.EmployeeId == e.EvaluatorId)
				.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault(),
			DepartmentName = e.DepartmentName,
			EvaluationDate = e.EvaluationDate,
			PeriodStartDate = e.PeriodStartDate,
			PeriodEndDate = e.PeriodEndDate,
			OverallScore = e.OverallScore,
			RatingLabel = e.RatingLabel,
			Status = e.Status,
			CreatedAt = e.CreatedAt
		});
	}

	/// <summary>The full detail of a header the caller has already scope-checked.</summary>
	public async Task<EvaluationDetailDto> DetailAsync(EvaluationHeader header, CancellationToken ct)
	{
		var signatures = await executor.ToListAsync(
			unitOfWork.Repository<EvaluationSignature>().Query()
				.Where(g => g.EvaluationId == header.EvaluationId)
				.OrderBy(g => g.SignedAt).ThenBy(g => g.EvaluationSignatureId), ct);

		var people = await PeopleAsync(
			[header.SubjectEmployeeId, header.EvaluatorId, .. signatures.Select(g => g.SignedByEmployeeId)], ct);
		var employee = people.GetValueOrDefault(header.SubjectEmployeeId);
		var businessUnit = (await Shared.Roster.RosterTeamNames.CurrentTeamNamesAsync(unitOfWork, executor, [header.SubjectEmployeeId], ct))
			.GetValueOrDefault(header.SubjectEmployeeId); // ISS-001: the roster team, not the HRIS one

		return new EvaluationDetailDto
		{
			Id = header.EvaluationId,
			TemplateId = header.TemplateId,
			TemplateName = header.TemplateName,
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
			OverallScore = header.OverallScore,
			RatingId = header.RatingId,
			RatingLabel = header.RatingLabel,
			Sections = await SavedSectionsAsync(header.EvaluationId, ct),
			RatingBands = await _templates.BandsAsync(header.TemplateId, ct),
			Strengths = header.Strengths,
			AreasForImprovement = header.AreasForImprovement,
			AdditionalRemarks = header.AdditionalRemarks,
			Status = header.Status,
			IsSignedByEmployee = header.IsSignedByEmployee,
			SnapshotAt = header.SnapshotAt,
			CreatedAt = header.CreatedAt,
			CreatedBy = header.CreatedBy,
			Version = header.Version,
			Signatures = signatures.Select(g => new EvaluationSignatureDto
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

	/// <summary>
	/// BR-PEV-008: the saved scores grouped by their SAVED section and weight (pev.Responses.SectionId and
	/// SectionPercentage), never the live template's. Titles and criterion names are read from the template rows
	/// the responses point to (a used template is copied, not edited in place: schema section 2).
	/// </summary>
	private async Task<IReadOnlyList<EvaluationSectionResultDto>> SavedSectionsAsync(int evaluationId, CancellationToken ct)
	{
		var rows = await executor.ToListAsync(
			unitOfWork.Repository<EvaluationResponse>().Query()
				.Where(r => r.EvaluationId == evaluationId)
				.Select(r => new
				{
					r.EvaluationResponseId,
					r.SectionId,
					r.SectionPercentage,
					SectionTitle = r.Section.Title,
					SectionDescription = r.Section.Description,
					SectionOrder = r.Section.DisplayOrder,
					r.CriterionId,
					r.Criterion.CriterionName,
					CriterionDescription = r.Criterion.Description,
					CriterionOrder = r.Criterion.DisplayOrder,
					r.Score,
					r.Comment
				}), ct);

		return rows
			.GroupBy(r => r.SectionId)
			.OrderBy(g => g.First().SectionOrder ?? int.MaxValue).ThenBy(g => g.Key)
			.Select(g =>
			{
				var items = g.OrderBy(r => r.CriterionOrder).ThenBy(r => r.CriterionId).ToList();
				var weight = g.OrderBy(r => r.EvaluationResponseId).First().SectionPercentage;
				return new EvaluationSectionResultDto
				{
					SectionId = g.Key,
					Title = g.First().SectionTitle,
					Description = g.First().SectionDescription,
					Percentage = weight,
					// BR-PEV-002 / BR-PEV-003: unrounded contribution from the saved weight.
					Rating = EvaluationScoring.SectionRating(items.Select(i => i.Score).ToList(), weight),
					Items = items.Select(i => new EvaluationScoreItemDto
					{
						CriterionId = i.CriterionId,
						CriterionName = i.CriterionName,
						Description = i.CriterionDescription,
						Score = i.Score,
						Comment = i.Comment
					}).ToList()
				};
			}).ToList();
	}

	private sealed record StoredScore(string SourceCode, ScorecardScoreDto Score);

	/// <summary>
	/// BR-PEV-010: the rows stored on the evaluation, never recomputed (signed or not: an unsigned evaluation's rows
	/// were refreshed at its last save). Which SFR3 cards show is the decision stored with the snapshot.
	/// </summary>
	private async Task<ScorecardSummaryReportDto> StoredSummaryAsync(EvaluationHeader header, CancellationToken ct)
	{
		var attendance = await executor.ToListAsync(
			unitOfWork.Repository<EvaluationAttendanceRecord>().Query()
				.Where(a => a.EvaluationId == header.EvaluationId)
				.OrderBy(a => a.ShiftDate).ThenBy(a => a.AttendanceRecordId)
				.Select(a => new SummaryAttendanceRow(a.ShiftDate, a.ShiftStart, a.ShiftEnd, a.ClockIn, a.ClockOut,
					a.AttendanceRemarks, a.Late, a.Undertime)), ct);

		var scores = await executor.ToListAsync(
			unitOfWork.Repository<EvaluationScoreRecord>().Query()
				.Where(r => r.EvaluationId == header.EvaluationId)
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

		// Counts as the PDF prints them (SummaryReportDto.AbsenceCount / LateCount).
		var counts = new SummaryReportDto(attendance, []);
		return new ScorecardSummaryReportDto
		{
			Attendance = attendance,
			AbsenceCount = counts.AbsenceCount,
			LateCount = counts.LateCount,
			// BR-PEV-010: the card flags frozen with the snapshot, never the live setting.
			ShowSfr3Metrics = header.HasSfr3MetricsCard,
			Sfr3Metrics = scores.Where(s => s.SourceCode == ScoreSourceCodes.Sfr3PerformanceMetric).Select(s => s.Score).ToList(),
			ShowSfr3Aggregates = header.HasSfr3AggregateCard,
			Sfr3Aggregates = scores.Where(s => s.SourceCode == ScoreSourceCodes.Sfr3ScorecardAggregate).Select(s => s.Score).ToList()
		};
	}
}
