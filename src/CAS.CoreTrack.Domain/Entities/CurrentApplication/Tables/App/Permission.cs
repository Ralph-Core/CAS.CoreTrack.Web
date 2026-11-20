using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>app.Permissions - the catalog [HasPermission("...")] checks against.</summary>
public class Permission : IAuditableRecord
{
	public int PermissionId { get; set; }
	public string PermissionCode { get; set; } = null!;
	public string? Description { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<UserAccessTypePermission> UserAccessTypePermissions { get; set; } = new List<UserAccessTypePermission>();
}
