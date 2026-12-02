namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.OffenseRecords - one row per ticked policy violation per report (UQ_OffenseRecords_Report_OffenseItem).
/// OffenseName, OffenseLevelId and OffenseLevelName are snapshots taken at save. Specifics holds the "Others"
/// text. CreatedBy / CreatedAt are set by the service; no UpdatedBy / UpdatedAt.
/// </summary>
public class OvrOffenseRecord
{
	public int OffenseRecordId { get; set; }
	public int ReportId { get; set; }

	// Offense item (+ snapshots)
	public int OffenseItemId { get; set; }
	public string? OffenseName { get; set; }
	public int? OffenseLevelId { get; set; }
	public string? OffenseLevelName { get; set; }
	public string? Specifics { get; set; }

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }

	public OvrViolationReport Report { get; set; } = null!;
	public OvrOffenseItem OffenseItem { get; set; } = null!;
	public OvrOffenseLevel? OffenseLevel { get; set; }
}
