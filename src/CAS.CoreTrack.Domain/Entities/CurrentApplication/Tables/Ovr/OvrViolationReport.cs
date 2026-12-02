using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.ViolationReports - the report (header). EmployeeId, DepartmentId, TeamLead1Id / TeamLead2Id and the *By
/// columns are HRIS ids with no FK (cross-schema pass). CreatedBy is INT NOT NULL in the table (required in the
/// mapping); the property is int? only because IAuditableRecord declares it so, and holds the creator's EMPLOYEE id.
/// EmployeeFullName, PositionTitle and DepartmentName are snapshots taken at create. Status is Pending / Completed
/// (CK_ViolationReports_Status; the values of RecordStatus in Application). IsDeleted = not available on the
/// frontend (ADR 0002). CreatedAt / UpdatedAt are Manila time stamped by the interceptor, never the GETDATE() default.
/// </summary>
public class OvrViolationReport : IAuditableRecord
{
	public int ReportId { get; set; }

	// Employee (snapshot at create)
	public int EmployeeId { get; set; }
	public string? EmployeeFullName { get; set; }
	public string? PositionTitle { get; set; }
	/// <summary>Drives the department scope.</summary>
	public int? DepartmentId { get; set; }
	public string? DepartmentName { get; set; }

	// Team leads (the form allows up to 2)
	public int? TeamLead1Id { get; set; }
	public int? TeamLead2Id { get; set; }

	// Discussion
	public string? DiscussionSummary { get; set; }
	public string? ViolationSummary { get; set; }
	public string? EmployeeCommentsCommitments { get; set; }
	public string? SupervisorCommentsCommitments { get; set; }
	public string? AdditionalNotes { get; set; }

	// Workflow
	/// <summary>'Pending' or 'Completed' (CK_ViolationReports_Status; the values of RecordStatus in Application).</summary>
	public string Status { get; set; } = null!;

	// Audit
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<OvrViolationRecord> ViolationRecords { get; set; } = new List<OvrViolationRecord>();
	public ICollection<OvrOffenseRecord> OffenseRecords { get; set; } = new List<OvrOffenseRecord>();
	public ICollection<OvrSanctionRecord> SanctionRecords { get; set; } = new List<OvrSanctionRecord>();
	public ICollection<OvrSignature> Signatures { get; set; } = new List<OvrSignature>();
}
