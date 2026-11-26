namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.ItemRecords - one row per ticked checkbox per log (unique on CoachingId + CoachingCategoryId +
/// CoachingItemId). CoachingCategoryId is kept so the tick stays unambiguous when an item is shared across
/// categories. Specifics holds the "Others" text. CreatedBy / CreatedAt are set by the service (D6); no
/// UpdatedBy / UpdatedAt.
/// </summary>
public class CoachingItemRecord
{
	public int CoachingItemRecordId { get; set; }
	public int CoachingId { get; set; }

	// Selected checkbox
	public int CoachingCategoryId { get; set; }
	public int CoachingItemId { get; set; }
	public string? Specifics { get; set; }

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }

	public CoachingSession Session { get; set; } = null!;
	public CoachingCategory Category { get; set; } = null!;
	public CoachingItem Item { get; set; } = null!;
}
