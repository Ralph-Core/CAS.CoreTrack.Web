namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>
/// app.UserAccessTypeMenus - which access types see which menu. The table has CreatedBy and
/// CreatedAt only (no UpdatedBy / UpdatedAt), so it does not implement IAuditableRecord;
/// CreatedAt comes from the column default.
/// </summary>
public class UserAccessTypeMenu
{
	public int UserAccessTypeMenuId { get; set; }
	public int UserAccessTypeId { get; set; }
	public int MenuId { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }

	public UserAccessType UserAccessType { get; set; } = null!;
	public SystemMenu Menu { get; set; } = null!;
}
