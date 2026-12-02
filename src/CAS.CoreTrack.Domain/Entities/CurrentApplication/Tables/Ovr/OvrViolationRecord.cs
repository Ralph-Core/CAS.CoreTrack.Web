namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.ViolationRecords - one row per ticked violation per report (UQ_ViolationRecords_Report_Violation).
/// ViolationName is a snapshot taken at save so a signed OVR prints what was signed. Specifics holds the "Others"
/// text. CreatedBy (INT NOT NULL, the creator's employee id) / CreatedAt are set by the service; no UpdatedBy /
/// UpdatedAt, so the entity does not implement IAuditableRecord.
/// </summary>
public class OvrViolationRecord
{
	public int ViolationRecordId { get; set; }
	public int ReportId { get; set; }

	// Violation (+ name snapshot)
	public int ViolationTypeId { get; set; }
	public string? ViolationName { get; set; }
	public string? Specifics { get; set; }

	public int CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }

	public OvrViolationReport Report { get; set; } = null!;
	public OvrViolationType ViolationType { get; set; } = null!;
}
