using CAS.CoreTrack.Application.Common.Access;

namespace CAS.CoreTrack.Application.Features.Shared.SummaryReport;

/// <summary>
/// The record scope's department sets (ADR 0006), read from the settings that own them, so the rule is
/// never copied: <see cref="RecordDepartmentSet.Sfr3Metrics"/> is the Summary Report's BR-SCR-003 set.
/// Registered explicitly in <c>DependencyInjection</c> (the Features scan only picks up names ending in "Service").
/// </summary>
public sealed class RecordDepartmentSets(ISummaryReportBuilder summaryReport) : IRecordDepartmentSets
{
	public Task<IReadOnlySet<int>> GetAsync(RecordDepartmentSet set, CancellationToken ct = default) => set switch
	{
		RecordDepartmentSet.Sfr3Metrics => summaryReport.Sfr3MetricsDepartmentIdsAsync(ct),
		_ => throw new ArgumentOutOfRangeException(nameof(set), set, "Unknown department set.")
	};
}
