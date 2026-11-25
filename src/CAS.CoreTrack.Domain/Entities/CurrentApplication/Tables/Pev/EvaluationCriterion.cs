using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>pev.Criteria - one scored line of a section.</summary>
public class EvaluationCriterion : IAuditableRecord
{
	public int CriterionId { get; set; }
	public int SectionId { get; set; }

	// Identity
	public string CriterionName { get; set; } = null!;
	public string? Description { get; set; }

	// Display
	public int DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public EvaluationSection Section { get; set; } = null!;
}
