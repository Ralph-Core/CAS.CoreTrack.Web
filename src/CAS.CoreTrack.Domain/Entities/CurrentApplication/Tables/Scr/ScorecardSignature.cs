namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

/// <summary>
/// scr.Signatures - one row per signer. No CreatedBy / CreatedAt: SignedAt is the time and is
/// set by the service from IDateTimeProvider (D6), never by the GETDATE() default. The table has no
/// CHECK on Role.
/// </summary>
public class ScorecardSignature
{
	public int ScorecardSignatureId { get; set; }
	public int ScorecardId { get; set; }

	// Signer
	/// <summary>'supervisor' or 'employee' (lowercase, as migrated).</summary>
	public string Role { get; set; } = null!;
	public int SignedByEmployeeId { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public bool IsDeleted { get; set; }

	public Scorecard Scorecard { get; set; } = null!;
}
