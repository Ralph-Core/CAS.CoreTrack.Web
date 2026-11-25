namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>
/// pev.Signatures - one row per signer. No IsDeleted column (every row is live), so the unique index on
/// (EvaluationId, Role) is not filtered. No CreatedBy / CreatedAt: SignedAt is set by the service from
/// IDateTimeProvider (D6), never by the GETDATE() default. The table has no CHECK on Role.
/// </summary>
public class EvaluationSignature
{
	public int EvaluationSignatureId { get; set; }
	public int EvaluationId { get; set; }

	// Signer
	/// <summary>'supervisor' or 'employee' (lowercase, as migrated).</summary>
	public string Role { get; set; } = null!;
	public int SignedByEmployeeId { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public Evaluation Evaluation { get; set; } = null!;
}
