namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.DepartmentItemMap - department-specific checkboxes: an item with no rows shows for every department, an
/// item with rows only for those departments (empty map = everything, BR-SIG-009). No audit columns. No FK on
/// DepartmentId: department data lives outside cch (cross-schema pass).
/// </summary>
public class CoachingDepartmentItemMap
{
	public int MapId { get; set; }
	public int DepartmentId { get; set; }
	public int CoachingItemId { get; set; }

	public CoachingItem Item { get; set; } = null!;
}
