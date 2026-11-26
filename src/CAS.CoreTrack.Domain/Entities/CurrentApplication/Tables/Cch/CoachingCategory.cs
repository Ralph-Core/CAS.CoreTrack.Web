using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.Categories - a section header of the coaching form (FTC, OPC, HRV, PIP). IsActive = available (ADR 0002):
/// a retired category leaves new forms but stays on the logs that used it.
/// </summary>
public class CoachingCategory : IAuditableRecord
{
	public int CoachingCategoryId { get; set; }

	// Identity
	public string CategoryCode { get; set; } = null!;
	public string CategoryName { get; set; } = null!;
	public string? Description { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<CoachingItem> Items { get; set; } = new List<CoachingItem>();
	public ICollection<CoachingCategoryItemMap> ItemMaps { get; set; } = new List<CoachingCategoryItemMap>();
}
