using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>BR-FMG-004 / ruling R15: view and download of a live file (not logged, R16).</summary>
public interface IFileManagerFileService
{
	/// <summary>Inline only when <see cref="FileManagerServing.IsInline"/> says so; otherwise an attachment. Trashed or purged = 404.</summary>
	Task<FileManagerFileContent> ViewAsync(int id, CancellationToken ct = default);

	/// <summary>Always an attachment under the cleaned original name. Trashed or purged = 404.</summary>
	Task<FileManagerFileContent> DownloadAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Ruling R15. A File Manager file is not an <c>IScopedRecord</c>, so <see cref="IRecordFileReader"/> does not apply:
/// the Admin guard (BR-FMG-001) runs first, then the LIVE row is looked up (trashed or purged = the 404 of a missing
/// id, BR-FMG-003), and only then is the file opened through <see cref="IFileReader"/> by the name stored on that row
/// (never one from the request). The reflection test L4 lists this class as a permitted <see cref="IFileReader"/>
/// consumer, with RecordFileReader and PolicyDocumentService.
/// </summary>
public sealed class FileManagerFileService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IFileReader fileReader) : IFileManagerFileService
{
	private readonly FileManagerData _data = new(unitOfWork, executor);

	public Task<FileManagerFileContent> ViewAsync(int id, CancellationToken ct = default) => OpenAsync(id, view: true, ct);

	public Task<FileManagerFileContent> DownloadAsync(int id, CancellationToken ct = default) => OpenAsync(id, view: false, ct);

	private async Task<FileManagerFileContent> OpenAsync(int id, bool view, CancellationToken ct)
	{
		await currentUser.EnsureFileManagerAdminAsync(ct);

		// A purged file is always trashed too (purge is for trashed files only), so !IsDeleted excludes both.
		var file = await executor.FirstOrDefaultAsync(_data.Files
				.Where(f => f.FileId == id && !f.IsDeleted)
				.Select(f => new
				{
					f.StoredFileName, f.FileName, f.Extension, f.ContentType,
					AllowInlineView = f.FileType != null && f.FileType.AllowInlineView
				}), ct)
			?? throw FileManagerData.FileNotFound(id);

		var content = await fileReader.OpenReadAsync(file.StoredFileName, FilePurpose.FileManager, ct);
		var name = FileUpload.DisplayName(file.FileName, FileManagerRules.DefaultFileName + file.Extension);
		// BR-FMG-004: the content type is the stored row's, never sniffed from the bytes.
		var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;
		return new FileManagerFileContent(content, contentType, name,
			Inline: view && FileManagerServing.IsInline(file.Extension, file.AllowInlineView));
	}
}
