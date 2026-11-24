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
	/// <para><paramref name="departmentId"/> decides the SFR3 cards (BR-SCR-003). The caller resolves it once
	/// and stores that same value on the record (a new record: its ordered HRIS lookup; an existing record:
	/// its STORED department), so the cards and the stored department never disagree (FR I4). Null = no cards.</para>
	/// </summary>
	Task<SummaryReportDto> BuildAsync(int employeeId, int? departmentId, DateOnly periodStart, DateOnly periodEnd,
		CancellationToken ct = default);

	/// <summary>
	/// BR-SCR-003: which SFR3 cards apply to a department under the current SFR3-metrics setting. The
	/// one place the setting is read, for a new report and for a stored one alike.
	/// </summary>
	Task<Sfr3Cards> Sfr3CardsAsync(int? departmentId, CancellationToken ct = default);
}

/// <summary>
/// Fetches the rows and hands them to <see cref="AttendanceRules"/> / <see cref="Sfr3Rules"/>, which hold
/// the rules. Shared by Scorecard and Performance Evaluation. Registered explicitly in
/// <c>DependencyInjection</c> (the Features scan only picks up names ending in "Service").
/// </summary>
public sealed class SummaryReportBuilder(IUnitOfWork unitOfWork, IQueryExecutor executor) : ISummaryReportBuilder
{
	public async Task<SummaryReportDto> BuildAsync(int employeeId, int? departmentId, DateOnly periodStart, DateOnly periodEnd,
		CancellationToken ct = default)
	{
		// Wide fetch (date window only); the rules apply the exact selection.
		var from = periodStart.ToDateTime(TimeOnly.MinValue);
		var until = periodEnd.AddDays(1).ToDateTime(TimeOnly.MinValue);
		var staffings = await executor.ToListAsync(
			unitOfWork.Repository<VwStaffing>().Query()
				.Where(s => s.EmployeeId == employeeId && s.ShiftDate >= from && s.ShiftDate < until
						&& AttendanceRules.ListedTags.Contains(s.Tag!)), ct);
		var attendance = AttendanceRules.Count(staffings, periodStart, periodEnd);

		// FR I4: the caller's department, never a lookup of its own. No department = no SFR3 cards (old portal:
		// a null department never matched 19).
		var cards = await Sfr3CardsAsync(departmentId, ct);

		var scores = await BuildScoresAsync(employeeId, periodStart, periodEnd, cards, ct);
		return new SummaryReportDto(attendance, scores) { Cards = cards };
	}

	public async Task<Sfr3Cards> Sfr3CardsAsync(int? departmentId, CancellationToken ct = default)
	{
		if (departmentId is null) return Sfr3Cards.None;

		var codes = new[] { ScoreSourceCodes.Sfr3PerformanceMetric, ScoreSourceCodes.Sfr3ScorecardAggregate };
		var sources = await executor.ToListAsync(
			unitOfWork.Repository<ScoreSource>().Query().Where(s => s.IsActive && codes.Contains(s.SourceCode)), ct);
		if (sources.Count == 0) return Sfr3Cards.None;

		var sourceIds = sources.Select(s => s.ScoreSourceId).ToList();
		var maps = await executor.ToListAsync(
			unitOfWork.Repository<DepartmentScoreSourceMap>().Query().Where(m => sourceIds.Contains(m.ScoreSourceId)), ct);

		// BR-SCR-003: each card only for departments mapped to its source; none mapped = department 19.
		int? Applying(string code)
		{
			var source = sources.FirstOrDefault(s => s.SourceCode == code);
			if (source is null) return null;
			var mapped = maps.Where(m => m.ScoreSourceId == source.ScoreSourceId).Select(m => m.DepartmentId).ToList();
			return Sfr3Rules.IsMapped(departmentId, mapped) ? source.ScoreSourceId : null;
		}

		return new Sfr3Cards(Applying(ScoreSourceCodes.Sfr3PerformanceMetric), Applying(ScoreSourceCodes.Sfr3ScorecardAggregate));
	}

	private async Task<List<SummaryScoreRow>> BuildScoresAsync(int employeeId, DateOnly periodStart, DateOnly periodEnd,
		Sfr3Cards cards, CancellationToken ct)
	{
		var scores = new List<SummaryScoreRow>();

		if (cards.MetricsSourceId is { } metricSourceId)
		{
			var rows = await executor.ToListAsync(
				unitOfWork.Repository<PerformanceMetric>().Query()
					.Where(r => r.IsCurrent && r.EmployeeId == employeeId && r.StartOfPeriod >= periodStart && r.StartOfPeriod < periodEnd), ct);
			scores.AddRange(Sfr3Rules.Metrics(rows, employeeId, periodStart, periodEnd).Select(r =>
				new SummaryScoreRow(metricSourceId, r.MetricId, r.StartOfPeriod, r.Cadence, r.PerformanceScore, null, r.Notes)));
		}

		if (cards.AggregatesSourceId is { } aggregateSourceId)
		{
			var rows = await executor.ToListAsync(
				unitOfWork.Repository<ScorecardAggregate>().Query()
					.Where(r => r.IsCurrent && r.EmployeeId == employeeId && r.Month >= periodStart && r.Month <= periodEnd), ct);
			scores.AddRange(Sfr3Rules.Aggregates(rows, employeeId, periodStart, periodEnd).Select(r =>
				new SummaryScoreRow(aggregateSourceId, r.AggregateId, r.Month, r.ScorecardCadence, r.PerformanceScore, r.Color, null)));
		}

		return scores;
	}
}
