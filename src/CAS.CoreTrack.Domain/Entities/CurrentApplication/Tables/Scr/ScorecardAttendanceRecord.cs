namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

/// <summary>
/// scr.AttendanceRecords - frozen ABSENT / LATE / UNDERTIME rows for the scorecard period. CreatedAt
/// is set by the service (D6). No CreatedBy column, so no IAuditableRecord.
/// </summary>
public class ScorecardAttendanceRecord
{
	public int AttendanceRecordId { get; set; }
	public int ScorecardId { get; set; }

	// Shift
	public DateOnly ShiftDate { get; set; }
	public DateTime? ShiftStart { get; set; }
	public DateTime? ShiftEnd { get; set; }

	// Actual
	public DateTime? ClockIn { get; set; }
	public DateTime? ClockOut { get; set; }

	// Result
	/// <summary>One of <see cref="ScorecardAttendanceRemarks"/> (CK_AttendanceRecords_AttendanceRemarks).</summary>
	public string AttendanceRemarks { get; set; } = null!;
	public TimeSpan? Late { get; set; }
	public TimeSpan? Undertime { get; set; }

	public DateTime CreatedAt { get; set; }

	public Scorecard Scorecard { get; set; } = null!;
}

/// <summary>The values CK_AttendanceRecords_AttendanceRemarks allows. Add here and to the CHECK together.</summary>
public static class ScorecardAttendanceRemarks
{
	public const string Absent = "ABSENT";
	public const string Late = "LATE";
	public const string Undertime = "UNDERTIME";
}
