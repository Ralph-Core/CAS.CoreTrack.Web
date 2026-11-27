namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.WeeklyCheckInSignatures - one row per signer of a check-in. Role is 'Manager' or 'Employee'
/// (CK_WeeklyCheckInSignatures_Role). No IsDeleted, so the unique constraint is not filtered. SignedAt is set by
/// the service (D6), never by the GETDATE() default.
/// </summary>
public class PipCheckInSignature
{
	public int WeeklyCheckInSignatureId { get; set; }
	public int WeeklyCheckInId { get; set; }

	// Signer
	public string Role { get; set; } = null!;
	public int? SignedByEmployeeId { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public PipWeeklyCheckIn CheckIn { get; set; } = null!;
}
