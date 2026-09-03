namespace CAS.SystemTemplate.Domain.Entities.SuperApplication;

public class CoreSystem
{
	public int SystemId { get; set; }
	public string SystemName { get; set; } = null!;
	public string? Description { get; set; }
	public string? SystemUrl { get; set; }
	public string? SystemIcon { get; set; }
	public string CreatedBy { get; set; } = null!;
	public DateTime CreatedDate { get; set; }
	public ICollection<CoreSystemAccess> CoreSystemAccesses { get; set; } = [];
}