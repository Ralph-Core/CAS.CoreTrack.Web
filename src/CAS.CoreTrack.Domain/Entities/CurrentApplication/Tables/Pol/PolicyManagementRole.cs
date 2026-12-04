using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

/// <summary>
/// pol.ManagementRoles - a management signer a policy document can require (seeded: 'Management'). TemplatePlaceholder
/// is the token stamped in the .docx (e.g. {ManagementSignature}). IsActive = available (ADR 0002). CreatedBy is
/// nullable here (seed rows); the property holds the creator's EMPLOYEE id.
/// </summary>
public class PolicyManagementRole : IAuditableRecord
{
	public int ManagementRoleId { get; set; }

	// Identity
	public string RoleCode { get; set; } = null!;
	public string RoleLabel { get; set; } = null!;
	public string TemplatePlaceholder { get; set; } = null!;

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<PolicyDocumentRoleMap> DocumentMaps { get; set; } = new List<PolicyDocumentRoleMap>();
	public ICollection<PolicyManagementSignature> Signatures { get; set; } = new List<PolicyManagementSignature>();
}
