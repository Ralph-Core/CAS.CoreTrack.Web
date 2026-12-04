namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;

/// <summary>
/// fmg.ActivityLog - one row per file or folder action (CK_ActivityLog_Action; exactly one of FileId / FolderId,
/// CK_ActivityLog_OneTarget). ActivityId is BIGINT. PerformedBy is the HRIS id; PerformedAt is set by the service
/// (D6), never by the GETDATE() default. Not an IAuditableRecord (no CreatedBy / CreatedAt columns).
/// </summary>
public class FileManagerActivity
{
	public long ActivityId { get; set; }

	// Target (exactly one)
	public int? FileId { get; set; }
	public int? FolderId { get; set; }

	// Action
	public string Action { get; set; } = null!;
	public string? OldValue { get; set; }
	public string? NewValue { get; set; }

	// Who / when
	public int PerformedBy { get; set; }
	public DateTime PerformedAt { get; set; }

	public FileManagerFile? File { get; set; }
	public FileManagerFolder? Folder { get; set; }
}
