using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>app.UserAccessTypePermissions - which permissions each access type has.</summary>
public class UserAccessTypePermission : IAuditableRecord
{
	public int UserAccessTypePermissionId { get; set; }
	public int UserAccessTypeId { get; set; }
	public int PermissionId { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public UserAccessType UserAccessType { get; set; } = null!;
	public Permission Permission { get; set; } = null!;
}
