using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>
/// The File Manager tree (Plan 06, BR-FMG-002): listings, New Folder, Upload, Rename, Move and Delete to Trash. Every
/// method calls <see cref="FileManagerAccess"/> first (BR-FMG-001: 409 unless an effective Admin). Trash, Restore and
/// Purge are <see cref="IFileManagerTrashService"/>'s; view and download <see cref="IFileManagerFileService"/>'s.
/// </summary>
public interface IFileManagerService
{
	/// <summary>Every live folder, flat (the client builds the tree from ParentFolderId).</summary>
	Task<ApiResponse<List<FileManagerFolderNodeDto>>> GetTreeAsync(CancellationToken ct = default);

	/// <summary>A live folder's sub-folders then files, with the breadcrumb; null = the top level. Trashed = 404.</summary>
	Task<ApiResponse<FileManagerFolderContentsDto>> GetFolderAsync(int? folderId, CancellationToken ct = default);

	/// <summary>Ruling R14: the types an upload is accepted in (active rows the file store can verify).</summary>
	Task<ApiResponse<List<FileManagerAllowedTypeDto>>> GetAllowedTypesAsync(CancellationToken ct = default);

	Task<ApiResponse<FileManagerFolderItemDto>> CreateFolderAsync(CreateFileManagerFolderRequest request, CancellationToken ct = default);

	Task<ApiResponse> RenameFolderAsync(int id, RenameFileManagerItemRequest request, CancellationToken ct = default);

	Task<ApiResponse> MoveFolderAsync(int id, MoveFileManagerItemRequest request, CancellationToken ct = default);

	/// <summary>BR-FMG-003: the folder and every live item below it go to the Trash with one stamp.</summary>
	Task<ApiResponse> DeleteFolderAsync(int id, CancellationToken ct = default);

	/// <summary>BR-FMG-002: one to <see cref="FileManagerRules.MaxFilesPerUpload"/> files, all or nothing.</summary>
	Task<ApiResponse<List<FileManagerFileItemDto>>> UploadAsync(UploadFileManagerFilesRequest request,
		IReadOnlyList<FileUpload> files, CancellationToken ct = default);

	Task<ApiResponse> RenameFileAsync(int id, RenameFileManagerItemRequest request, CancellationToken ct = default);

	Task<ApiResponse> MoveFileAsync(int id, MoveFileManagerItemRequest request, CancellationToken ct = default);

