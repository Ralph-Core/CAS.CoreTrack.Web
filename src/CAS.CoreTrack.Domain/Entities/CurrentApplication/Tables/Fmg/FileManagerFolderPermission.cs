using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;

/// <summary>
/// fmg.FolderPermissions - per-folder access rows (department / team / employee, as pol.DocumentPermissions).
/// Mapped but unused: no rows = everyone with the module permission (BR-SIG-009). ScopeLevel is a persisted
/// computed column, read-only. DepartmentId, TeamId and EmployeeId are HRIS ids with no FK.
/// </summary>
public class FileManagerFolderPermission : IAuditableRecord
{
	public int PermissionId { get; set; }
	public int FolderId { get; set; }

	// Target
	public int DepartmentId { get; set; }
	public int? TeamId { get; set; }
	public int? EmployeeId { get; set; }
	/// <summary>Computed by the database: 'EMPLOYEE', 'TEAM' or 'DEPARTMENT'. Read-only.</summary>
	public string ScopeLevel { get; set; } = null!;

	// Rights
	public bool CanView { get; set; } = true;
	public bool CanUpload { get; set; }
	public bool CanEdit { get; set; }
	public bool CanDelete { get; set; }

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public FileManagerFolder Folder { get; set; } = null!;
}
