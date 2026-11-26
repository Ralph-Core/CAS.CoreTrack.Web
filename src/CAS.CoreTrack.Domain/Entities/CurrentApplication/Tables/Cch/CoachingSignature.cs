namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.Signatures - one row per signer. No IsDeleted column (every row is live), so the unique index on
/// (CoachingId, Role) is not filtered. No CreatedBy / CreatedAt: SignedAt is set by the service from
/// IDateTimeProvider (D6), never by the GETDATE() default. The table has no CHECK on Role.
/// </summary>
public class CoachingSignature
{
	public int CoachingSignatureId { get; set; }
	public int CoachingId { get; set; }

	// Signer
	/// <summary>'supervisor' or 'employee' (lowercase, as migrated).</summary>
	public string Role { get; set; } = null!;
	public int SignedByEmployeeId { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public CoachingSession Session { get; set; } = null!;
}
