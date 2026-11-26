using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.Items - a checkbox on the coaching form. "Others" is an item with RequiresExplanation = 1; its text is
/// saved in cch.ItemRecords.Specifics. CoachingCategoryId is the owning category (a category with no
/// CategoryItemMap rows falls back to it). IsActive = available (ADR 0002).
/// </summary>
public class CoachingItem : IAuditableRecord
{
	public int CoachingItemId { get; set; }
	public int? CoachingCategoryId { get; set; }

	// Identity
	public string ItemCode { get; set; } = null!;
	public string ItemName { get; set; } = null!;
	public string? Description { get; set; }
	public bool RequiresExplanation { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public CoachingCategory? Category { get; set; }
	public ICollection<CoachingCategoryItemMap> CategoryMaps { get; set; } = new List<CoachingCategoryItemMap>();
	public ICollection<CoachingDepartmentItemMap> DepartmentMaps { get; set; } = new List<CoachingDepartmentItemMap>();
}
