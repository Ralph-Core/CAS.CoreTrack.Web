using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;

/// <summary>
/// fmg.Folders - a folder; ParentFolderId NULL = top level (self reference, CK_Folders_NotOwnParent). IsDeleted =
/// in the Trash; a folder delete stamps the folder and its live descendants with the same DeletedAt (Plan 06 R16).
/// CreatedBy is INT NOT NULL (required in the mapping); the property holds the creator's EMPLOYEE id.
/// </summary>
public class FileManagerFolder : IAuditableRecord
{
	public int FolderId { get; set; }
	public int? ParentFolderId { get; set; }

	// Folder
	public string FolderName { get; set; } = null!;
	public string? Description { get; set; }

	// Trash
	public bool IsDeleted { get; set; }
	public int? DeletedBy { get; set; }
	public DateTime? DeletedAt { get; set; }

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public FileManagerFolder? ParentFolder { get; set; }
	public ICollection<FileManagerFolder> Children { get; set; } = new List<FileManagerFolder>();
	public ICollection<FileManagerFile> Files { get; set; } = new List<FileManagerFile>();
	public ICollection<FileManagerFolderPermission> Permissions { get; set; } = new List<FileManagerFolderPermission>();
}
