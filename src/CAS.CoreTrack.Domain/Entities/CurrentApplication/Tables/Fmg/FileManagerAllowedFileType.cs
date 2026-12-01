using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;

/// <summary>
/// fmg.AllowedFileTypes - the extensions File Manager accepts (Extension starts with a dot, unique). AllowInlineView
/// only says a type MAY open in the browser; the code allow-list decides (BR-FMG-004). MaxSizeMb can only lower the
/// purpose limit. IsActive = available (ADR 0002).
/// </summary>
public class FileManagerAllowedFileType : IAuditableRecord
{
	public int FileTypeId { get; set; }

	// Type
	public string Extension { get; set; } = null!;
	public string ContentType { get; set; } = null!;
	public string Category { get; set; } = null!;

	// Rules
	public bool AllowInlineView { get; set; }
	public int? MaxSizeMb { get; set; }
	public bool IsActive { get; set; } = true;

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<FileManagerFile> Files { get; set; } = new List<FileManagerFile>();
}
