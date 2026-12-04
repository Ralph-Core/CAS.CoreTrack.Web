namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;

/// <summary>
/// fmg.Files - a stored file. FileName is the original (cleaned) name, StoredFileName the unique name in the file
/// store (StoragePath = the purpose folder). Checksum is SHA-256, 64 hex characters (CHAR(64)). IsDeleted = in the
/// Trash; the row is KEPT after a purge (BR-SIG-007). UploadedBy / DeletedBy / UpdatedBy are HRIS ids. There is no
/// CreatedBy / CreatedAt (UploadedBy / UploadedAt instead), so this is not an IAuditableRecord: services set the
/// stamps (UploadedAt, DeletedAt and UpdatedAt from IDateTimeProvider, never the GETDATE() default).
/// </summary>
public class FileManagerFile
{
	public int FileId { get; set; }
	public int? FolderId { get; set; }

	// File
	public string FileName { get; set; } = null!;
	public string? Description { get; set; }
	public int? FileTypeId { get; set; }
	public string Extension { get; set; } = null!;
	public string ContentType { get; set; } = null!;
	public long SizeBytes { get; set; }
	/// <summary>SHA-256, 64 hex characters.</summary>
	public string? Checksum { get; set; }

	// Storage
	public string StoragePath { get; set; } = null!;
	public string StoredFileName { get; set; } = null!;

	// Upload
	public int UploadedBy { get; set; }
	public DateTime UploadedAt { get; set; }

	// Trash
	public bool IsDeleted { get; set; }
	public int? DeletedBy { get; set; }
	public DateTime? DeletedAt { get; set; }

	// Edit
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public FileManagerFolder? Folder { get; set; }
	public FileManagerAllowedFileType? FileType { get; set; }
	public ICollection<FileManagerActivity> Activities { get; set; } = new List<FileManagerActivity>();
}
