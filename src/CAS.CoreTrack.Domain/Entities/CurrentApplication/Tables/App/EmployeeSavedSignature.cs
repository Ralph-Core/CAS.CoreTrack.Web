namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>
/// app.EmployeeSavedSignatures - reusable signatures an employee picks from (max 3 active,
/// enforced in the service). No CreatedBy / UpdatedBy columns, so no IAuditableRecord;
/// CreatedAt is set by the service from IDateTimeProvider (D6).
/// </summary>
public class EmployeeSavedSignature
{
	public int SavedSignatureId { get; set; }
	public int EmployeeId { get; set; }
	/// <summary>Base64 data URL.</summary>
	public string Signature { get; set; } = null!;
	public bool IsDeleted { get; set; }
	public DateTime CreatedAt { get; set; }
	public DateTime? DeletedAt { get; set; }
}
