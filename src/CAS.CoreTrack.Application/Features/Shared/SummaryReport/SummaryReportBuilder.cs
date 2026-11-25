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

	/// <summary>
	/// BR-SCR-003 as a set, for the record scope (BR-PEV-011, <see cref="Common.Access.RecordDepartmentSet.Sfr3Metrics"/>):
	/// every department the SFR3 Performance Metrics card applies to under the current setting, i.e.
	/// exactly the departments for which <see cref="Sfr3CardsAsync"/> gives a metrics card. Empty when the
	/// metrics source is missing or inactive.
	/// </summary>
	Task<IReadOnlySet<int>> Sfr3MetricsDepartmentIdsAsync(CancellationToken ct = default);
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

		var setting = await Sfr3SettingAsync(ct);
		if (setting.Count == 0) return Sfr3Cards.None;

		// BR-SCR-003: each card only for departments mapped to its source; none mapped = department 19.
		int? Applying(string code) =>
			setting.TryGetValue(code, out var source) && Sfr3Rules.IsMapped(departmentId, source.Mapped)
				? source.ScoreSourceId : null;

		return new Sfr3Cards(Applying(ScoreSourceCodes.Sfr3PerformanceMetric), Applying(ScoreSourceCodes.Sfr3ScorecardAggregate));
	}

	public async Task<IReadOnlySet<int>> Sfr3MetricsDepartmentIdsAsync(CancellationToken ct = default)
	{
		var setting = await Sfr3SettingAsync(ct);
		// BR-SCR-003: the same rule as Sfr3CardsAsync's metrics card, as a set.
		return setting.TryGetValue(ScoreSourceCodes.Sfr3PerformanceMetric, out var source)
			? Sfr3Rules.MappedDepartments(source.Mapped)
			: new HashSet<int>();
	}

	private sealed record Sfr3Source(int ScoreSourceId, IReadOnlyCollection<int> Mapped);

	/// <summary>The SFR3 setting: each ACTIVE SFR3 source by code, with the departments mapped to it. The one place it is read.</summary>
	private async Task<Dictionary<string, Sfr3Source>> Sfr3SettingAsync(CancellationToken ct)
	{
		var codes = new[] { ScoreSourceCodes.Sfr3PerformanceMetric, ScoreSourceCodes.Sfr3ScorecardAggregate };
		var sources = await executor.ToListAsync(
			unitOfWork.Repository<ScoreSource>().Query().Where(s => s.IsActive && codes.Contains(s.SourceCode)), ct);
		if (sources.Count == 0) return [];

		var sourceIds = sources.Select(s => s.ScoreSourceId).ToList();
		var maps = await executor.ToListAsync(
			unitOfWork.Repository<DepartmentScoreSourceMap>().Query().Where(m => sourceIds.Contains(m.ScoreSourceId)), ct);

		return sources
			.GroupBy(s => s.SourceCode)
			.ToDictionary(g => g.Key, g =>
			{
				var source = g.First();
				return new Sfr3Source(source.ScoreSourceId,
					maps.Where(m => m.ScoreSourceId == source.ScoreSourceId).Select(m => m.DepartmentId).ToList());
			});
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
