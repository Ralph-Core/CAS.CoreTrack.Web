namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class UserAccess
{
	public int Id { get; set; }
	public int UserId { get; set; }
	public int UserAccessId { get; set; }
	public bool IsActive { get; set; }
	public int CreatedBy { get; set; }
	public DateTime CreatedDate { get; set; }
	public UserAccessType UserAccessNavigation { get; set; } = null!;
}