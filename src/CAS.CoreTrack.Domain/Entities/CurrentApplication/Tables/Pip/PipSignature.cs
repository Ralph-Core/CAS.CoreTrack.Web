namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.Signatures - one row per signer of the PIP. Role is 'Supervisor' or 'Employee' (CK_Signatures_Role). No
/// IsDeleted, so UQ_Signatures_Session_Role is not filtered. SignedAt is set by the service (D6), never by the
/// GETDATE() default.
/// </summary>
public class PipSignature
{
	public int SignatureId { get; set; }
	public int SessionId { get; set; }

	// Signer
	public string Role { get; set; } = null!;
	public int? SignedByEmployeeId { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public PipSession Session { get; set; } = null!;
}
