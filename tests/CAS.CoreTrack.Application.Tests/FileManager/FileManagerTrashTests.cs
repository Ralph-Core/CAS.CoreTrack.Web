using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Features.FileManager;
using CAS.CoreTrack.Application.Tests.Scorecard;
using static CAS.CoreTrack.Application.Tests.FileManager.FileManagerDb;

namespace CAS.CoreTrack.Application.Tests.FileManager;

/// <summary>BR-FMG-003 / ruling R16 (review focus 4): Trash, Restore and Purge on the relational harness and the real disk.</summary>
public sealed class FileManagerTrashTests : IDisposable
{
	private readonly FileManagerDb _fmg = new();

	public void Dispose() => _fmg.Dispose();

	private async Task<List<FileManagerTrashItemDto>> TrashAsync() => (await _fmg.Trash(t => t.GetTrashAsync())).Data!;

	private async Task<FileManagerFolderContentsDto> FolderAsync(int? id) => (await _fmg.Service(s => s.GetFolderAsync(id))).Data!;

	[Fact]
	public async Task BR_FMG_003_delete_moves_to_trash_and_restores()
	{
		var folder = await _fmg.CreateFolderAsync("Forms");
		var file = await _fmg.UploadAsync("handbook.pdf", folder);

		await _fmg.Service(s => s.DeleteFileAsync(file));

		// Gone from the folder view, in the Trash, the disk file still there, and not servable.
		Assert.Empty((await FolderAsync(folder)).Files);
		var item = Assert.Single(await TrashAsync());
		Assert.Equal((FileManagerItemTypes.File, file, "handbook.pdf", "Forms"), (item.ItemType, item.Id, item.Name, item.Location));
		Assert.Equal(ScorecardDb.Now, item.DeletedAt);
		Assert.Equal(Admin, item.DeletedBy);
		Assert.True(_fmg.OnDisk(file));
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Files(f => f.ViewAsync(file)));
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Files(f => f.DownloadAsync(file)));
		// A trashed item cannot be renamed, moved or deleted again (404).
		await Assert.ThrowsAsync<NotFoundException>(() =>
			_fmg.Service(s => s.RenameFileAsync(file, new RenameFileManagerItemRequest { Name = "x.pdf" })));
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Service(s => s.DeleteFileAsync(file)));

		await _fmg.Trash(t => t.RestoreFileAsync(file));

		Assert.Equal(["handbook.pdf"], (await FolderAsync(folder)).Files.Select(f => f.FileName));
		Assert.Empty(await TrashAsync());
		Assert.Null(_fmg.Text("Files", "DeletedAt", $"FileId = {file}"));
		await using var content = (await _fmg.Files(f => f.DownloadAsync(file))).Content;
		using var copy = new MemoryStream();
		await content.CopyToAsync(copy);
		Assert.Equal(PdfBytes, copy.ToArray());
	}

	[Fact]
	public async Task BR_FMG_003_FolderDelete_TrashesDescendantsWithOneStamp_AndRestoreBringsBackExactlyThose()
	{
		var f = await _fmg.CreateFolderAsync("F");
		var sub = await _fmg.CreateFolderAsync("Sub", f);
		var x = await _fmg.UploadAsync("x.pdf", f);
		var y = await _fmg.UploadAsync("y.pdf", sub);
		var earlier = await _fmg.UploadAsync("earlier.pdf", f);
		var earlierFolder = await _fmg.CreateFolderAsync("EarlierFolder", f);

		// Separately trashed BEFORE the folder: their own stamp.
		_fmg.Db.SetNow(ScorecardDb.Now.AddMinutes(1));
		await _fmg.Service(s => s.DeleteFileAsync(earlier));
		await _fmg.Service(s => s.DeleteFolderAsync(earlierFolder));
		var folderStamp = ScorecardDb.Now.AddMinutes(2);
		_fmg.Db.SetNow(folderStamp);
		await _fmg.Service(s => s.DeleteFolderAsync(f));

		var stamp = "2026-12-03 10:02:00";
		Assert.Equal(2, _fmg.Count("Folders", $"DeletedAt = '{stamp}'"));
		Assert.Equal(2, _fmg.Count("Files", $"DeletedAt = '{stamp}'"));
		Assert.Equal("2026-12-03 10:01:00", _fmg.Text("Files", "DeletedAt", $"FileId = {earlier}"));
		Assert.Empty((await FolderAsync(null)).Folders);
		Assert.Empty((await _fmg.Service(s => s.GetTreeAsync())).Data!);
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Service(s => s.GetFolderAsync(f)));

		// The Trash lists F and the separately trashed items (their parent carries another stamp), not Sub, x or y.
		Assert.Equal(["EarlierFolder", "F", "earlier.pdf"],
			(await TrashAsync()).Select(i => i.Name).Order(StringComparer.Ordinal));

		_fmg.Db.SetNow(ScorecardDb.Now.AddMinutes(3));
		await _fmg.Trash(t => t.RestoreFolderAsync(f));

		var contents = await FolderAsync(f);
		Assert.Equal(["Sub"], contents.Folders.Select(i => i.FolderName));
		Assert.Equal(["x.pdf"], contents.Files.Select(i => i.FileName));
		Assert.Equal(["y.pdf"], (await FolderAsync(sub)).Files.Select(i => i.FileName));
		Assert.Equal(1, _fmg.Count("Files", $"FileId = {earlier} AND IsDeleted = 1"));
		Assert.Equal(1, _fmg.Count("Folders", $"FolderId = {earlierFolder} AND IsDeleted = 1"));
		Assert.Equal(["EarlierFolder", "earlier.pdf"], (await TrashAsync()).Select(i => i.Name).Order(StringComparer.Ordinal));
		Assert.True(_fmg.OnDisk(x) && _fmg.OnDisk(y) && _fmg.OnDisk(earlier));
		Assert.Equal(4, _fmg.Count("ActivityLog", "Action = 'RESTORE'")); // F, Sub, x, y

		// The earlier ones now restore normally (their folder is live again).
		await _fmg.Trash(t => t.RestoreFileAsync(earlier));
		await _fmg.Trash(t => t.RestoreFolderAsync(earlierFolder));
		Assert.Empty(await TrashAsync());
	}

	[Fact]
	public async Task BR_FMG_003_RestoreChildOfTrashedFolder_Gets409()
	{
		var f = await _fmg.CreateFolderAsync("F");
		var sub = await _fmg.CreateFolderAsync("Sub", f);
		var x = await _fmg.UploadAsync("x.pdf", f);
		await _fmg.Service(s => s.DeleteFolderAsync(f));

		var file = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFileAsync(x)));
		Assert.Equal(FileManagerMessages.RestoreFolderFirst, file.Message);
		var folder = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFolderAsync(sub)));
		Assert.Equal(FileManagerMessages.RestoreFolderFirst, folder.Message);
	}

	[Fact]
	public async Task BR_FMG_003_RestoreWhenTheNameIsTakenAgain_Gets409()
	{
		var file = await _fmg.UploadAsync("a.pdf");
		await _fmg.Service(s => s.DeleteFileAsync(file));
		await _fmg.UploadAsync("A.pdf");
		var taken = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFileAsync(file)));
		Assert.Equal(FileManagerMessages.FileNameTaken, taken.Message);

		var folder = await _fmg.CreateFolderAsync("Forms");
		await _fmg.Service(s => s.DeleteFolderAsync(folder));
		await _fmg.CreateFolderAsync("forms");
		var folderTaken = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFolderAsync(folder)));
		Assert.Equal(FileManagerMessages.FolderNameTaken, folderTaken.Message);
	}

	[Fact]
	public async Task BR_FMG_003_RestoreOfALiveItem_Is409_AndOfAMissingOne_404()
	{
		var file = await _fmg.UploadAsync("a.pdf");
		Assert.Equal(FileManagerMessages.NotInTrash,
			(await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFileAsync(file)))).Message);
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Trash(t => t.RestoreFileAsync(999)));
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Trash(t => t.RestoreFolderAsync(999)));
	}

	[Fact]
	public async Task BR_FMG_003_PurgeOfATrashedFile_RemovesTheDiskFile_KeepsTheRow_AndCannotBeRestored()
	{
		var file = await _fmg.UploadAsync("a.pdf");
		var live = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.PurgeFileAsync(file)));
		Assert.Equal(FileManagerMessages.PurgeLiveItem, live.Message);
		Assert.True(_fmg.OnDisk(file));

		await _fmg.Service(s => s.DeleteFileAsync(file));
		Assert.True(_fmg.OnDisk(file)); // until purged
		await _fmg.Trash(t => t.PurgeFileAsync(file));

		Assert.False(_fmg.OnDisk(file));
		Assert.Equal(1, _fmg.Count("Files", $"FileId = {file}")); // BR-SIG-007: the row stays
		Assert.Equal(1, _fmg.Count("ActivityLog", $"Action = 'PURGE' AND FileId = {file} AND PerformedBy = {Admin}"));
		Assert.Empty(await TrashAsync());
		var restore = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFileAsync(file)));
		Assert.Equal(FileManagerMessages.PurgedCannotRestore, restore.Message);
		var again = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.PurgeFileAsync(file)));
		Assert.Equal(FileManagerMessages.AlreadyPurged, again.Message);
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Files(f => f.ViewAsync(file)));
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Files(f => f.DownloadAsync(file)));
	}
	[Fact]
	public async Task BR_FMG_003_PurgeOfATrashedFolder_PurgesEverythingTrashedBelowIt_AndNothingIsLeftInTheTrash()
	{
		// Final review I1 / ruling (a): a file AND a sub-folder trashed on their own (stamp T1) inside F, then F trashed
		// (stamp T2) and purged: everything below F is purged, whatever its stamp, so no dead-end Restore is left.
		var f = await _fmg.CreateFolderAsync("F");
		var sub = await _fmg.CreateFolderAsync("Sub", f);
		var x = await _fmg.UploadAsync("x.pdf", f);
		var y = await _fmg.UploadAsync("y.pdf", sub);
		var earlier = await _fmg.UploadAsync("earlier.pdf", f);
		var earlierFolder = await _fmg.CreateFolderAsync("EarlierFolder", f);
		var inEarlierFolder = await _fmg.UploadAsync("inside.pdf", earlierFolder);
		_fmg.Db.SetNow(ScorecardDb.Now.AddMinutes(1));
		await _fmg.Service(s => s.DeleteFileAsync(earlier));
		await _fmg.Service(s => s.DeleteFolderAsync(earlierFolder));
		_fmg.Db.SetNow(ScorecardDb.Now.AddMinutes(2));

		Assert.Equal(FileManagerMessages.PurgeLiveItem,
			(await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.PurgeFolderAsync(f)))).Message);
		await _fmg.Service(s => s.DeleteFolderAsync(f));
		Assert.Equal(3, (await TrashAsync()).Count); // F (T2) and, under it, earlier.pdf and EarlierFolder (T1)

		await _fmg.Trash(t => t.PurgeFolderAsync(f));

		foreach (var file in new[] { x, y, earlier, inEarlierFolder }) Assert.False(_fmg.OnDisk(file));
		Assert.Empty(await TrashAsync());
		Assert.Equal(PurgedCannotRestore(), (await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFolderAsync(f)))).Message);
		Assert.Equal(PurgedCannotRestore(), (await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFileAsync(earlier)))).Message);
		Assert.Equal(PurgedCannotRestore(),
			(await Assert.ThrowsAsync<ConflictException>(() => _fmg.Trash(t => t.RestoreFolderAsync(earlierFolder)))).Message);
		// x, y, earlier, inside + F, Sub, EarlierFolder; rows kept (BR-SIG-007).
		Assert.Equal(7, _fmg.Count("ActivityLog", "Action = 'PURGE'"));
		Assert.Equal(3, _fmg.Count("Folders"));
		Assert.Equal(4, _fmg.Count("Files"));
	}

	[Fact]
	public async Task BR_FMG_003_Trash_ShowsTheDeletedByName_ResolvedFromHris()
	{
		var file = await _fmg.UploadAsync("handbook.pdf");
		await _fmg.Service(s => s.DeleteFileAsync(file));

		var item = Assert.Single(await TrashAsync());
		Assert.Equal((Admin, $"First{Admin} Last{Admin}"), (item.DeletedBy, item.DeletedByName));

		// An id HRIS does not know falls back to "Employee #id".
		_fmg.Db.Exec($"UPDATE fmg.Files SET DeletedBy = 987654 WHERE FileId = {file}");
		Assert.Equal("Employee #987654", Assert.Single(await TrashAsync()).DeletedByName);
	}

	private static string PurgedCannotRestore() => FileManagerMessages.PurgedCannotRestore;
}
