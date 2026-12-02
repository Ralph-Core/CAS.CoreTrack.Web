using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.OffenseItems - the POLICY VIOLATION checkboxes under a violation + level (e.g. Sleeping on Duty).
/// ViolationTypeId and OffenseLevelId are nullable in the table; when both are set they must be a pair in
/// ViolationOffenseLevelMap (composite FK_OffenseItems_ViolationOffenseLevelMap; a NULL on either side skips the
/// check). OffenseCode is unique within (violation, level) (UQ_OffenseItems_Violation_Level_Code). IsActive =
/// available on the frontend (ADR 0002).
/// </summary>
public class OvrOffenseItem : IAuditableRecord
{
	public int OffenseItemId { get; set; }

	// Where it appears
	public int? ViolationTypeId { get; set; }
	public int? OffenseLevelId { get; set; }

	// Identity
	public string OffenseCode { get; set; } = null!;
	public string OffenseName { get; set; } = null!;
	public string? Description { get; set; }
	public bool RequiresExplanation { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public OvrViolationType? ViolationType { get; set; }
	public OvrOffenseLevel? OffenseLevel { get; set; }
	public OvrViolationOffenseLevelMap? LevelMap { get; set; }
}
