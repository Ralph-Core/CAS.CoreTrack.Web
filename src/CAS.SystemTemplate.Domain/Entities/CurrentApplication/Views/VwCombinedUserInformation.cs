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
	// Nullable by construction: the view LEFT JOINs employee and client rows, so a
	// credential with no matching record on its side of the UNION yields NULL here.
	public int? DepartmentId { get; set; }
}