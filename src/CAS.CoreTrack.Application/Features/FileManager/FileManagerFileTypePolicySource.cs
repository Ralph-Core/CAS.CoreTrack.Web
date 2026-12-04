using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;

namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>
/// Ruling R14 / BR-FMG-002: the <see cref="FilePurpose.FileManager"/> allow-list over the ACTIVE
/// <c>fmg.AllowedFileTypes</c> rows (Extension stored with a leading dot: stripped and lowercased; MaxSizeMb in bytes).
/// Registered by Infrastructure in place of <see cref="DenyAllFileTypePolicySource"/>. The file store still accepts
/// only extensions <see cref="FileContentCheck"/> can verify (that intersection stays in <c>IFileStore</c>), so a row
/// such as mp4 or an executable admits nothing. Read once per request (scoped).
/// </summary>
public sealed class FileManagerFileTypePolicySource(IUnitOfWork unitOfWork, IQueryExecutor executor) : IFileTypePolicySource
{
	private IReadOnlyCollection<AllowedFileType>? _types;

	public async Task<IReadOnlyCollection<AllowedFileType>> GetFileManagerTypesAsync(CancellationToken ct = default)
	{
		if (_types is not null) return _types;

		var rows = await executor.ToListAsync(unitOfWork.Repository<FileManagerAllowedFileType>().Query()
			.Where(t => t.IsActive)
			.Select(t => new { t.Extension, t.MaxSizeMb }), ct);
		_types = rows
			.Select(t => new AllowedFileType(FileManagerServing.Normalize(t.Extension),
				t.MaxSizeMb is { } mb and > 0 ? mb * 1024L * 1024L : null))
			.Where(t => t.Extension.Length > 0)
			.ToList();
		return _types;
	}
}
