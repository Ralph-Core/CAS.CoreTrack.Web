namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

// app.OperationEmployeeView: HRIS employees with department and team.
// The view LEFT JOINs Departments and DepartmentTeams, so the department and team columns are
// nullable: an employee whose department is missing in HRIS still appears.
public class VwOperationEmployee
{
	public bool IsActive { get; set; }
	public int EmployeeId { get; set; }
	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public string? Position { get; set; }
	public int? ImmediateSuperior { get; set; }
	public int? DepartmentId { get; set; }
	public int? TeamId { get; set; }
	public int? DepartmentGroupId { get; set; }
	public string? DepartmentName { get; set; }
	public string? TeamName { get; set; }
	public string? CompanyEmail { get; set; }
	public int? CoreServiceId { get; set; }
}
