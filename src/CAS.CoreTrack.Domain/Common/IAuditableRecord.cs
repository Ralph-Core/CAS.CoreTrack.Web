namespace CAS.CoreTrack.Domain.Common;

/// <summary>
/// Audit shape of every audited table: CreatedBy and UpdatedBy are INT HRIS EmployeeIds of the
/// actor, never login ids (ADR 0010; columns per references/database, ADR 0004); CreatedAt and
/// UpdatedAt are Manila time (ADR 0009). The template's string-based IAuditableEntity was merged
/// into this one with the move to the app schema (ADR 0005).
/// Stamped by AuditableEntityInterceptor - services never assign these.
/// </summary>
public interface IAuditableRecord
{
	DateTime CreatedAt { get; set; }
	int? CreatedBy { get; set; }
	DateTime? UpdatedAt { get; set; }
	int? UpdatedBy { get; set; }
}
