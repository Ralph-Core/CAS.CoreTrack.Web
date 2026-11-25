namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>
/// pev.Responses - one score per criterion per evaluation (unique on EvaluationId + CriterionId).
/// SectionId and SectionPercentage are copied from the template when scored, so a template edit never
/// moves a saved score (BR-PEV-008). CreatedAt / UpdatedAt are set by the service (D6). No *By columns.
/// </summary>
public class EvaluationResponse
{
	public int EvaluationResponseId { get; set; }
	public int EvaluationId { get; set; }

	// Criterion and its section weight at the time of scoring
	public int SectionId { get; set; }
	/// <summary>Weight snapshot, DECIMAL(5,2).</summary>
	public decimal SectionPercentage { get; set; }
	public int CriterionId { get; set; }

	// Score (DECIMAL(4,2), CK_Responses_Score: not below 0; the 0..5 upper bound is a service rule)
	public decimal Score { get; set; }
	public string? Comment { get; set; }

	public DateTime CreatedAt { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public Evaluation Evaluation { get; set; } = null!;
	public EvaluationSection Section { get; set; } = null!;
	public EvaluationCriterion Criterion { get; set; } = null!;
}
