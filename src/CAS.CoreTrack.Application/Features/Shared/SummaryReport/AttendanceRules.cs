using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Shared.SummaryReport;

/// <summary>Pure attendance selection for the Summary Report (BR-SCR-002). No data access.</summary>
public static class AttendanceRules
{
	/// <summary>
	/// A shift clocked in within this window of its start is not late: a 07:00 shift clocked at 07:00:15
	/// is on time, 07:01:00 onward is late (old: <c>EmployeeSummaryReportRepository.cs:15</c>).
	/// </summary>
	public static readonly TimeSpan GracePeriod = TimeSpan.FromMinutes(1);

	/// <summary>
	/// The employee's ABSENT / LATE / UNDERTIME rows whose shift date is within the period, both ends
	/// included, ordered by shift date. The caller passes one employee's rows.
	/// </summary>
	public static List<SummaryAttendanceRow> Count(IEnumerable<VwStaffing> staffings, DateOnly periodStart, DateOnly periodEnd) =>
		staffings
			// BR-SCR-002: shift DATE >= start DATE and <= end DATE (time of day ignored).
			.Where(s => DateOnly.FromDateTime(s.ShiftDate) >= periodStart && DateOnly.FromDateTime(s.ShiftDate) <= periodEnd)
			.Select(s => (Row: s, Remark: Canonical(s.Tag)))
			.Where(x => x.Remark is not null)
			// BR-SCR-002: a LATE under 1 minute is dropped. A LATE row with a null Late is KEPT, as in the
			// old portal (EmployeeSummaryReportRepository.cs:31-33); open question (o) in
			// docs/BUSINESS-RULES.md asks Ralph to confirm that.
			.Where(x => x.Remark != ScorecardAttendanceRemarks.Late || x.Row.Late is null || x.Row.Late >= GracePeriod)
			.OrderBy(x => x.Row.ShiftDate)
			.Select(x => new SummaryAttendanceRow(
				DateOnly.FromDateTime(x.Row.ShiftDate), x.Row.ShiftStart, x.Row.ShiftEnd, x.Row.ClockIn, x.Row.ClockOut,
				x.Remark!, x.Row.Late, x.Row.Undertime))
			.ToList();

	/// <summary>The tags the report lists, for the SQL pre-filter in the builder.</summary>
	public static readonly string[] ListedTags =
		[ScorecardAttendanceRemarks.Absent, ScorecardAttendanceRemarks.Late, ScorecardAttendanceRemarks.Undertime];

	/// <summary>The stored remark for a tag, ignoring case like the old SQL collation; null when not listed.</summary>
	private static string? Canonical(string? tag) =>
		ListedTags.FirstOrDefault(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
}
