using CAS.SystemTemplate.Domain.Common;

namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class Category : BaseEntity, IAuditableEntity
{
	public string Name { get; set; } = null!;
	public string? Description { get; set; }
	public bool IsActive { get; set; } = true;

	public DateTime CreatedAt { get; set; }
	public string? CreatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
	public string? UpdatedBy { get; set; }

	public ICollection<Item> Items { get; set; } = [];
}