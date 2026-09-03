namespace CAS.SystemTemplate.Domain.Entities.SuperApplication;

public class DatabaseConnection
{
	public int Id { get; set; }
	public string ConnectionName { get; set; } = null!;
	public string EncryptedConnectionString { get; set; } = null!;
	public string Environment { get; set; } = null!;
	public bool IsActive { get; set; }
	public DateTime CreatedAt { get; set; }
	public DateTime? LastAccessedAt { get; set; }
}