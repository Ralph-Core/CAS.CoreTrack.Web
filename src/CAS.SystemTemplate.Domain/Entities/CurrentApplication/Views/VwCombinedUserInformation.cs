namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Views;

public class VwCombinedUserInformation
{
	public int UserId { get; set; }
	public string UserEmail { get; set; } = null!;
	public int UserType { get; set; }
	public bool IsActive { get; set; }
	public bool IsLockOut { get; set; }
	public int LoginAttemps { get; set; }
	public int UserReferenceId { get; set; }
	public string? FirstName { get; set; }
	public string? LastName { get; set; }
	public int DepartmentId { get; set; }
}