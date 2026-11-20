using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Records;

namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>
/// The only way a module downloads a record-owned file: the parent record's scope is checked
/// before the disk is read.
/// </summary>
/// <remarks>
/// Module contract: load the parent record (null when missing) projected to <see cref="IScopedRecord"/>,
/// take <c>storedFileName</c> from THAT record's own attachment row (never from the request, or the
/// scope check proves nothing about the file), then call this. A hidden or missing record is a 404
/// identical to a missing id (BR-ACC-005) and the store is not touched.
/// </remarks>
public interface IRecordFileReader
{
	Task<Stream> OpenForRecordAsync(ScopePolicy policy, RecordRef reference, IScopedRecord? record,
		string storedFileName, FilePurpose purpose, CancellationToken ct = default);
}

public sealed class RecordFileReader(IRecordScope scope, IFileStore store) : IRecordFileReader
{
	public async Task<Stream> OpenForRecordAsync(ScopePolicy policy, RecordRef reference, IScopedRecord? record,
		string storedFileName, FilePurpose purpose, CancellationToken ct = default)
	{
		await scope.EnsureCanViewAsync(policy, reference, record, ct);
		return await store.OpenReadAsync(storedFileName, purpose, ct);
	}
}
