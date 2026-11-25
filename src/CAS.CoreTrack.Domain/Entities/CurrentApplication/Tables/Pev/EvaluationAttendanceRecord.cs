using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>
/// pev.AttendanceRecords - frozen ABSENT / LATE / UNDERTIME rows for the evaluation period. CreatedAt is
/// set by the service (D6). No CreatedBy column. AttendanceRemarks takes the values of
/// <see cref="ScorecardAttendanceRemarks"/> (same CHECK as scr.AttendanceRecords).
/// </summary>
public class EvaluationAttendanceRecord
{
	public int AttendanceRecordId { get; set; }
	public int EvaluationId { get; set; }

	// Shift
	public DateOnly ShiftDate { get; set; }
	public DateTime? ShiftStart { get; set; }
	public DateTime? ShiftEnd { get; set; }

	// Actual
	public DateTime? ClockIn { get; set; }
	public DateTime? ClockOut { get; set; }

	// Result
	public string AttendanceRemarks { get; set; } = null!;
	public TimeSpan? Late { get; set; }
	public TimeSpan? Undertime { get; set; }

	public DateTime CreatedAt { get; set; }

	public Evaluation Evaluation { get; set; } = null!;
}
