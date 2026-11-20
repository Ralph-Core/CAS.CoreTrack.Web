using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>app.SystemMenus - each menu once; tree via ParentMenuId.</summary>
public class SystemMenu : IAuditableRecord
{
	public int MenuId { get; set; }
	public int? ParentMenuId { get; set; }
	public string MenuName { get; set; } = null!;
	public string MenuPath { get; set; } = null!;
	public string? MenuIcon { get; set; }
	public bool IsParent { get; set; }
	public bool IsSubParent { get; set; }
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public SystemMenu? ParentMenu { get; set; }
	public ICollection<SystemMenu> Children { get; set; } = new List<SystemMenu>();
	public ICollection<UserAccessTypeMenu> UserAccessTypeMenus { get; set; } = new List<UserAccessTypeMenu>();
}
