namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.CategoryItemMap - lets one item appear under several categories. No audit columns. A category with no
/// rows here falls back to cch.Items.CoachingCategoryId (ruling R7). DisplayOrder is the item's order inside
/// that category.
/// </summary>
public class CoachingCategoryItemMap
{
	public int MapId { get; set; }
	public int CoachingCategoryId { get; set; }
	public int CoachingItemId { get; set; }
	public int? DisplayOrder { get; set; }

	public CoachingCategory Category { get; set; } = null!;
	public CoachingItem Item { get; set; } = null!;
}
