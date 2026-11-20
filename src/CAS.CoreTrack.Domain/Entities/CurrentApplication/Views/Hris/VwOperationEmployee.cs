namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

// app.vw_operation_employees: operations employees with department and team.
// Shape taken from the old portal's database-first model; the view body is PENDING in App_Views.sql.
public class VwOperationEmployee
{
	public bool IsActive { get; set; }
	public int EmployeeId { get; set; }
	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public int DepartmentId { get; set; }
	public int DepartmentGroupId { get; set; }
	public int CoreServiceId { get; set; }
	public int? TeamId { get; set; }
	public string DepartmentName { get; set; } = string.Empty;
	public string? TeamName { get; set; }
	public string? Position { get; set; }
	public string? CompanyEmail { get; set; }
}
