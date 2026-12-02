namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.SanctionRecords - one row per chosen sanction per report (UQ_SanctionRecords_Report_Sanction). SanctionName
/// is a snapshot taken at save. CreatedBy / CreatedAt are set by the service; no UpdatedBy / UpdatedAt.
/// </summary>
public class OvrSanctionRecord
{
	public int SanctionRecordId { get; set; }
	public int ReportId { get; set; }

	// Sanction (+ name snapshot)
	public int SanctionTypeId { get; set; }
	public string? SanctionName { get; set; }

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }

	public OvrViolationReport Report { get; set; } = null!;
	public OvrSanctionType SanctionType { get; set; } = null!;
}
