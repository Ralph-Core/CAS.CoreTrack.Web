using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.WeeklyCheckInLogs - one weekly check-in on a PIP. EmployeeId is the PIP's subject and ManagerId the caller
/// who added it (both server-set). The evaluation and check-in dates are DATETIME at midnight. CreatedBy holds the
/// HRIS EmployeeId for new rows (ADR 0010); migrated rows hold old USER ids. IsDeleted = not available (ADR 0002).
/// UpdatedAt is the EF concurrency token (Plan 05 ruling R2). (WeeklyCheckInId, SessionId) is an alternate key,
/// the target of the composite FK from the objective notes.
/// </summary>
public class PipWeeklyCheckIn : IAuditableRecord
{
	public int WeeklyCheckInId { get; set; }
	public int SessionId { get; set; }

	// People
	public int? EmployeeId { get; set; }
	public int? ManagerId { get; set; }

	// Dates
	public DateTime? EvaluationStart { get; set; }
	public DateTime? EvaluationEnd { get; set; }
	public DateTime? CheckInDate { get; set; }
	public DateTime? WeeklyCheckoutDate { get; set; }

	// Audit
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public PipSession Session { get; set; } = null!;
	public ICollection<PipCheckInSignature> Signatures { get; set; } = new List<PipCheckInSignature>();
	public ICollection<PipObjectiveRecord> ObjectiveRecords { get; set; } = new List<PipObjectiveRecord>();
}
