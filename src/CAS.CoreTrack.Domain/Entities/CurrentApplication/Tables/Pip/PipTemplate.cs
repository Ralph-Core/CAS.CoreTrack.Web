namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.Templates - a Word template file name from the old portal. Mapped but unused: CoreTrack renders the PDF
/// itself (Plan 05 ruling R14). IsActive = available (ADR 0002). CreatedBy / CreatedAt only.
/// </summary>
public class PipTemplate
{
	public int TemplateId { get; set; }
	public string TemplateName { get; set; } = null!;
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
}
