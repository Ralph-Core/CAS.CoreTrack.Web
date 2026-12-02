using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.ViolationTypes - the VIOLATION checkboxes (Ops House Rules, Training COC, ...), maintained in OVR settings
/// (BR-OVR-006). ViolationTypeCode is unique (UQ_ViolationTypes_ViolationTypeCode, not filtered: the table declares
/// a plain constraint). IsActive = available on the frontend (ADR 0002). RequiresExplanation = "Others (pls specify)".
/// </summary>
public class OvrViolationType : IAuditableRecord
{
	public int ViolationTypeId { get; set; }

	// Identity
	public string ViolationTypeCode { get; set; } = null!;
	public string ViolationName { get; set; } = null!;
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

	public ICollection<OvrViolationOffenseLevelMap> LevelMaps { get; set; } = new List<OvrViolationOffenseLevelMap>();
}
