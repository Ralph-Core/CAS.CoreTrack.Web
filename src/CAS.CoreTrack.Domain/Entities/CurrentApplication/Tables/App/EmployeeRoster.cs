using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>
/// app.EmployeeRosters - one active team per employee. CreatedBy is INT NOT NULL in the
/// table (required in the mapping); see <see cref="RosterTeam"/>.
/// </summary>
public class EmployeeRoster : IAuditableRecord
{
	public int EmployeeRosterId { get; set; }
	public int EmployeeId { get; set; }
	public string EmployeeName { get; set; } = null!;
	public string? EmployeeSystemName { get; set; }
	public int TeamId { get; set; }
	/// <summary>HRIS employee id.</summary>
	public int? TeamLeadId { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public RosterTeam Team { get; set; } = null!;
}
