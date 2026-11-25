using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Sfr3;

namespace CAS.CoreTrack.Application.Features.Shared.SummaryReport;

/// <summary>Pure SFR3 row selection for the Summary Report (BR-SCR-003). No data access.</summary>
public static class Sfr3Rules
{
	/// <summary>Department that gets the SFR3 cards when <c>scr.DepartmentScoreSourceMap</c> maps none (BR-SCR-003).</summary>
	public const int DefaultSfr3DepartmentId = 19;

	/// <summary>
	/// True when the department is mapped for the source. With no mapped department at all, only
	/// <see cref="DefaultSfr3DepartmentId"/> qualifies.
	/// </summary>
	public static bool IsMapped(int? departmentId, IReadOnlyCollection<int> mappedDepartmentIds) =>
		departmentId is { } id && MappedDepartments(mappedDepartmentIds).Contains(id);

	/// <summary>
	/// The departments <see cref="IsMapped"/> accepts for a source: the mapped ones, or only
	/// <see cref="DefaultSfr3DepartmentId"/> when none is mapped (BR-SCR-003).
	/// </summary>
	public static IReadOnlySet<int> MappedDepartments(IReadOnlyCollection<int> mappedDepartmentIds) =>
		mappedDepartmentIds.Count == 0 ? new HashSet<int> { DefaultSfr3DepartmentId } : mappedDepartmentIds.ToHashSet();

	/// <summary>
	/// Current metric rows of the employee with <c>StartOfPeriod</c> from the period start up to, but NOT
	/// including, the period end: the old portal rule (<c>EmployeeSummaryReportRepository.cs:54</c>), kept for
	/// parity; open question (p). Aggregates are inclusive at both ends.
	/// </summary>
	public static List<PerformanceMetric> Metrics(IEnumerable<PerformanceMetric> rows, int employeeId, DateOnly periodStart, DateOnly periodEnd) =>
		rows.Where(r => r.IsCurrent && r.EmployeeId == employeeId && r.StartOfPeriod >= periodStart && r.StartOfPeriod < periodEnd)
			.OrderBy(r => r.StartOfPeriod).ThenBy(r => r.MetricId)
			.ToList();

	/// <summary>Current aggregate rows of the employee whose month is within the period, both ends included (old: <c>:72-75</c>).</summary>
	public static List<ScorecardAggregate> Aggregates(IEnumerable<ScorecardAggregate> rows, int employeeId, DateOnly periodStart, DateOnly periodEnd) =>
		rows.Where(r => r.IsCurrent && r.EmployeeId == employeeId && r.Month >= periodStart && r.Month <= periodEnd)
			.OrderBy(r => r.Month).ThenBy(r => r.AggregateId)
			.ToList();
}
