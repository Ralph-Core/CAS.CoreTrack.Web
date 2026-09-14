namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

/// <summary>Grants one <see cref="Permission"/> to one role, which every user holding
/// that role inherits through their user_access row.</summary>
public class UserAccessTypePermission
{
	public int Id { get; set; }
	public int UserAccessTypeId { get; set; }
	public int PermissionId { get; set; }
	public bool IsActive { get; set; }
	public UserAccessType UserAccessType { get; set; } = null!;
	public Permission Permission { get; set; } = null!;
}
