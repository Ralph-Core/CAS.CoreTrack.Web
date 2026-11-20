using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>
/// app.RosterTeams. CreatedBy is INT NOT NULL in the table (required in the mapping), so a
/// save with no signed-in user is refused by AuditableEntityInterceptor. The property stays
/// int? only because IAuditableRecord declares it so.
/// </summary>
public class RosterTeam : IAuditableRecord
{
	public int TeamId { get; set; }
	public string TeamName { get; set; } = null!;
	public int? DepartmentId { get; set; }
	/// <summary>HRIS employee id.</summary>
	public int? DefaultTeamLeadId { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<EmployeeRoster> EmployeeRosters { get; set; } = new List<EmployeeRoster>();
}