	/// <summary>BR-FMG-003: soft delete to the Trash; the disk file stays.</summary>
	Task<ApiResponse> DeleteFileAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Ruling R16. Rename and move are row updates only: nothing moves on disk (files are stored once under a GUID name).
/// Who-columns hold the caller's HRIS id (ADR 0010) and every time column the audit interceptor does not stamp
/// (UploadedAt, DeletedAt, PerformedAt, fmg.Files.UpdatedAt) is set from <see cref="IDateTimeProvider"/> (ADR 0009).
/// No concurrency tokens (R16): the unique indexes and these checks cover collisions.
/// </summary>
public sealed class FileManagerService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IFileStore fileStore,
	IFileTypePolicySource fileTypes,
	IDateTimeProvider clock,
	ILogger<FileManagerService> logger) : IFileManagerService
{
	private readonly FileManagerData _data = new(unitOfWork, executor);

	public async Task<ApiResponse<List<FileManagerFolderNodeDto>>> GetTreeAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureFileManagerAdminAsync(ct);
		var map = await _data.FolderMapAsync(ct);
		var nodes = map.Live.OrderBy(f => f.FolderName, StringComparer.OrdinalIgnoreCase)
			.Select(f => new FileManagerFolderNodeDto(f.FolderId, f.ParentFolderId, f.FolderName)).ToList();
		return ApiResponses.Ok(nodes);
	}

	public async Task<ApiResponse<FileManagerFolderContentsDto>> GetFolderAsync(int? folderId, CancellationToken ct = default)
	{
		await currentUser.EnsureFileManagerAdminAsync(ct);
		var map = await _data.FolderMapAsync(ct);
		var folder = folderId is { } id ? FileManagerData.LiveFolder(map, id) : null;

		// One grouped query for every folder's live files; the recursive sums are done over the map.
		var perFolder = (await executor.ToListAsync(_data.Files
				.Where(f => !f.IsDeleted && f.FolderId != null)
				.GroupBy(f => f.FolderId!.Value)
				.Select(g => new { FolderId = g.Key, Count = g.Count(), Bytes = g.Sum(f => f.SizeBytes) }), ct))
			.ToDictionary(g => g.FolderId, g => (g.Count, g.Bytes));

		var folders = map.ChildrenOf(folderId).Where(f => !f.IsDeleted)
			.OrderBy(f => f.FolderName, StringComparer.OrdinalIgnoreCase)
			.Select(f => new FileManagerFolderItemDto
			{
				FolderId = f.FolderId,
				ParentFolderId = f.ParentFolderId,
				FolderName = f.FolderName,
				CreatedAt = f.CreatedAt,
				ItemCount = map.ChildrenOf(f.FolderId).Count(c => !c.IsDeleted)
					+ (perFolder.TryGetValue(f.FolderId, out var files) ? files.Count : 0),
				SizeBytes = map.LiveSize(f.FolderId, perFolder)
			}).ToList();

		// BR-FMG-003: trashed (and purged) files are not in the folder view.
		var fileRows = await FileItemsAsync(_data.Files.Where(f => f.FolderId == folderId && !f.IsDeleted), ct);

		return ApiResponses.Ok(new FileManagerFolderContentsDto
		{
			FolderId = folder?.FolderId,
			FolderName = folder?.FolderName,
			ParentFolderId = folder?.ParentFolderId,
			Breadcrumb = map.PathTo(folderId).Select(f => new FileManagerBreadcrumbDto(f.FolderId, f.FolderName)).ToList(),
			Folders = folders,
			Files = fileRows.OrderBy(f => f.FileName, StringComparer.OrdinalIgnoreCase).ToList()
		});
	}

	public async Task<ApiResponse<List<FileManagerAllowedTypeDto>>> GetAllowedTypesAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureFileManagerAdminAsync(ct);

		// Ruling R14 from ONE source (final fix wave, Task 4 M1): the registered IFileTypePolicySource (the list the file
		// store reads) ∩ what FileContentCheck can verify (mp4 / mp3 drop out), with FileContentCheck's content type (the
		// one the store records) and the type's MaxBytes lowering the purpose limit, exactly as the store applies them.
		var purposeMax = FilePurposes.DefaultMaxBytes(FilePurpose.FileManager);
		var types = (await fileTypes.GetFileManagerTypesAsync(ct))
			.Select(t => (Extension: t.Extension.ToLowerInvariant(), t.MaxBytes))
			.Where(t => FileContentCheck.IsSupported(t.Extension))
			.DistinctBy(t => t.Extension)
			.OrderBy(t => t.Extension, StringComparer.Ordinal)
			.Select(t => new FileManagerAllowedTypeDto("." + t.Extension, FileContentCheck.ContentTypeFor(t.Extension),
				t.MaxBytes is { } max ? Math.Min(purposeMax, max) : purposeMax))
			.ToList();
		return ApiResponses.Ok(types);
	}

	public async Task<ApiResponse<FileManagerFolderItemDto>> CreateFolderAsync(CreateFileManagerFolderRequest request,
		CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var name = FileManagerRules.ValidName(request.Name, nameof(request.Name));
		var map = await _data.FolderMapAsync(ct);
		if (request.ParentFolderId is { } parentId) FileManagerData.LiveFolder(map, parentId);

		// BR-FMG-002: live sibling folder names are unique, case-insensitive.
		if (FileManagerData.FolderNameTaken(map, request.ParentFolderId, name))
			throw new ConflictException(FileManagerMessages.FolderNameTaken);

		var now = clock.Now;
		// CreatedBy / CreatedAt are the audit interceptor's (IAuditableRecord).
		var folder = new FileManagerFolder { ParentFolderId = request.ParentFolderId, FolderName = name, IsDeleted = false };
		await unitOfWork.Repository<FileManagerFolder>().AddAsync(folder, ct);
		await _data.LogAsync(FileManagerActions.Create, actor, now, newValue: name, newFolder: folder, ct: ct);
		await SaveAsync(FileManagerData.FolderNameIndex, FileManagerMessages.FolderNameTaken, ct);

		return ApiResponses.Ok(new FileManagerFolderItemDto
		{
			FolderId = folder.FolderId, ParentFolderId = folder.ParentFolderId, FolderName = folder.FolderName, CreatedAt = folder.CreatedAt
		}, FileManagerMessages.FolderCreated);
	}

	public async Task<ApiResponse> RenameFolderAsync(int id, RenameFileManagerItemRequest request, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var name = FileManagerRules.ValidName(request.Name, nameof(request.Name));
		var map = await _data.FolderMapAsync(ct);
		var node = FileManagerData.LiveFolder(map, id);
		if (string.Equals(node.FolderName, name, StringComparison.Ordinal)) return ApiResponses.Ok(FileManagerMessages.FolderRenamed);

		// BR-FMG-002: unique among live siblings (a case-only change of its own name is allowed).
		if (FileManagerData.FolderNameTaken(map, node.ParentFolderId, name, exceptId: id))
			throw new ConflictException(FileManagerMessages.FolderNameTaken);

		var folder = await TrackedLiveFolderAsync(id, ct);
		folder.FolderName = name;
		await _data.LogAsync(FileManagerActions.Rename, actor, clock.Now, folderId: id, oldValue: node.FolderName, newValue: name, ct: ct);
		await SaveAsync(FileManagerData.FolderNameIndex, FileManagerMessages.FolderNameTaken, ct);
		return ApiResponses.Ok(FileManagerMessages.FolderRenamed);
	}

	public async Task<ApiResponse> MoveFolderAsync(int id, MoveFileManagerItemRequest request, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var map = await _data.FolderMapAsync(ct);
		var node = FileManagerData.LiveFolder(map, id);
		var target = request.TargetFolderId;

		// BR-FMG-002 / R16: into a trashed or missing folder is 404; into itself or below itself is 409.
		if (target is { } targetId)
		{
			FileManagerData.LiveFolder(map, targetId);
			if (map.IsSelfOrDescendant(targetId, id)) throw new ConflictException(FileManagerMessages.MoveIntoItself);
		}
		if (node.ParentFolderId == target) return ApiResponses.Ok(FileManagerMessages.FolderMoved);
		if (FileManagerData.FolderNameTaken(map, target, node.FolderName))
			throw new ConflictException(FileManagerMessages.FolderNameTaken);

		var folder = await TrackedLiveFolderAsync(id, ct);
		folder.ParentFolderId = target;
		await _data.LogAsync(FileManagerActions.Move, actor, clock.Now, folderId: id,
			oldValue: FileManagerData.FolderValue(node.ParentFolderId), newValue: FileManagerData.FolderValue(target), ct: ct);
		await SaveAsync(FileManagerData.FolderNameIndex, FileManagerMessages.FolderNameTaken, ct);
		return ApiResponses.Ok(FileManagerMessages.FolderMoved);
	}

	public async Task<ApiResponse> DeleteFolderAsync(int id, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var map = await _data.FolderMapAsync(ct);
		FileManagerData.LiveFolder(map, id);

		// BR-FMG-003: the folder and every LIVE item below it, with ONE stamp (read once). Items already in the Trash keep
		// their own stamp, so a restore of this folder leaves them there.
		var now = clock.Now;
		var folderIds = map.LiveSubtree(id);
		var folders = await unitOfWork.Repository<FileManagerFolder>().FindAsync(f => folderIds.Contains(f.FolderId) && !f.IsDeleted, ct);
		var files = await unitOfWork.Repository<FileManagerFile>()
			.FindAsync(f => f.FolderId != null && folderIds.Contains(f.FolderId.Value) && !f.IsDeleted, ct);

		foreach (var folder in folders)
		{
			Trash(folder, actor, now);
			await _data.LogAsync(FileManagerActions.Delete, actor, now, folderId: folder.FolderId, oldValue: folder.FolderName, ct: ct);
		}
		foreach (var file in files)
		{
			Trash(file, actor, now);
			await _data.LogAsync(FileManagerActions.Delete, actor, now, fileId: file.FileId, oldValue: file.FileName, ct: ct);
		}
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok(FileManagerMessages.FolderTrashed);
	}

	public async Task<ApiResponse<List<FileManagerFileItemDto>>> UploadAsync(UploadFileManagerFilesRequest request,
		IReadOnlyList<FileUpload> files, CancellationToken ct = default)
	{
		// ADR 0010: refused before anything is stored.
		var actor = await currentUser.FileManagerActorAsync(ct);
		if (files.Count == 0) throw Refused("files", FileManagerMessages.NoFiles);
		if (files.Count > FileManagerRules.MaxFilesPerUpload) throw Refused("files", FileManagerMessages.TooManyFiles);

		var folderId = request.FolderId;
		if (folderId is { } id) FileManagerData.LiveFolder(await _data.FolderMapAsync(ct), id);

		// The original names, cleaned (last segment only, no control / format / reserved characters, at most 255).
		var names = files.Select(f => FileUpload.DisplayName(f.FileName, FileManagerRules.DefaultFileName)).ToList();

		// BR-FMG-002: live file names are unique per folder (case-insensitive), within this request too. Before any store.
		if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count
			|| await _data.FileNameTakenAsync(folderId, names, exceptId: null, ct))
			throw new ConflictException(FileManagerMessages.FileNameTaken);

		var types = await executor.ToListAsync(unitOfWork.Repository<FileManagerAllowedFileType>().Query()
			.Where(t => t.IsActive).Select(t => new { t.FileTypeId, t.Extension }), ct);

		// BR-FMG-002: all or nothing. Each file through the store (R14: active fmg.AllowedFileTypes ∩ content-verifiable,
		// size, signature); any refusal or a failed save purges every file this request stored.
		var stored = new List<StoredFile>();
		var rows = new List<FileManagerFile>();
		try
		{
			for (var i = 0; i < files.Count; i++)
			{
				await using var content = files[i].Open();
				try
				{
					stored.Add(await fileStore.SaveAsync(content, FilePurpose.FileManager, names[i], ct));
				}
				catch (ValidationException refused)
				{
					// Re-keyed to the file's position; the message never echoes the name.
					throw new ValidationException(new Dictionary<string, string[]>
					{
						[$"files[{i}]"] = refused.Errors.Values.SelectMany(m => m).ToArray()
					});
				}
			}

			var now = clock.Now;
			for (var i = 0; i < files.Count; i++)
			{
				var extension = "." + FileManagerServing.Normalize(Path.GetExtension(stored[i].StoredFileName));
				var row = new FileManagerFile
				{
					FolderId = folderId,
					FileName = names[i],
					FileTypeId = types.FirstOrDefault(t => string.Equals(t.Extension, extension, StringComparison.OrdinalIgnoreCase))?.FileTypeId,
					Extension = extension,
					ContentType = stored[i].ContentType,
					SizeBytes = stored[i].Size,
					Checksum = stored[i].Hash,
					StoragePath = FilePurposes.Folder(FilePurpose.FileManager),
					StoredFileName = stored[i].StoredFileName,
					UploadedBy = actor,
					UploadedAt = now,
					IsDeleted = false
				};
				rows.Add(row);
				await unitOfWork.Repository<FileManagerFile>().AddAsync(row, ct);
				await _data.LogAsync(FileManagerActions.Upload, actor, now, newValue: row.FileName, newFile: row, ct: ct);
			}

			// One save: one transaction for every row.
			await SaveAsync(FileManagerData.FileNameIndex, FileManagerMessages.FileNameTaken, ct);
		}
		catch
		{
			await PurgeStoredAsync(stored);
			throw;
		}

		// Saved: from here the files belong to their rows and are never purged on a later failure.
		var ids = rows.Select(r => r.FileId).ToList();
		var items = await FileItemsAsync(_data.Files.Where(f => ids.Contains(f.FileId)), ct);
		return ApiResponses.Ok(items.OrderBy(f => ids.IndexOf(f.FileId)).ToList(),
			string.Format(System.Globalization.CultureInfo.InvariantCulture, FileManagerMessages.FilesUploaded, rows.Count));
	}

	public async Task<ApiResponse> RenameFileAsync(int id, RenameFileManagerItemRequest request, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var name = FileManagerRules.ValidName(request.Name, nameof(request.Name));
		var file = await TrackedLiveFileAsync(id, ct);

		// BR-FMG-002: rename keeps the extension (the client edits the base name).
		if (!string.Equals(FileManagerRules.ExtensionOf(name), FileManagerRules.ExtensionOf(file.FileName), StringComparison.Ordinal))
			throw Refused(nameof(request.Name), FileManagerMessages.ExtensionChanged);
		if (string.Equals(file.FileName, name, StringComparison.Ordinal)) return ApiResponses.Ok(FileManagerMessages.FileRenamed);
		if (await _data.FileNameTakenAsync(file.FolderId, [name], exceptId: id, ct))
			throw new ConflictException(FileManagerMessages.FileNameTaken);

		var now = clock.Now;
		var old = file.FileName;
		file.FileName = name;
		file.UpdatedAt = now; // not an IAuditableRecord: the interceptor stamps UpdatedBy only
		await _data.LogAsync(FileManagerActions.Rename, actor, now, fileId: id, oldValue: old, newValue: name, ct: ct);
		await SaveAsync(FileManagerData.FileNameIndex, FileManagerMessages.FileNameTaken, ct);
		return ApiResponses.Ok(FileManagerMessages.FileRenamed);
	}

	public async Task<ApiResponse> MoveFileAsync(int id, MoveFileManagerItemRequest request, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var target = request.TargetFolderId;
		if (target is { } targetId) FileManagerData.LiveFolder(await _data.FolderMapAsync(ct), targetId); // trashed = 404
		var file = await TrackedLiveFileAsync(id, ct);
		if (file.FolderId == target) return ApiResponses.Ok(FileManagerMessages.FileMoved);
		if (await _data.FileNameTakenAsync(target, [file.FileName], exceptId: id, ct))
			throw new ConflictException(FileManagerMessages.FileNameTaken);

		var now = clock.Now;
		var old = file.FolderId;
		file.FolderId = target;
		file.UpdatedAt = now;
		await _data.LogAsync(FileManagerActions.Move, actor, now, fileId: id,
			oldValue: FileManagerData.FolderValue(old), newValue: FileManagerData.FolderValue(target), ct: ct);
		await SaveAsync(FileManagerData.FileNameIndex, FileManagerMessages.FileNameTaken, ct);
		return ApiResponses.Ok(FileManagerMessages.FileMoved);
	}

	public async Task<ApiResponse> DeleteFileAsync(int id, CancellationToken ct = default)
	{
		var actor = await currentUser.FileManagerActorAsync(ct);
		var file = await TrackedLiveFileAsync(id, ct);

		// BR-FMG-003: to the Trash; the disk file stays until purged.
		var now = clock.Now;
		Trash(file, actor, now);
		await _data.LogAsync(FileManagerActions.Delete, actor, now, fileId: id, oldValue: file.FileName, ct: ct);
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok(FileManagerMessages.FileTrashed);
	}

	// ---- helpers ------------------------------------------------------------------------------

	internal static async Task<List<FileManagerFileItemDto>> FileItemsAsync(IQueryExecutor executor, IQueryable<FileManagerFile> files,
		CancellationToken ct)
	{
		var rows = await executor.ToListAsync(files.Select(f => new
		{
			f.FileId, f.FolderId, f.FileName, f.Extension, f.ContentType, f.SizeBytes, f.UploadedAt,
			AllowInlineView = f.FileType != null && f.FileType.AllowInlineView
		}), ct);
		return rows.Select(f => new FileManagerFileItemDto
		{
			FileId = f.FileId,
			FolderId = f.FolderId,
			FileName = f.FileName,
			Extension = f.Extension,
			ContentType = f.ContentType,
			SizeBytes = f.SizeBytes,
			UploadedAt = f.UploadedAt,
			ViewInline = FileManagerServing.IsInline(f.Extension, f.AllowInlineView)
		}).ToList();
	}

	private Task<List<FileManagerFileItemDto>> FileItemsAsync(IQueryable<FileManagerFile> files, CancellationToken ct) =>
		FileItemsAsync(executor, files, ct);

	/// <summary>BR-FMG-003: soft delete with who and when (one stamp per action).</summary>
	private void Trash(FileManagerFolder folder, int actor, DateTime now)
	{
		folder.IsDeleted = true;
		folder.DeletedBy = actor;
		folder.DeletedAt = now;
		unitOfWork.Repository<FileManagerFolder>().Update(folder);
	}

	private void Trash(FileManagerFile file, int actor, DateTime now)
	{
		file.IsDeleted = true;
		file.DeletedBy = actor;
		file.DeletedAt = now;
		file.UpdatedAt = now;
		unitOfWork.Repository<FileManagerFile>().Update(file);
	}

	private async Task<FileManagerFolder> TrackedLiveFolderAsync(int id, CancellationToken ct) =>
		await unitOfWork.Repository<FileManagerFolder>().GetTrackedAsync(f => f.FolderId == id && !f.IsDeleted, ct)
		?? throw FileManagerData.FolderNotFound(id);

	private async Task<FileManagerFile> TrackedLiveFileAsync(int id, CancellationToken ct) =>
		await unitOfWork.Repository<FileManagerFile>().GetTrackedAsync(f => f.FileId == id && !f.IsDeleted, ct)
		?? throw FileManagerData.FileNotFound(id);

	/// <summary>Saves; the name index's race (two requests past the service check) answers the rule's own 409 text.</summary>
	private async Task SaveAsync(string index, string message, CancellationToken ct)
	{
		try
		{
			await unitOfWork.SaveChangesAsync(ct);
		}
		catch (UniqueConstraintException race) when (race.Is(index))
		{
			throw new ConflictException(message, race);
		}
	}

	/// <summary>Compensation for a refused or failed upload: nothing this request stored stays (BR-FMG-002).</summary>
	private async Task PurgeStoredAsync(IEnumerable<StoredFile> stored)
	{
		foreach (var file in stored)
		{
			try
			{
				await fileStore.PurgeAsync(file.StoredFileName, FilePurpose.FileManager, CancellationToken.None);
			}
			catch (Exception ex)
			{
				// The generated name only (no original file name in logs).
				logger.LogError("A File Manager upload ({StoredFileName}) could not be purged after a failed request ({ExceptionType}); the file is an orphan.",
					file.StoredFileName, ex.GetType().Name);
			}
		}
	}

	private static ValidationException Refused(string field, string message) =>
		new(new Dictionary<string, string[]> { [field] = [message] });
}
