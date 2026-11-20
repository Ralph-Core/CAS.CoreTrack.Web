namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

// app.vw_evr_trainee_employees: every HRIS employee (active or not) with department and team.
public class VwEvrTraineeEmployee
{
	public int EmployeeId { get; set; }
	public string? Eid { get; set; }
	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public string? EmploymentStatus { get; set; }
	public DateOnly DateHired { get; set; }
	public int DepartmentId { get; set; }
	public string DepartmentName { get; set; } = string.Empty;
	public int DepartmentGroupId { get; set; }
	public int CoreServiceId { get; set; }
	public int? TeamId { get; set; }
	public string? TeamName { get; set; }
	public int? ImmediateSuperiorId { get; set; }
	public string? CompanyEmail { get; set; }
	public bool IsActive { get; set; }
	public string? Position { get; set; }
	public DateTime? RegularizationDate { get; set; }
}
