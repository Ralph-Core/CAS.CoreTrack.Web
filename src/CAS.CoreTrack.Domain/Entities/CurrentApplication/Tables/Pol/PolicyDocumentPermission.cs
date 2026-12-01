namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

/// <summary>
/// pol.DocumentPermissions - who a document is assigned to: a department row (DepartmentId only), a team row
/// (DepartmentId + TeamId) or an employee row (all three). DepartmentId, TeamId, EmployeeId and CreatedBy are HRIS
/// ids with no FK (cross-schema pass). ScopeLevel is a persisted computed column (EMPLOYEE / TEAM / DEPARTMENT):
/// mapped read-only, never written. CreatedAt is set by the service (D6), never by the GETDATE() default. The
/// table has no UpdatedBy / UpdatedAt, so this is not an IAuditableRecord; AuditableEntityInterceptor still stamps
/// the INT CreatedBy.
/// </summary>
public class PolicyDocumentPermission
{
	public int PermissionId { get; set; }
	public int DocumentId { get; set; }

	// Target
	public int DepartmentId { get; set; }
	public int? TeamId { get; set; }
	public int? EmployeeId { get; set; }
	/// <summary>Computed by the database: 'EMPLOYEE', 'TEAM' or 'DEPARTMENT'. Read-only.</summary>
	public string ScopeLevel { get; set; } = null!;

	// Audit
	public int CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }

	public PolicyDocument Document { get; set; } = null!;
}
