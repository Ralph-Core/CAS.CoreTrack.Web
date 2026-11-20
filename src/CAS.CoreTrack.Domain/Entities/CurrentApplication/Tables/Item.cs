using CAS.CoreTrack.Domain.Common;
using CAS.CoreTrack.Domain.Enums;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables;

/// <summary>Template sample. IAuditableRecord (INT ids) since ADR 0005 merged the audit interfaces; the
/// template's dbo table still has NVARCHAR created_by / updated_by until Task 12 removes the module.</summary>
public class Item : BaseEntity, IAuditableRecord
{
	public string Name { get; set; } = null!;
	public string? Description { get; set; }
	public int CategoryId { get; set; }
	public decimal UnitPrice { get; set; }
	public int Quantity { get; set; }
	public ItemStatus Status { get; set; } = ItemStatus.Draft;
	public bool IsActive { get; set; } = true;

	public DateTime CreatedAt { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
	public int? UpdatedBy { get; set; }

	public Category Category { get; set; } = null!;
}