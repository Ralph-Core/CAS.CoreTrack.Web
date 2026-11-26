namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.Templates - a coaching document the print dialog offers (a name; the PDF is rendered by CoreTrack, no
/// template file is served, ruling R12). IsActive = available (ADR 0002). CreatedBy / CreatedAt only.
/// </summary>
public class CoachingTemplate
{
	public int TemplateId { get; set; }
	public string FileName { get; set; } = null!;
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
}
