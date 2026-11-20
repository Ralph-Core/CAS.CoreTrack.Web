namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>What <see cref="IFileStore.SaveAsync"/> kept. Persist all four on the owning record.</summary>
/// <param name="StoredFileName">32 lowercase hex characters (a GUID) plus the validated lowercase extension. The only name that touches the disk.</param>
/// <param name="Size">Bytes written (counted while copying).</param>
/// <param name="Hash">SHA-256 of the content, lowercase hex.</param>
/// <param name="ContentType">From the validated extension, never from the client.</param>
public sealed record StoredFile(string StoredFileName, long Size, string Hash, string ContentType);

/// <summary>
/// The one place files are stored (design §6.6). Files live at
/// <c>&lt;Files:Root&gt;/&lt;purpose folder&gt;/&lt;StoredFileName&gt;</c>; the original name never touches the disk.
/// </summary>
public interface IFileStore
{
	/// <summary>
	/// Validates then stores the stream. Throws <c>ValidationException</c> (400) for an extension outside
	/// the purpose's allow-list (the LAST extension counts, so <c>x.pdf.exe</c> is refused), a size over the
	/// limit (counted while streaming, <c>Stream.Length</c> is not trusted), an empty file, or content whose
	/// signature does not match the extension. A refused or failed save leaves no file behind. Messages never
	/// echo the original path.
	/// </summary>
	Task<StoredFile> SaveAsync(Stream content, FilePurpose purpose, string originalName, CancellationToken ct = default);

	/// <summary>
	/// Opens a stored file. A malformed name or a missing file throws <c>NotFoundException</c>.
	/// <para>
	/// Modules MUST NOT call this directly for a record-owned file: use
	/// <see cref="IRecordFileReader.OpenForRecordAsync"/>, which checks the parent record's scope first.
	/// Calling it directly is an IDOR (anyone who learns a stored name could download it). Direct use is
	/// for files with no parent record only.
	/// </para>
	/// </summary>
	Task<Stream> OpenReadAsync(string storedFileName, FilePurpose purpose, CancellationToken ct = default);

	/// <summary>
	/// PHYSICAL delete. Use it only to compensate when the database save fails after an upload, so no
	/// orphan file stays. Deleting a record stays soft (ADR 0002): the file of a deleted record is kept.
	/// A malformed name throws <c>NotFoundException</c>; a file that is already gone is not an error.
	/// </summary>
	Task PurgeAsync(string storedFileName, FilePurpose purpose, CancellationToken ct = default);
}
