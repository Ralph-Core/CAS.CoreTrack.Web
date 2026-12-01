namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>What <see cref="IFileStore.SaveAsync"/> kept. Persist all four on the owning record.</summary>
/// <param name="StoredFileName">32 lowercase hex characters (a GUID) plus the validated lowercase extension. The only name that touches the disk.</param>
/// <param name="Size">Bytes written (counted while copying).</param>
/// <param name="Hash">SHA-256 of the content, lowercase hex.</param>
/// <param name="ContentType">From the validated extension, never from the client.</param>
public sealed record StoredFile(string StoredFileName, long Size, string Hash, string ContentType);

/// <summary>
/// Where files are written (design §6.6). Files live at
/// <c>&lt;Files:Root&gt;/&lt;purpose folder&gt;/&lt;StoredFileName&gt;</c>; the original name never touches the disk.
/// There is deliberately no read method here: downloads go through <see cref="IRecordFileReader"/>, which
/// checks the parent record's scope (see <see cref="IFileReader"/>).
/// </summary>
public interface IFileStore
{
	/// <summary>
	/// Validates then stores the stream. Throws <c>ValidationException</c> (400) for an extension outside
	/// the purpose's allow-list (the LAST extension counts, so <c>x.pdf.exe</c> is refused), a size over the
	/// limit (counted while streaming, <c>Stream.Length</c> is not trusted), an empty file, or content whose
	/// signature does not match the extension. The file is written to a <c>.part</c> name and renamed only
	/// after every check passes; a refused, failed or cancelled save leaves no file behind. Messages never
	/// echo the original path.
	/// <para>
	/// Effective size limit = the configured-or-default purpose limit
	/// (<c>Files:Purposes:&lt;Purpose&gt;:MaxBytes</c>, else the code default); for File Manager it is
	/// min(that, the per-type value from <see cref="IFileTypePolicySource"/>), so a database row can lower a
	/// limit but never raise it.
	/// </para>
	/// </summary>
	Task<StoredFile> SaveAsync(Stream content, FilePurpose purpose, string originalName, CancellationToken ct = default);

	/// <summary>
	/// PHYSICAL delete. Use it only to compensate when the database save fails after an upload, so no
	/// orphan file stays, or for the File Manager's explicit Purge of a trashed file (BR-FMG-003, whose row is
	/// kept). Deleting a record stays soft (ADR 0002): the file of a deleted record is kept.
	/// A malformed name throws <c>NotFoundException</c>; a file that is already gone is not an error.
	/// </summary>
	Task PurgeAsync(string storedFileName, FilePurpose purpose, CancellationToken ct = default);
}
