using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.SanctionTypes - the SANCTION options (Verbal Warning, Written Warning, ...). SanctionCode is unique.
/// IsActive = available on the frontend (ADR 0002).
/// </summary>
public class OvrSanctionType : IAuditableRecord
{
	public int SanctionTypeId { get; set; }

	// Identity
	public string SanctionCode { get; set; } = null!;
	public string SanctionName { get; set; } = null!;
	public string? Description { get; set; }

	// Display
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
}
