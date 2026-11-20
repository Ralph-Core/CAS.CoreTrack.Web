namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

// app.vw_staffings: one shift per row with clock times and the attendance Tag.
// Shape taken from the old portal's database-first model; the view body is PENDING in App_Views.sql.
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
