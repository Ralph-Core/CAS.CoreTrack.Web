using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>BR-FMG-003 / ruling R16: the Trash, Restore and Purge. Admin only (BR-FMG-001), checked first.</summary>
public interface IFileManagerTrashService
{
	/// <summary>Top-level trashed items: an item whose parent is not trashed with the same stamp. Purged items are gone.</summary>
	Task<ApiResponse<List<FileManagerTrashItemDto>>> GetTrashAsync(CancellationToken ct = default);

	/// <summary>The folder and the descendants carrying its stamp come back.</summary>
	Task<ApiResponse> RestoreFolderAsync(int id, CancellationToken ct = default);

	Task<ApiResponse> RestoreFileAsync(int id, CancellationToken ct = default);

	/// <summary>A trashed file's disk file is removed; the row is kept and a PURGE row marks it purged.</summary>
	Task<ApiResponse> PurgeFileAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// Purges every trashed, unpurged file below the folder and marks the folder and every trashed sub-folder below it
	/// purged, whatever their stamps (final fix wave, final review I1 ruling (a)).
	/// </summary>
	Task<ApiResponse> PurgeFolderAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Ruling R16. "Stamp" = <c>DeletedAt</c>: a delete writes one value on every item it trashes, so the items a restore
/// covers are exactly those carrying the top item's stamp, reached through folders carrying it. A folder PURGE covers
/// every trashed item below it whatever its stamp (final review I1 ruling (a)). Purged =
/// a PURGE row in fmg.ActivityLog (the row itself is kept, BR-SIG-007).
/// </summary>
public sealed class FileManagerTrashService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IFileStore fileStore,
	IDateTimeProvider clock,
	ILogger<FileManagerTrashService> logger) : IFileManagerTrashService
{
	private readonly FileManagerData _data = new(unitOfWork, executor);

	public async Task<ApiResponse<List<FileManagerTrashItemDto>>> GetTrashAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureFileManagerAdminAsync(ct);
		var map = await _data.FolderMapAsync(ct);

		// BR-FMG-003: top level = the parent is live, missing (top level), or trashed with ANOTHER stamp.
		bool TopLevel(int? parentId, DateTime? stamp) =>
			parentId is not { } p || map.Find(p) is not { IsDeleted: true } parent || parent.DeletedAt != stamp;

		var folders = map.All
			.Where(f => f.IsDeleted && !f.Purged && TopLevel(f.ParentFolderId, f.DeletedAt))
			.Select(f => new FileManagerTrashItemDto
			{
				ItemType = FileManagerItemTypes.Folder,
				Id = f.FolderId,
				Name = f.FolderName,
				Location = map.Location(f.ParentFolderId),
				DeletedAt = f.DeletedAt ?? default,
				DeletedBy = f.DeletedBy
			});

		var trashedFiles = await executor.ToListAsync(_data.Unpurged(_data.Files.Where(f => f.IsDeleted))
			.Select(f => new { f.FileId, f.FolderId, f.FileName, f.Extension, f.SizeBytes, f.DeletedAt, f.DeletedBy }), ct);
		var files = trashedFiles
			.Where(f => TopLevel(f.FolderId, f.DeletedAt))
			.Select(f => new FileManagerTrashItemDto
			{
				ItemType = FileManagerItemTypes.File,
				Id = f.FileId,
				Name = f.FileName,
				Extension = f.Extension,
				SizeBytes = f.SizeBytes,
				Location = map.Location(f.FolderId),
				DeletedAt = f.DeletedAt ?? default,
				DeletedBy = f.DeletedBy
			});

		var items = folders.Concat(files).OrderByDescending(i => i.DeletedAt)
			.ThenBy(i => i.ItemType, StringComparer.Ordinal).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();

		// Final fix wave (5b ruling): "Deleted by" as the HRIS name, every id resolved in one query.
		var names = await _data.NamesAsync(items.Select(i => i.DeletedBy).OfType<int>(), ct);
		return ApiResponses.Ok(items.Select(i => i with
		{
			DeletedByName = i.DeletedBy is { } by ? names.GetValueOrDefault(by) : null
		}).ToList());
	}

	public async Task<ApiResponse> RestoreFolderAsync(int id, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var map = await _data.FolderMapAsync(ct);
		var node = map.Find(id) ?? throw FileManagerData.FolderNotFound(id);
		if (!node.IsDeleted) throw new ConflictException(FileManagerMessages.NotInTrash);
		if (node.Purged) throw new ConflictException(FileManagerMessages.PurgedCannotRestore);
		EnsureParentLive(map, node.ParentFolderId);
		// BR-FMG-003: a name taken again while it was in the Trash.
		if (FileManagerData.FolderNameTaken(map, node.ParentFolderId, node.FolderName))
			throw new ConflictException(FileManagerMessages.FolderNameTaken);

		// Exactly the items carrying its stamp: not an earlier separately-trashed child, never a purged file.
		var folderIds = map.StampedSubtree(node);
		var stamp = node.DeletedAt;
		var folders = await unitOfWork.Repository<FileManagerFolder>().FindAsync(f => folderIds.Contains(f.FolderId), ct);
		var fileIds = await executor.ToListAsync(_data.Unpurged(_data.Files
				.Where(f => f.FolderId != null && folderIds.Contains(f.FolderId.Value) && f.IsDeleted && f.DeletedAt == stamp))
			.Select(f => f.FileId), ct);
		var files = await unitOfWork.Repository<FileManagerFile>().FindAsync(f => fileIds.Contains(f.FileId), ct);

		var now = clock.Now;
		foreach (var folder in folders)
		{
			Restore(folder);
			await _data.LogAsync(FileManagerActions.Restore, actor, now, folderId: folder.FolderId, newValue: folder.FolderName, ct: ct);
		}
		foreach (var file in files)
		{
			Restore(file, now);
			await _data.LogAsync(FileManagerActions.Restore, actor, now, fileId: file.FileId, newValue: file.FileName, ct: ct);
		}
		await SaveAsync(ct);
		return ApiResponses.Ok(FileManagerMessages.Restored);
	}

	public async Task<ApiResponse> RestoreFileAsync(int id, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var file = await unitOfWork.Repository<FileManagerFile>().GetTrackedAsync(f => f.FileId == id, ct)
			?? throw FileManagerData.FileNotFound(id);
		if (!file.IsDeleted) throw new ConflictException(FileManagerMessages.NotInTrash);
		if (await IsPurgedAsync(id, ct)) throw new ConflictException(FileManagerMessages.PurgedCannotRestore);
		EnsureParentLive(await _data.FolderMapAsync(ct), file.FolderId);
		if (await _data.FileNameTakenAsync(file.FolderId, [file.FileName], exceptId: id, ct))
			throw new ConflictException(FileManagerMessages.FileNameTaken);

		var now = clock.Now;
		Restore(file, now);
		await _data.LogAsync(FileManagerActions.Restore, actor, now, fileId: id, newValue: file.FileName, ct: ct);
		await SaveAsync(ct);
		return ApiResponses.Ok(FileManagerMessages.Restored);
	}

	public async Task<ApiResponse> PurgeFileAsync(int id, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var file = await executor.FirstOrDefaultAsync(_data.Files.Where(f => f.FileId == id)
			.Select(f => new { f.FileId, f.FileName, f.IsDeleted, f.StoredFileName }), ct)
			?? throw FileManagerData.FileNotFound(id);
		if (!file.IsDeleted) throw new ConflictException(FileManagerMessages.PurgeLiveItem);
		if (await IsPurgedAsync(id, ct)) throw new ConflictException(FileManagerMessages.AlreadyPurged);

		await _data.LogAsync(FileManagerActions.Purge, actor, clock.Now, fileId: id, oldValue: file.FileName, ct: ct);
		await unitOfWork.SaveChangesAsync(ct);
		await RemoveFromDiskAsync([(file.FileId, file.StoredFileName)]);
		return ApiResponses.Ok(FileManagerMessages.FilePurged);
	}

	public async Task<ApiResponse> PurgeFolderAsync(int id, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var map = await _data.FolderMapAsync(ct);
		var node = map.Find(id) ?? throw FileManagerData.FolderNotFound(id);
		if (!node.IsDeleted) throw new ConflictException(FileManagerMessages.PurgeLiveItem);
		if (node.Purged) throw new ConflictException(FileManagerMessages.AlreadyPurged);

		// BR-FMG-003 / final review I1 ruling (a): EVERY trashed, unpurged item below it goes, whatever its stamp (below a
		// trashed folder everything is trashed). An item trashed on its own earlier inside this folder would otherwise
		// stay in the Trash with a Restore that can only answer "Restore its folder first." for good. The folder and its
		// sub-folders are marked purged too, so they leave the Trash and cannot be restored.
		var folderIds = map.TrashedSubtree(node);
		var files = await executor.ToListAsync(_data.Unpurged(_data.Files
				.Where(f => f.FolderId != null && folderIds.Contains(f.FolderId.Value) && f.IsDeleted))
			.Select(f => new { f.FileId, f.FileName, f.StoredFileName }), ct);

		var now = clock.Now;
		foreach (var file in files)
			await _data.LogAsync(FileManagerActions.Purge, actor, now, fileId: file.FileId, oldValue: file.FileName, ct: ct);
		foreach (var folderId in folderIds)
			await _data.LogAsync(FileManagerActions.Purge, actor, now, folderId: folderId, oldValue: map.Find(folderId)!.FolderName, ct: ct);
		await unitOfWork.SaveChangesAsync(ct);
		await RemoveFromDiskAsync(files.Select(f => (f.FileId, f.StoredFileName)).ToList());
		return ApiResponses.Ok(FileManagerMessages.FolderPurged);
	}

	// ---- helpers ------------------------------------------------------------------------------

	/// <summary>BR-FMG-003: an item whose folder is still in the Trash is 409 "Restore its folder first."</summary>
	private static void EnsureParentLive(FolderMap map, int? parentId)
	{
		if (parentId is { } p && map.Find(p) is { IsDeleted: true })
			throw new ConflictException(FileManagerMessages.RestoreFolderFirst);
	}

	private async Task<bool> IsPurgedAsync(int fileId, CancellationToken ct) =>
		await executor.CountAsync(_data.Activities.Where(a => a.FileId == fileId && a.Action == FileManagerActions.Purge), ct) > 0;

	private void Restore(FileManagerFolder folder)
	{
		folder.IsDeleted = false;
		folder.DeletedBy = null;
		folder.DeletedAt = null;
		unitOfWork.Repository<FileManagerFolder>().Update(folder);
	}

	private void Restore(FileManagerFile file, DateTime now)
	{
		file.IsDeleted = false;
		file.DeletedBy = null;
		file.DeletedAt = null;
		file.UpdatedAt = now; // not an IAuditableRecord: the interceptor stamps UpdatedBy only
		unitOfWork.Repository<FileManagerFile>().Update(file);
	}

	/// <summary>The name indexes' race (a live item took the name after the check) answers the rule's own 409.</summary>
	private async Task SaveAsync(CancellationToken ct)
	{
		try
		{
			await unitOfWork.SaveChangesAsync(ct);
		}
		catch (UniqueConstraintException race) when (race.Is(FileManagerData.FileNameIndex))
		{
			throw new ConflictException(FileManagerMessages.FileNameTaken, race);
		}
		catch (UniqueConstraintException race) when (race.Is(FileManagerData.FolderNameIndex))
		{
			throw new ConflictException(FileManagerMessages.FolderNameTaken, race);
		}
	}

	/// <summary>
	/// After the PURGE rows are saved: the disk files go (<see cref="IFileStore.PurgeAsync"/>; a file already gone is not
	/// an error). A failure leaves an orphan on disk (logged by id); the row already says purged, so it is never served.
	/// </summary>
	private async Task RemoveFromDiskAsync(IReadOnlyList<(int FileId, string StoredFileName)> files)
	{
		foreach (var (fileId, storedFileName) in files)
		{
			try
			{
				await fileStore.PurgeAsync(storedFileName, FilePurpose.FileManager, CancellationToken.None);
			}
			catch (Exception ex)
			{
				logger.LogError("The disk file of purged File Manager file {FileId} could not be removed ({ExceptionType}); it is an orphan.",
					fileId, ex.GetType().Name);
			}
		}
	}
}
