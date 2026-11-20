namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

// app.vw_evr_shift_attendance_logs: one ShiftAttendanceLogs row with its schedule tag's group.
// Times are the Mnl* (Manila) mirrors; ShiftDate is department-local.
public class VwEvrShiftAttendanceLog
{
	public int Id { get; set; }
	public int EmployeeId { get; set; }
	public DateOnly? ShiftDate { get; set; }
	public DateOnly? MnlShiftDate { get; set; }
	public DateTime? MnlScheduledStart { get; set; }
	public DateTime? MnlActualClockIn { get; set; }
	public DateTime? MnlShiftChangeStart { get; set; }
	public int? ScheduleTagId { get; set; }
	public string? ScheduleTagName { get; set; }
	public int? ScheduleTagGroupId { get; set; }
	public bool? IsExcuse { get; set; }
}
