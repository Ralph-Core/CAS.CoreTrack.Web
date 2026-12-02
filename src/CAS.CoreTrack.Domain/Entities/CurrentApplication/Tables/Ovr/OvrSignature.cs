namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.Signatures - one row per signer of the report. Role is 'Supervisor' or 'Employee' (CK_Signatures_Role).
/// No IsDeleted, so UQ_Signatures_Report_Role is not filtered. SignedAt is set by the service (IRecordLifecycle),
/// never by the GETDATE() default. The Application layer adapts this row to ISignature (as for PIP).
/// </summary>
public class OvrSignature
{
	public int SignatureId { get; set; }
	public int ReportId { get; set; }

	// Signer
	public string Role { get; set; } = null!;
	public int? SignedByEmployeeId { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public OvrViolationReport Report { get; set; } = null!;
}
