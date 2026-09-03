namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class AuditLog
{
	public int Id { get; set; }
	public int? UserId { get; set; }
	public string Action { get; set; } = null!;
	public string EntityName { get; set; } = null!;
	public int? EntityId { get; set; }
	public string? OldValueJson { get; set; }
	public string? NewValueJson { get; set; }
	public string? IpAddress { get; set; }
	public DateTime CreatedAt { get; set; }
}