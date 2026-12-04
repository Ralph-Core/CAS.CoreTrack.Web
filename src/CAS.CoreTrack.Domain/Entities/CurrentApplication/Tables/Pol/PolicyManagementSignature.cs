namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

/// <summary>
/// pol.ManagementSignatures - a management signer's signature of a document. One ACTIVE row per document and role
/// (UX_ManagementSignatures_Document_Role_Active); a re-sign soft-deletes the old row and inserts a new one
/// (BR-SIG-007). SignedByUserId is the signer's LOGIN user id (the column says User); SignedByEmployeeId is the HRIS
/// id (nullable); SignedByName is a snapshot. SignedAt is set by the service (D6). IsDeleted = superseded.
/// </summary>
public class PolicyManagementSignature
{
	public int ManagementSignatureId { get; set; }
	public int DocumentId { get; set; }
	public int ManagementRoleId { get; set; }

	// Signer
	public int SignedByUserId { get; set; }
	public int? SignedByEmployeeId { get; set; }
	public string? SignedByName { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public bool IsDeleted { get; set; }

	public PolicyDocument Document { get; set; } = null!;
	public PolicyManagementRole ManagementRole { get; set; } = null!;
}
