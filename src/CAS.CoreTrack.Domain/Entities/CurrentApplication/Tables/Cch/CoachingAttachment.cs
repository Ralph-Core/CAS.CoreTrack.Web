using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.Attachments - a supporting PDF on a log (at most 5 live per log, ruling R3). Naming as fmg.Files:
/// FileName is the original name (display only), StoredFileName the unique name in the file store. IsDeleted =
/// removed from the log (the file is kept). CreatedBy is INT NOT NULL (required in the mapping).
/// </summary>
public class CoachingAttachment : IAuditableRecord
{
	public int CoachingAttachmentId { get; set; }
	public int CoachingId { get; set; }

	// File
	public string FileName { get; set; } = null!;
	public string StoredFileName { get; set; } = null!;
	public string ContentType { get; set; } = null!;
	public long SizeBytes { get; set; }
	/// <summary>SHA-256, 64 hex characters.</summary>
	public string? Checksum { get; set; }

	// Audit
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public CoachingSession Session { get; set; } = null!;
}
