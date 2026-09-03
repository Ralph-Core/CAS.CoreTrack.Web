namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class SystemMenu
{
	public int Id { get; set; }
	public int UserAccessTypeId { get; set; }
	public string MenuName { get; set; } = null!;
	public string MenuPath { get; set; } = null!;
	public string? MenuIcon { get; set; }
	public int? ParentId { get; set; }
	public bool? IsParent { get; set; }
	public bool? IsSubParent { get; set; }
	public int? OrderBy { get; set; }
	public UserAccessType UserAccessType { get; set; } = null!;
}