namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

/// <summary>
/// A capability this application recognises. The <see cref="Name"/> string is the
/// contract shared by [HasPermission] on the server and usePermission on the client —
/// all three must spell it the same way, though comparison is case-insensitive.
/// </summary>
public class Permission
{
	public int Id { get; set; }
	public string Name { get; set; } = null!;
	public string? Description { get; set; }
	public bool IsActive { get; set; }
	public ICollection<UserAccessTypePermission> UserAccessTypePermissions { get; set; } = [];
}
