using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>
/// pev.Templates - an evaluation form. Once an evaluation uses a template, copy it to a new template
/// instead of editing it in place; evaluations keep their own weights and label (BR-PEV-008).
/// IsActive = available (ADR 0002).
/// </summary>
public class EvaluationTemplate : IAuditableRecord
{
	public int TemplateId { get; set; }
	public string TemplateName { get; set; } = null!;
	public string? Description { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<EvaluationSection> Sections { get; set; } = new List<EvaluationSection>();
	public ICollection<EvaluationRatingScale> RatingScales { get; set; } = new List<EvaluationRatingScale>();
	public ICollection<DepartmentTemplateMap> DepartmentTemplateMaps { get; set; } = new List<DepartmentTemplateMap>();
	public ICollection<Evaluation> Evaluations { get; set; } = new List<Evaluation>();
}
