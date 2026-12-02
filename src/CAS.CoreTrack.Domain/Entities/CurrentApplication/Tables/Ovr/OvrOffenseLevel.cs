using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.OffenseLevels - the OFFENSE LEVEL checkboxes (Moderate, Serious, ZTP). OffenseLevelCode is unique.
/// IsActive = available on the frontend (ADR 0002).
/// </summary>
public class OvrOffenseLevel : IAuditableRecord
{
	public int OffenseLevelId { get; set; }

	// Identity
	public string OffenseLevelCode { get; set; } = null!;
	public string OffenseLevelName { get; set; } = null!;

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
}
