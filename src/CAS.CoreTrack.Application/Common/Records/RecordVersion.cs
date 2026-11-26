using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// BR-SIG-001 / BR-SIG-008 (SEC M4): the employee signs the content they were shown. A signed record's version is
/// its last audit stamp, <c>UpdatedAt ?? CreatedAt</c>: the audit interceptor moves UpdatedAt on every save that
/// changes the row, and every supervisor edit changes the row (at least its SnapshotAt). The detail DTO carries the
/// version; the acknowledgement sends back the one it loaded, and a different one is refused before anything is saved.
/// </summary>
public static class RecordVersion
{
	public const string ChangedMessage = "This record changed after you opened it. Reload and review it before signing.";

	/// <summary>Shown when an acknowledgement carries no version (e.g. a page loaded before this check existed).</summary>
	public const string RequiredMessage = "Reload the record and review it before signing.";

	public static DateTime Of(IAuditableRecord record) => record.UpdatedAt ?? record.CreatedAt;

	/// <summary>409 <see cref="ChangedMessage"/> unless <paramref name="seen"/> is the record's current version.</summary>
	public static void EnsureUnchanged(IAuditableRecord record, DateTime? seen)
	{
		if (seen != Of(record)) throw new ConflictException(ChangedMessage);
	}
}
