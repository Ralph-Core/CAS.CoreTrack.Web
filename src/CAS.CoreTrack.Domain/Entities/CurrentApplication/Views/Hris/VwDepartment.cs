namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

// app.DepartmentsView: the active HRIS departments (IsActive = 1 in the view). Read for department names
// by the roster pickers (ISS-001). Only Id is certain to be present; the rest come from nullable HRIS columns.
public class VwDepartment
{
	public int Id { get; set; }
	public string? Name { get; set; }
	public string? Alias { get; set; }
	public int? DepartmentStatusId { get; set; }
	public int? DepartmentGroupId { get; set; }
	public int? CoreServiceId { get; set; }
}
