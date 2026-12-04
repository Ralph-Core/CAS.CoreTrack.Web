namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>One extension the File Manager accepts. <paramref name="MaxBytes"/> null means the purpose default.</summary>
/// <param name="Extension">Lowercase, no dot ("pdf").</param>
/// <param name="MaxBytes">Optional per-type limit.</param>
public sealed record AllowedFileType(string Extension, long? MaxBytes = null);

/// <summary>
/// Supplies the <see cref="FilePurpose.FileManager"/> allow-list. Plan 06 implements it over
/// <c>fmg.AllowedFileTypes</c> (references/database/Sql/FileManager_Schema.sql) and registers it in
/// place of <see cref="DenyAllFileTypePolicySource"/>. Even then an extension is accepted only when
/// <see cref="FileContentCheck"/> knows how to verify its content, so a table row cannot admit an
/// executable.
/// </summary>
public interface IFileTypePolicySource
{
	Task<IReadOnlyCollection<AllowedFileType>> GetFileManagerTypesAsync(CancellationToken ct = default);
}

/// <summary>
/// An <see cref="IFileTypePolicySource"/> that allows nothing (fail closed). No longer the registered default:
/// Plan 06 registers <c>FileManagerFileTypePolicySource</c>; kept for stores built outside DI (tests).
/// </summary>
public sealed class DenyAllFileTypePolicySource : IFileTypePolicySource
{
	public Task<IReadOnlyCollection<AllowedFileType>> GetFileManagerTypesAsync(CancellationToken ct = default) =>
		Task.FromResult<IReadOnlyCollection<AllowedFileType>>([]);
}
