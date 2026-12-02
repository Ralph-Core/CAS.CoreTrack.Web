namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.Templates - a Word template file name from the old portal. Mapped but unused: CoreTrack renders the PDF
/// itself. IsActive = available (ADR 0002). CreatedBy / CreatedAt only.
/// </summary>
public class OvrTemplate
{
	public int TemplateId { get; set; }
	public string TemplateName { get; set; } = null!;
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
}
