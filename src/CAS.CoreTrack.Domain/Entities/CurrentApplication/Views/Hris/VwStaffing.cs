namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

// app.StaffingLogsView ([system_hris].dbo.Staffings): one shift per row with clock times and the attendance Tag.
// Tag is LATE / UNDERTIME when those are set, else the Staffings tag name.
public class VwStaffing
{
	public int Id { get; set; }
	public int? EmployeeId { get; set; }
	public DateTime ShiftDate { get; set; }
	public DateTime? ShiftStart { get; set; }
	public DateTime? ShiftEnd { get; set; }
	public DateTime? ClockIn { get; set; }
	public DateTime? ClockOut { get; set; }
	public TimeSpan? Late { get; set; }
	public TimeSpan? Undertime { get; set; }
	public string? Tag { get; set; }
}
