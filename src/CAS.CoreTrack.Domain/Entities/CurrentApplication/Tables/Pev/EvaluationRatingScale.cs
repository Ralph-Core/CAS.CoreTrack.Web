using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>
/// pev.RatingScales - a rating band. The band is the one with the highest MinScoreInclusive the
/// rounded overall reaches (BR-PEV-004); MaxScoreInclusive is for display only. TemplateId NULL = the
/// band applies to every template.
/// </summary>
public class EvaluationRatingScale : IAuditableRecord
{
	public int RatingId { get; set; }
	public int? TemplateId { get; set; }

	// Band
	public string Label { get; set; } = null!;
	public decimal MinScoreInclusive { get; set; }
	public decimal? MaxScoreInclusive { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public EvaluationTemplate? Template { get; set; }
}
