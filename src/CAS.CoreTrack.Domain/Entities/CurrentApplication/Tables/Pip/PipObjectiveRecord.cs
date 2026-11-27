using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.ReviewObjectiveRecords - the note for one objective on one check-in (unique on WeeklyCheckInId +
/// ObjectiveId). (WeeklyCheckInId, SessionId) is a composite FK to the check-in so a note cannot sit on a check-in
/// of another PIP. ObjectiveName is the snapshot of the objective name at save, so a rename does not change
/// printed check-ins. Notes is sanitised rich text.
/// </summary>
public class PipObjectiveRecord : IAuditableRecord
{
	public int ObjectiveRecordId { get; set; }
	public int SessionId { get; set; }
	public int WeeklyCheckInId { get; set; }

	// Objective (+ name snapshot)
	public int ObjectiveId { get; set; }
	public string? ObjectiveName { get; set; }
	public string? Notes { get; set; }

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public PipSession Session { get; set; } = null!;
	public PipWeeklyCheckIn CheckIn { get; set; } = null!;
	public PipReviewObjective Objective { get; set; } = null!;
}
