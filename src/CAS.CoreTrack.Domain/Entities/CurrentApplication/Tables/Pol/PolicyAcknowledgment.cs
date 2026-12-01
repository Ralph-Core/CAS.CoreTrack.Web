namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

/// <summary>
/// pol.Acknowledgments - an employee's acknowledgement of a document (one per document and employee,
/// UQ_Acknowledgments_Document_Employee, BR-POL-005). EmployeeId is the HRIS id with no FK. SignedAt is set by the
/// service (D6), never by the GETDATE() default.
/// </summary>
public class PolicyAcknowledgment
{
	public int AcknowledgmentId { get; set; }
	public int DocumentId { get; set; }
	public int EmployeeId { get; set; }

	// Signature
	/// <summary>Base64 data URL.</summary>
	public string EmployeeSignature { get; set; } = null!;
	public DateTime SignedAt { get; set; }

	public PolicyDocument Document { get; set; } = null!;
}
