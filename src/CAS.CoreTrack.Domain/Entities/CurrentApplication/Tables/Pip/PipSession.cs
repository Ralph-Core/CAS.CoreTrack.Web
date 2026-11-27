using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.Sessions - the PIP (header). EmployeeId, DepartmentId, the manager ids and the *By columns are HRIS ids
/// with no FK (cross-schema pass). CreatedBy is INT NOT NULL in the table (required in the mapping); the property
/// is int? only because IAuditableRecord declares it so, and holds the creator's EMPLOYEE id. The position titles
/// and DepartmentName are snapshots taken at create (BR-PIP-007). ReviewLength is DECIMAL(5,2) and keeps decimals
/// (BR-PIP-001). Status is Pending / Completed (BR-SIG-005, Manual/pip_align_1_SessionStatus.sql); StatusId is the
/// legacy form status, read-only and never written. IsDeleted = not available on the frontend (ADR 0002).
/// UpdatedAt is the EF concurrency token (Plan 05 ruling R2).
/// </summary>
public class PipSession : IAuditableRecord
{
	public int SessionId { get; set; }

	// Employee (snapshot at create)
	public int EmployeeId { get; set; }
	public string? PositionTitle { get; set; }
	/// <summary>Drives the department scope.</summary>
	public int? DepartmentId { get; set; }
	public string? DepartmentName { get; set; }

	// L1 / L2 managers
	public int? L1ManagerId { get; set; }
	public string? L1PositionTitle { get; set; }
	public int? L2ManagerId { get; set; }
	public string? L2PositionTitle { get; set; }

	// Status
	/// <summary>Legacy "status chosen on the form": read-only, never written, never shown (ruling R1).</summary>
	public int? StatusId { get; set; }
	/// <summary>'Pending' or 'Completed' (CK_Sessions_Status; the values of RecordStatus in Application).</summary>
	public string Status { get; set; } = null!;

	// Period and duration
	public DateOnly? PeriodStart { get; set; }
	public DateOnly? PeriodEnd { get; set; }
	/// <summary>Weeks, DECIMAL(5,2); computed by the server.</summary>
	public decimal? ReviewLength { get; set; }
	public DateOnly? DurationStart { get; set; }
	public DateOnly? DurationEnd { get; set; }
	public DateOnly? FirstMonthEndReview { get; set; }
	public DateOnly? SecondMonthEndReview { get; set; }

	// Attachment (mapped, unused: ruling R17)
	public string? AttachmentFileName { get; set; }

	// Audit
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public PipStatus? LegacyStatus { get; set; }
	public ICollection<PipIssue> Issues { get; set; } = new List<PipIssue>();
	public ICollection<PipSignature> Signatures { get; set; } = new List<PipSignature>();
	public ICollection<PipWeeklyCheckIn> CheckIns { get; set; } = new List<PipWeeklyCheckIn>();
}
