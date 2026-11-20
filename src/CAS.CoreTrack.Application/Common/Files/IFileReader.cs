namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>
/// Reads stored files from disk with NO access check. It is separate from <see cref="IFileStore"/> on
/// purpose: every uploading service injects <see cref="IFileStore"/>, and none of them may be able to
/// read a file by name. <see cref="RecordFileReader"/> is the only Application consumer (a test enforces
/// it); it checks the parent record's scope and takes the stored name from that record. Do not inject this
/// into a module service or controller.
/// </summary>
public interface IFileReader
{
	/// <summary>Opens a stored file. A malformed name or a missing file throws <c>NotFoundException</c>.</summary>
	Task<Stream> OpenReadAsync(string storedFileName, FilePurpose purpose, CancellationToken ct = default);
}
