using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Sfr3;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Shared.SummaryReport;

public interface ISummaryReportBuilder
{
	/// <summary>
	/// Builds the Summary Report for the employee over the period (both dates included). Reads the live
	/// views and current SFR3 rows; the caller freezes the result onto the record (BR-SCR-005).
	/// </summary>
	Task<SummaryReportDto> BuildAsync(int employeeId, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct = default);
}

/// <summary>
/// Fetches the rows and hands them to <see cref="AttendanceRules"/> / <see cref="Sfr3Rules"/>, which hold
/// the rules. Shared by Scorecard and Performance Evaluation. Registered explicitly in
/// <c>DependencyInjection</c> (the Features scan only picks up names ending in "Service").
/// </summary>
public sealed class SummaryReportBuilder(IUnitOfWork unitOfWork, IQueryExecutor executor) : ISummaryReportBuilder
{
	public async Task<SummaryReportDto> BuildAsync(int employeeId, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct = default)
	{
		// Wide fetch (date window only); the rules apply the exact selection.
		var from = periodStart.ToDateTime(TimeOnly.MinValue);
		var until = periodEnd.AddDays(1).ToDateTime(TimeOnly.MinValue);
		var staffings = await executor.ToListAsync(
			unitOfWork.Repository<VwStaffing>().Query()
				.Where(s => s.EmployeeId == employeeId && s.ShiftDate >= from && s.ShiftDate < until
						&& AttendanceRules.ListedTags.Contains(s.Tag!)), ct);
		var attendance = AttendanceRules.Count(staffings, periodStart, periodEnd);

		var scores = await BuildScoresAsync(employeeId, periodStart, periodEnd, ct);
		return new SummaryReportDto(attendance, scores);
	}

	private async Task<List<SummaryScoreRow>> BuildScoresAsync(int employeeId, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct)
	{
		var scores = new List<SummaryScoreRow>();

		// An employee with no department in HRIS gets no SFR3 cards (old portal: null department never matched 19).
		var departmentId = await executor.FirstOrDefaultAsync(
			unitOfWork.Repository<VwOperationEmployee>().Query()
				.Where(e => e.EmployeeId == employeeId).Select(e => e.DepartmentId), ct);
		if (departmentId is null) return scores;

		var codes = new[] { ScoreSourceCodes.Sfr3PerformanceMetric, ScoreSourceCodes.Sfr3ScorecardAggregate };
		var sources = await executor.ToListAsync(
			unitOfWork.Repository<ScoreSource>().Query().Where(s => s.IsActive && codes.Contains(s.SourceCode)), ct);
		var metricSource = sources.FirstOrDefault(s => s.SourceCode == ScoreSourceCodes.Sfr3PerformanceMetric);
		var aggregateSource = sources.FirstOrDefault(s => s.SourceCode == ScoreSourceCodes.Sfr3ScorecardAggregate);
		if (sources.Count == 0) return scores;

		var sourceIds = sources.Select(s => s.ScoreSourceId).ToList();
		var maps = await executor.ToListAsync(
			unitOfWork.Repository<DepartmentScoreSourceMap>().Query().Where(m => sourceIds.Contains(m.ScoreSourceId)), ct);

		// BR-SCR-003: each card only for departments mapped to its source; none mapped = department 19.
		IReadOnlyCollection<int> MappedFor(ScoreSource source) =>
			maps.Where(m => m.ScoreSourceId == source.ScoreSourceId).Select(m => m.DepartmentId).ToList();

		if (metricSource is not null && Sfr3Rules.IsMapped(departmentId, MappedFor(metricSource)))
		{
			var rows = await executor.ToListAsync(
				unitOfWork.Repository<PerformanceMetric>().Query()
					.Where(r => r.IsCurrent && r.EmployeeId == employeeId && r.StartOfPeriod >= periodStart && r.StartOfPeriod < periodEnd), ct);
			scores.AddRange(Sfr3Rules.Metrics(rows, employeeId, periodStart, periodEnd).Select(r =>
				new SummaryScoreRow(metricSource.ScoreSourceId, r.MetricId, r.StartOfPeriod, r.Cadence, r.PerformanceScore, null, r.Notes)));
		}

		if (aggregateSource is not null && Sfr3Rules.IsMapped(departmentId, MappedFor(aggregateSource)))
		{
			var rows = await executor.ToListAsync(
				unitOfWork.Repository<ScorecardAggregate>().Query()
					.Where(r => r.IsCurrent && r.EmployeeId == employeeId && r.Month >= periodStart && r.Month <= periodEnd), ct);
			scores.AddRange(Sfr3Rules.Aggregates(rows, employeeId, periodStart, periodEnd).Select(r =>
				new SummaryScoreRow(aggregateSource.ScoreSourceId, r.AggregateId, r.Month, r.ScorecardCadence, r.PerformanceScore, r.Color, null)));
		}

		return scores;
	}
}
