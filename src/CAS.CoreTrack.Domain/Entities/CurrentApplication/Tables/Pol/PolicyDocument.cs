using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

/// <summary>
/// pol.Documents - a policy document (.docx template). FileName is the original upload name (display / download
/// base); StoredFileName is the unique name in the file store (Manual/pol_align_1_StoredFileName.sql), NULL for a
/// migrated document whose file has not been copied yet. CreatedBy is INT NOT NULL in the table (required in the
/// mapping); the property is int? only because IAuditableRecord declares it, and holds the creator's EMPLOYEE id.
/// IsDeleted = not available on the frontend (ADR 0002); a delete keeps the file, the rows and the signatures.
/// No concurrency token: nothing edits the row except delete (Plan 06 R8).
/// </summary>
public class PolicyDocument : IAuditableRecord
{
	public int DocumentId { get; set; }

	// Document
	public string DocumentName { get; set; } = null!;
	public string FileName { get; set; } = null!;
	public string? StoredFileName { get; set; }

	// Audit
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<PolicyDocumentRoleMap> RoleMaps { get; set; } = new List<PolicyDocumentRoleMap>();
	public ICollection<PolicyDocumentPermission> Permissions { get; set; } = new List<PolicyDocumentPermission>();
	public ICollection<PolicyAcknowledgment> Acknowledgments { get; set; } = new List<PolicyAcknowledgment>();
	public ICollection<PolicyManagementSignature> ManagementSignatures { get; set; } = new List<PolicyManagementSignature>();
	public ICollection<PolicyEmployeeAdminSignature> EmployeeAdminSignatures { get; set; } = new List<PolicyEmployeeAdminSignature>();
}
