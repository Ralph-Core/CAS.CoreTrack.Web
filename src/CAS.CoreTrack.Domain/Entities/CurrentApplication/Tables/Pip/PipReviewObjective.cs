using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.ReviewObjectives - an objective reviewed at every weekly check-in. IsActive = available (ADR 0002).
/// The check-in notes snapshot ObjectiveName (PipObjectiveRecord), so a rename or retirement does not change
/// printed check-ins.
/// </summary>
public class PipReviewObjective : IAuditableRecord
{
	public int ObjectiveId { get; set; }

	// Identity
	public string ObjectiveName { get; set; } = null!;
	public string? Description { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
}
