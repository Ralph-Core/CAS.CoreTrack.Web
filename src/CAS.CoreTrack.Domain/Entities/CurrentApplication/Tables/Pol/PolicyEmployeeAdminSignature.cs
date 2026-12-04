namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

/// <summary>
/// pol.EmployeeAdminSignatures - the admin's "copy signature" on one employee's acknowledged copy (old "Sign Copy").
/// One ACTIVE row per document and employee (UX_EmployeeAdminSignatures_Document_Employee_Active); a re-sign
/// soft-deletes the old row and inserts a new one. Who-columns as PolicyManagementSignature. IsDeleted = superseded.
/// </summary>
public class PolicyEmployeeAdminSignature
{
	public int AdminSignatureId { get; set; }
	public int DocumentId { get; set; }
	/// <summary>The employee whose copy is signed (HRIS id, no FK).</summary>
	public int EmployeeId { get; set; }

	// Signer
	public int SignedByUserId { get; set; }
	public int? SignedByEmployeeId { get; set; }
	public string? SignedByName { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public bool IsDeleted { get; set; }

	public PolicyDocument Document { get; set; } = null!;
}
