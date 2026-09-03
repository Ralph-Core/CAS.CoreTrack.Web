namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class UserAccessType
{
	public int Id { get; set; }
	public string AccessType { get; set; } = null!;
	public bool IsActive { get; set; }
	public ICollection<SystemMenu> SystemMenus { get; set; } = [];
	public ICollection<UserAccess> UserAccesses { get; set; } = [];
}