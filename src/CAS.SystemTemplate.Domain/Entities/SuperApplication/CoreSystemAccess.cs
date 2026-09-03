namespace CAS.SystemTemplate.Domain.Entities.SuperApplication;

public class CoreSystemAccess
{
	public int Id { get; set; }
	public int SystemId { get; set; }
	public int UserId { get; set; }
	public string CreatedBy { get; set; } = null!;
	public DateTime CreatedDate { get; set; }
	public bool IsActive { get; set; }
	public CoreSystem System { get; set; } = null!;
	public LoginCredential User { get; set; } = null!;
}