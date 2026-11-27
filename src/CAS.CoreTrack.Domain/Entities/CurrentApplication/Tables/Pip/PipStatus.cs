using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.Statuses - the legacy "status chosen on the form". Mapped read-only: the app never writes or shows it.
/// The PIP's Pending / Completed state is PipSession.Status (Plan 05 ruling R1). IsActive = available (ADR 0002).
/// </summary>
public class PipStatus : IAuditableRecord
{
	public int StatusId { get; set; }

	// Identity
	public string StatusCode { get; set; } = null!;
	public string StatusName { get; set; } = null!;
	public string? Description { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
}
