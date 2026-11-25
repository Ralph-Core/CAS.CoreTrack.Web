namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>
/// pev.DepartmentTemplateMap - which template a department uses. No audit columns. No FK on
/// DepartmentId: department data lives outside pev. With no row (or an inactive template) the
/// default template applies (BR-PEV-009).
/// </summary>
public class DepartmentTemplateMap
{
	public int MapId { get; set; }
	public int DepartmentId { get; set; }
	public int TemplateId { get; set; }

	public EvaluationTemplate Template { get; set; } = null!;
}
