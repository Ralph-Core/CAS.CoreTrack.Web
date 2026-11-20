namespace CAS.CoreTrack.Domain.Common;

/// <summary>
/// Audit shape of CoreTrack's own tables (references/database): CreatedBy and UpdatedBy
/// are INT user ids. <see cref="IAuditableEntity"/> keeps the template's string shape for
/// the template tables until the audit-columns decision moves them (ADR 0004).
/// Stamped by AuditableEntityInterceptor - services never assign these.
/// </summary>
public interface IAuditableRecord
{
	DateTime CreatedAt { get; set; }
	int? CreatedBy { get; set; }
	DateTime? UpdatedAt { get; set; }
	int? UpdatedBy { get; set; }
}
