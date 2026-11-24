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
			.Where(s => s.Tag is ScorecardAttendanceRemarks.Absent or ScorecardAttendanceRemarks.Late or ScorecardAttendanceRemarks.Undertime)
			// BR-SCR-002: a LATE under 1 minute is dropped. A LATE row with a null Late is KEPT, as in the
			// old portal (EmployeeSummaryReportRepository.cs:31-33); open question (o) in
			// docs/BUSINESS-RULES.md asks Ralph to confirm that.
			.Where(s => s.Tag != ScorecardAttendanceRemarks.Late || s.Late is null || s.Late >= GracePeriod)
			.OrderBy(s => s.ShiftDate)
			.Select(s => new SummaryAttendanceRow(
				DateOnly.FromDateTime(s.ShiftDate), s.ShiftStart, s.ShiftEnd, s.ClockIn, s.ClockOut,
				s.Tag!, s.Late, s.Undertime))
			.ToList();
}
