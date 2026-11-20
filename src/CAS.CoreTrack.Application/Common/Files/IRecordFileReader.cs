using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Records;

namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>
/// The only way a module downloads a record-owned file: the parent record's scope is checked, and the
/// stored name is taken FROM that record, never from the request.
/// </summary>
/// <remarks>
/// Module contract: load the parent record (null when missing) with the stored file column included,
/// then pass it with a selector, e.g. <c>r =&gt; r.StoredFileName</c> (for a child attachment row, load the
/// attachment joined to its parent and select from that). A missing record, a hidden record, and a
/// record with no file all give the same 404 as a missing id (<see cref="RecordRef.NotFound"/>, BR-ACC-005),
/// and the disk is not touched.
/// </remarks>
public interface IRecordFileReader
{
	Task<Stream> OpenForRecordAsync<T>(ScopePolicy policy, RecordRef reference, T? record,
		Func<T, string?> storedFileOf, FilePurpose purpose, CancellationToken ct = default)
		where T : class, IScopedRecord;
}

public sealed class RecordFileReader(IRecordScope scope, IFileReader reader) : IRecordFileReader
{
	public async Task<Stream> OpenForRecordAsync<T>(ScopePolicy policy, RecordRef reference, T? record,
		Func<T, string?> storedFileOf, FilePurpose purpose, CancellationToken ct = default)
		where T : class, IScopedRecord
	{
		await scope.EnsureCanViewAsync(policy, reference, record, ct);

		var storedFileName = storedFileOf(record!);
		if (string.IsNullOrWhiteSpace(storedFileName))
			throw reference.NotFound();

		return await reader.OpenReadAsync(storedFileName, purpose, ct);
	}
}
