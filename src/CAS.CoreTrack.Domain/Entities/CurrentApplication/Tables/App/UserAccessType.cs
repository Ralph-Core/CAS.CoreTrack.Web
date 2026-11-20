using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>app.UserAccessTypes - roles (Admin, OM, BPM, HR, DL, STL, TL, Agent).</summary>
public class UserAccessType : IAuditableRecord
{
	public int UserAccessTypeId { get; set; }
	public string AccessTypeCode { get; set; } = null!;
	public string AccessTypeName { get; set; } = null!;
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<UserAccess> UserAccesses { get; set; } = new List<UserAccess>();
	public ICollection<UserAccessTypePermission> UserAccessTypePermissions { get; set; } = new List<UserAccessTypePermission>();
	public ICollection<UserAccessTypeMenu> UserAccessTypeMenus { get; set; } = new List<UserAccessTypeMenu>();
}
