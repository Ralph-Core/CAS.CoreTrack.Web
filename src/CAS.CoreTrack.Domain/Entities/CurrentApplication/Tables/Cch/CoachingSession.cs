using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

/// <summary>
/// cch.Sessions - the coaching log (header). EmployeeId, DepartmentId and the *By columns are HRIS ids with no
/// FK (cross-schema pass). CreatedBy is INT NOT NULL in the table (required in the mapping); the property is
/// int? only because IAuditableRecord declares it so. The coaching date is CreatedAt, stamped from
/// IDateTimeProvider at create (BR-CCH-003). DepartmentId / DepartmentName are saved at create and never
/// changed on edit (BR-CCH-006).
/// </summary>
public class CoachingSession : IAuditableRecord
{
	public int CoachingId { get; set; }

	// Coached employee and department (saved at create)
	public int EmployeeId { get; set; }
	/// <summary>Drives cch.DepartmentItemMap and the department scope.</summary>
	public int? DepartmentId { get; set; }
	public string? DepartmentName { get; set; }

	// Coaching content (supervisor)
	/// <summary>"Concern / Issue / Incident". Sanitised rich text.</summary>
	public string? PerfConcerns { get; set; }
	/// <summary>Start/Stop/Continue Doing are read-only: only migrated logs carry them (ruling R6).</summary>
	public string? StartDoing { get; set; }
	public string? StopDoing { get; set; }
	public string? ContinueDoing { get; set; }
	public string? SupervisorNotes { get; set; }

	// Employee acknowledgement
	public string? EmployeeResponse { get; set; }
	public string? EmployeeCommitment { get; set; }

	// Distribution
	public bool DistributionEmployee { get; set; }
	public bool DistributionSupervisor { get; set; }
	public bool DistributionDepartment { get; set; }

	// Attachment (migrated logs only; new uploads are cch.Attachments rows)
	public string? AttachmentFileName { get; set; }

	// Workflow
	/// <summary>'Pending' or 'Completed' (CK_Sessions_Status; the values of RecordStatus in Application).</summary>
	public string Status { get; set; } = null!;

	// Audit (IsDeleted = not available on the frontend, ADR 0002)
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<CoachingItemRecord> ItemRecords { get; set; } = new List<CoachingItemRecord>();
	public ICollection<CoachingSignature> Signatures { get; set; } = new List<CoachingSignature>();
	public ICollection<CoachingAttachment> Attachments { get; set; } = new List<CoachingAttachment>();
}
