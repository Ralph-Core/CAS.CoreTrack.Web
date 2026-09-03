using CAS.SystemTemplate.Domain.Common;
using CAS.SystemTemplate.Domain.Enums;

namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class Item : BaseEntity, IAuditableEntity
{
	public string Name { get; set; } = null!;
	public string? Description { get; set; }
	public int CategoryId { get; set; }
	public decimal UnitPrice { get; set; }
	public int Quantity { get; set; }
	public ItemStatus Status { get; set; } = ItemStatus.Draft;
	public bool IsActive { get; set; } = true;

	public DateTime CreatedAt { get; set; }
	public string? CreatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
	public string? UpdatedBy { get; set; }

	public Category Category { get; set; } = null!;
}