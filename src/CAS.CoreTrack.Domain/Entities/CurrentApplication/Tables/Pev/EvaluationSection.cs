using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>pev.Sections - a weighted section of a template (Percentage 0-100, e.g. 30 / 35 / 35).</summary>
public class EvaluationSection : IAuditableRecord
{
	public int SectionId { get; set; }
	public int TemplateId { get; set; }

	// Identity
	public string Title { get; set; } = null!;
	public string? Description { get; set; }

	// Weight (DECIMAL(5,2), CK_Sections_Percentage 0..100)
	public decimal Percentage { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public EvaluationTemplate Template { get; set; } = null!;
	public ICollection<EvaluationCriterion> Criteria { get; set; } = new List<EvaluationCriterion>();
}
