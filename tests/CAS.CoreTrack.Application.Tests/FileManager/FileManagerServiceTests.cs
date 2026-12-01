using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Features.FileManager;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.FileManager.FileManagerDb;

namespace CAS.CoreTrack.Application.Tests.FileManager;

/// <summary>
/// BR-FMG-001 / 002 (rulings R13, R14, R16) on the relational harness: the Admin guard, names, unique names, rename and
/// move, all-or-nothing upload through the real file store and type source, and the activity log.
/// </summary>
public sealed class FileManagerServiceTests : IDisposable
{
	private readonly FileManagerDb _fmg = new();

	public void Dispose() => _fmg.Dispose();

	// ---- BR-FMG-001 ---------------------------------------------------------------------------

	/// <summary>Every service method, called as the given caller; each must refuse before touching anything.</summary>
	private static IEnumerable<Func<IServiceProvider, Task>> EveryMethod()
	{
		IFileManagerService S(IServiceProvider sp) => sp.GetRequiredService<IFileManagerService>();
		IFileManagerTrashService T(IServiceProvider sp) => sp.GetRequiredService<IFileManagerTrashService>();
		IFileManagerFileService F(IServiceProvider sp) => sp.GetRequiredService<IFileManagerFileService>();
		var name = new RenameFileManagerItemRequest { Name = "x" };
		var move = new MoveFileManagerItemRequest();
		return
		[
			sp => S(sp).GetTreeAsync(),
			sp => S(sp).GetFolderAsync(null),
			sp => S(sp).GetFolderAsync(1),
			sp => S(sp).GetAllowedTypesAsync(),
			sp => S(sp).CreateFolderAsync(new CreateFileManagerFolderRequest { Name = "x" }),
			sp => S(sp).RenameFolderAsync(1, name),
			sp => S(sp).MoveFolderAsync(1, move),
			sp => S(sp).DeleteFolderAsync(1),
			sp => S(sp).UploadAsync(new UploadFileManagerFilesRequest(), [Upload("a.pdf", PdfBytes)]),
			sp => S(sp).RenameFileAsync(1, name),
			sp => S(sp).MoveFileAsync(1, move),
			sp => S(sp).DeleteFileAsync(1),
			sp => F(sp).ViewAsync(1),
			sp => F(sp).DownloadAsync(1),
			sp => T(sp).GetTrashAsync(),
			sp => T(sp).RestoreFolderAsync(1),
			sp => T(sp).RestoreFileAsync(1),
			sp => T(sp).PurgeFileAsync(1),
			sp => T(sp).PurgeFolderAsync(1)
		];
	}

	[Theory]
	[InlineData(AccessTypeCodes.OperationsManager)]
	[InlineData(AccessTypeCodes.BusinessProcessManager)]
	[InlineData(AccessTypeCodes.DepartmentLead)]
	[InlineData(AccessTypeCodes.TeamLead)]
	[InlineData(AccessTypeCodes.HrPersonnel)]
	[InlineData(AccessTypeCodes.Agent)]
	public async Task BR_FMG_001_non_admin_refused(string code)
	{
		var folder = await _fmg.CreateFolderAsync("Forms");
		var file = await _fmg.UploadAsync("a.pdf", folder);
		Assert.Equal(1, folder);
		Assert.Equal(1, file);
		var activity = _fmg.Count("ActivityLog");

		// The harness grants every permission: a filemanager.* holder without ADMIN is refused on the rule (409).
		foreach (var call in EveryMethod())
		{
			await using var scope = _fmg.Request(Om, code);
			var refused = await Assert.ThrowsAsync<ConflictException>(() => call(scope.ServiceProvider));
			Assert.Equal(FileManagerAccess.AdminOnlyMessage, refused.Message);
		}

		Assert.Equal(activity, _fmg.Count("ActivityLog"));
		Assert.Equal(1, _fmg.Count("Folders", "IsDeleted = 0"));
		Assert.Single(_fmg.StoredFiles());
	}

	[Fact]
	public async Task BR_FMG_001_AdminPreviewingTeamLead_Gets409()
	{
		// An honoured preview makes the EFFECTIVE codes the previewed type only (ICurrentUser contract).
		await using var scope = _fmg.Request(Admin, AccessTypeCodes.TeamLead);
		var refused = await Assert.ThrowsAsync<ConflictException>(() =>
			scope.ServiceProvider.GetRequiredService<IFileManagerService>().GetTreeAsync());
		Assert.Equal(FileManagerAccess.AdminOnlyMessage, refused.Message);
	}

	[Fact]
	public async Task BR_FMG_001_AdminWithAnotherType_IsAllowed()
	{
		var tree = await _fmg.As(sp => sp.GetRequiredService<IFileManagerService>().GetTreeAsync(),
			Admin, AccessTypeCodes.Admin, AccessTypeCodes.HrPersonnel);
		Assert.Empty(tree.Data!);
	}

	[Fact]
	public async Task BR_FMG_001_LoginWithNoHrisId_Gets403_BeforeAnythingIsStored()
	{
		await using var scope = _fmg.Request(employeeId: null);
		var service = scope.ServiceProvider.GetRequiredService<IFileManagerService>();

		var refused = await Assert.ThrowsAsync<ForbiddenException>(() =>
			service.UploadAsync(new UploadFileManagerFilesRequest(), [Upload("a.pdf", PdfBytes)]));
		Assert.Equal(FileManagerAccess.NotAnEmployeeMessage, refused.Message);
		await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateFolderAsync(new CreateFileManagerFolderRequest { Name = "x" }));

		Assert.Empty(_fmg.StoredFiles());
		Assert.Equal(0, _fmg.Count("Files"));
		// Reads are allowed.
		Assert.Empty((await service.GetTreeAsync()).Data!);
	}

	// ---- BR-FMG-002: names --------------------------------------------------------------------

	[Fact]
	public async Task BR_FMG_002_FolderName_IsTrimmed()
	{
		var id = await _fmg.CreateFolderAsync("  Policies 2026  ");
		Assert.Equal("Policies 2026", _fmg.Text("Folders", "FolderName", $"FolderId = {id}"));
		Assert.Equal(Admin.ToString(), _fmg.Text("Folders", "CreatedBy", $"FolderId = {id}"));
		Assert.NotNull(_fmg.Text("Folders", "CreatedAt", $"FolderId = {id}"));
	}

	public static TheoryData<string> InvalidNames() => new()
	{
		"", "   ", new string('a', 256), "a/b", "a\\b", "a:b", "a|b", "a*b", "a?b", "a\"b", "a<b", "a>b", ".", "..",
		"a\u0001b", "abc‮fdp.exe"
	};

	[Theory]
	[MemberData(nameof(InvalidNames))]
	public async Task BR_FMG_002_InvalidNames_Get400(string name)
	{
		var folder = await _fmg.CreateFolderAsync("Forms");
		var file = await _fmg.UploadAsync("a.pdf", folder);

		await Assert.ThrowsAsync<ValidationException>(() =>
			_fmg.Service(s => s.CreateFolderAsync(new CreateFileManagerFolderRequest { Name = name })));
		await Assert.ThrowsAsync<ValidationException>(() =>
			_fmg.Service(s => s.RenameFolderAsync(folder, new RenameFileManagerItemRequest { Name = name })));
		await Assert.ThrowsAsync<ValidationException>(() =>
			_fmg.Service(s => s.RenameFileAsync(file, new RenameFileManagerItemRequest { Name = name })));
		Assert.Null(FileManagerRules.NameError("valid name.pdf"));
		Assert.NotNull(FileManagerRules.NameError(name));
	}

	[Fact]
	public async Task BR_FMG_002_DuplicateFolderName_AmongLiveSiblings_Is409_CaseInsensitive()
	{
		var parent = await _fmg.CreateFolderAsync("Parent");
		var other = await _fmg.CreateFolderAsync("Other");
		await _fmg.CreateFolderAsync("Forms", parent);

		var taken = await Assert.ThrowsAsync<ConflictException>(() => _fmg.CreateFolderAsync("forms", parent));
		Assert.Equal(FileManagerMessages.FolderNameTaken, taken.Message);

		// The same name in another parent, and at the top level, succeeds.
		await _fmg.CreateFolderAsync("Forms", other);
		await _fmg.CreateFolderAsync("Forms");
	}

	[Fact]
	public async Task BR_FMG_002_DuplicateFileName_Is409_UnlessTheFirstIsInTrash()
	{
		var folder = await _fmg.CreateFolderAsync("Forms");
		var first = await _fmg.UploadAsync("handbook.pdf", folder);

		var taken = await Assert.ThrowsAsync<ConflictException>(() => _fmg.UploadAsync("HANDBOOK.pdf", folder));
		Assert.Equal(FileManagerMessages.FileNameTaken, taken.Message);
		Assert.Single(_fmg.StoredFiles()); // refused before the store

		await _fmg.Service(s => s.DeleteFileAsync(first));
		await _fmg.UploadAsync("handbook.pdf", folder);
		Assert.Equal(2, _fmg.Count("Files", "FileName = 'handbook.pdf'"));
	}

	[Fact]
	public async Task BR_FMG_002_UniqueIndexRace_On_FileName_Is409_WithTheRuleText_AndNothingStays()
	{
		var folder = await _fmg.CreateFolderAsync("Forms");
		// Another request inserts the same name between this request's check and its save.
		_fmg.Db.BeforeNextSave = () =>
		{
			_fmg.Db.Exec($"INSERT INTO fmg.Files (FolderId, FileName, Extension, ContentType, SizeBytes, StoragePath, StoredFileName, " +
				$"UploadedBy, UploadedAt) VALUES ({folder}, 'race.pdf', '.pdf', 'application/pdf', 1, 'file-manager', " +
				$"'{Guid.NewGuid():N}.pdf', {Admin}, '2026-12-03 10:00:00')");
			return Task.CompletedTask;
		};

		var race = await Assert.ThrowsAsync<ConflictException>(() => _fmg.UploadAsync("race.pdf", folder));
		Assert.Equal(FileManagerMessages.FileNameTaken, race.Message);
		Assert.Empty(_fmg.StoredFiles());
	}

	[Fact]
	public async Task BR_FMG_002_RenameFile_KeepsTheExtension_AndNothingMovesOnDisk()
	{
		var file = await _fmg.UploadAsync("handbook.pdf");
		var stored = _fmg.StoredFileName(file);

		await _fmg.Service(s => s.RenameFileAsync(file, new RenameFileManagerItemRequest { Name = "handbook v2.pdf" }));
		Assert.Equal("handbook v2.pdf", _fmg.Text("Files", "FileName", $"FileId = {file}"));
		Assert.Equal(stored, _fmg.StoredFileName(file));
		Assert.True(_fmg.OnDisk(file));
		Assert.Equal(Admin.ToString(), _fmg.Text("Files", "UpdatedBy", $"FileId = {file}"));
		Assert.NotNull(_fmg.Text("Files", "UpdatedAt", $"FileId = {file}"));

		var changed = await Assert.ThrowsAsync<ValidationException>(() =>
			_fmg.Service(s => s.RenameFileAsync(file, new RenameFileManagerItemRequest { Name = "handbook.docx" })));
		Assert.Equal([FileManagerMessages.ExtensionChanged], changed.Errors["Name"]);
		await Assert.ThrowsAsync<ValidationException>(() =>
			_fmg.Service(s => s.RenameFileAsync(file, new RenameFileManagerItemRequest { Name = "handbook" })));
	}

	[Fact]
	public async Task BR_FMG_002_RenameFile_ToATakenName_Is409()
	{
		await _fmg.UploadAsync("a.pdf");
		var b = await _fmg.UploadAsync("b.pdf");
		var taken = await Assert.ThrowsAsync<ConflictException>(() =>
			_fmg.Service(s => s.RenameFileAsync(b, new RenameFileManagerItemRequest { Name = "A.pdf" })));
		Assert.Equal(FileManagerMessages.FileNameTaken, taken.Message);
	}

	[Fact]
	public async Task BR_FMG_002_MoveFolder_IntoItself_OrADescendant_Is409_IntoATrashedFolder_Is404()
	{
		var a = await _fmg.CreateFolderAsync("A");
		var child = await _fmg.CreateFolderAsync("Child", a);
		var grandchild = await _fmg.CreateFolderAsync("Grandchild", child);
		var trashed = await _fmg.CreateFolderAsync("Trashed");
		await _fmg.Service(s => s.DeleteFolderAsync(trashed));

		foreach (var target in new[] { a, child, grandchild })
		{
			var refused = await Assert.ThrowsAsync<ConflictException>(() =>
				_fmg.Service(s => s.MoveFolderAsync(a, new MoveFileManagerItemRequest { TargetFolderId = target })));
			Assert.Equal(FileManagerMessages.MoveIntoItself, refused.Message);
		}
		await Assert.ThrowsAsync<NotFoundException>(() =>
			_fmg.Service(s => s.MoveFolderAsync(a, new MoveFileManagerItemRequest { TargetFolderId = trashed })));
		await Assert.ThrowsAsync<NotFoundException>(() =>
			_fmg.Service(s => s.MoveFolderAsync(a, new MoveFileManagerItemRequest { TargetFolderId = 999 })));

		// Moving the child to the top level works, and a name taken there is 409.
		await _fmg.Service(s => s.MoveFolderAsync(child, new MoveFileManagerItemRequest { TargetFolderId = null }));
		Assert.Null(_fmg.Text("Folders", "ParentFolderId", $"FolderId = {child}"));
		var other = await _fmg.CreateFolderAsync("Child", a);
		var taken = await Assert.ThrowsAsync<ConflictException>(() =>
			_fmg.Service(s => s.MoveFolderAsync(other, new MoveFileManagerItemRequest { TargetFolderId = null })));
		Assert.Equal(FileManagerMessages.FolderNameTaken, taken.Message);
	}

	[Fact]
	public async Task BR_FMG_002_MoveFile_ChangesTheRowOnly()
	{
		var a = await _fmg.CreateFolderAsync("A");
		var b = await _fmg.CreateFolderAsync("B");
		var file = await _fmg.UploadAsync("x.pdf", a);
		var stored = _fmg.StoredFileName(file);

		await _fmg.Service(s => s.MoveFileAsync(file, new MoveFileManagerItemRequest { TargetFolderId = b }));
		Assert.Equal(b.ToString(), _fmg.Text("Files", "FolderId", $"FileId = {file}"));
		Assert.Equal(stored, _fmg.StoredFileName(file));
		Assert.True(_fmg.OnDisk(file));
		Assert.Equal($"{a}->{b}", _fmg.Text("ActivityLog", "OldValue || '->' || NewValue", $"FileId = {file} AND Action = 'MOVE'"));
	}

	// ---- BR-FMG-002 / BR-FMG-004: upload ------------------------------------------------------

	[Fact]
	public async Task BR_FMG_002_Upload_IsAllOrNothing_AndPurgesStoredFilesOnFailure()
	{
		var refused = await Assert.ThrowsAsync<ValidationException>(() => _fmg.Service(s => s.UploadAsync(
			new UploadFileManagerFilesRequest(), [Upload("a.pdf", PdfBytes), Upload("b.png", PngBytes), Upload("c.exe", PdfBytes)])));
		Assert.Contains("files[2]", refused.Errors.Keys);
		Assert.Empty(_fmg.StoredFiles()); // a.pdf and b.png were stored, then purged
		Assert.Equal(0, _fmg.Count("Files"));
		Assert.Equal(0, _fmg.Count("ActivityLog"));

		var uploaded = await _fmg.Service(s => s.UploadAsync(new UploadFileManagerFilesRequest(),
			[Upload("a.pdf", PdfBytes), Upload("b.png", PngBytes)]));
		Assert.Equal(["a.pdf", "b.png"], uploaded.Data!.Select(f => f.FileName));
		Assert.Equal(2, _fmg.StoredFiles().Length);
		Assert.Equal(2, _fmg.Count("ActivityLog", $"Action = 'UPLOAD' AND PerformedBy = {Admin}"));
		var checksum = _fmg.Text("Files", "Checksum", "FileName = 'a.pdf'")!;
		Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(PdfBytes)).ToLowerInvariant(), checksum);
		Assert.Equal(".pdf", _fmg.Text("Files", "Extension", "FileName = 'a.pdf'"));
		Assert.Equal("file-manager", _fmg.Text("Files", "StoragePath", "FileName = 'a.pdf'"));
		Assert.Equal("1", _fmg.Text("Files", "FileTypeId", "FileName = 'a.pdf'"));
		Assert.Equal(PdfBytes.Length.ToString(), _fmg.Text("Files", "SizeBytes", "FileName = 'a.pdf'"));
		Assert.Equal(Admin.ToString(), _fmg.Text("Files", "UploadedBy", "FileName = 'a.pdf'"));
		Assert.Equal("2026-12-03 10:00:00", _fmg.Text("Files", "UploadedAt", "FileName = 'a.pdf'"));
	}

	[Fact]
	public async Task BR_FMG_002_Upload_DuplicateNamesInOneRequest_AreRefused_AndNothingIsStored()
	{
		var taken = await Assert.ThrowsAsync<ConflictException>(() => _fmg.Service(s => s.UploadAsync(
			new UploadFileManagerFilesRequest(), [Upload("a.pdf", PdfBytes), Upload("A.PDF", PdfBytes)])));
		Assert.Equal(FileManagerMessages.FileNameTaken, taken.Message);
		Assert.Empty(_fmg.StoredFiles());
	}

	[Fact]
	public async Task BR_FMG_002_Upload_NoFiles_TooMany_OrIntoATrashedFolder_IsRefused()
	{
		await Assert.ThrowsAsync<ValidationException>(() =>
			_fmg.Service(s => s.UploadAsync(new UploadFileManagerFilesRequest(), [])));
		var six = Enumerable.Range(1, FileManagerRules.MaxFilesPerUpload + 1).Select(i => Upload($"{i}.pdf", PdfBytes)).ToList();
		await Assert.ThrowsAsync<ValidationException>(() => _fmg.Service(s => s.UploadAsync(new UploadFileManagerFilesRequest(), six)));

		var folder = await _fmg.CreateFolderAsync("Gone");
		await _fmg.Service(s => s.DeleteFolderAsync(folder));
		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.UploadAsync("a.pdf", folder));
		Assert.Empty(_fmg.StoredFiles());
	}

	[Theory]
	[InlineData("setup.exe")]
	[InlineData("movie.mp4")] // active in the seed, but its content cannot be verified (R14)
	[InlineData("song.mp3")]
	[InlineData("page.html")]
	[InlineData("logo.svg")]
	[InlineData("report.pdf.exe")]
	[InlineData("noextension")]
	public async Task BR_FMG_004_disallowed_type_refused(string name)
	{
		await Assert.ThrowsAsync<ValidationException>(() => _fmg.UploadAsync(name));
		Assert.Empty(_fmg.StoredFiles());
		Assert.Equal(0, _fmg.Count("Files"));
	}

	[Fact]
	public async Task BR_FMG_004_InactiveTypeRow_IsRefused()
	{
		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET IsActive = 0 WHERE Extension = '.png'");
		await Assert.ThrowsAsync<ValidationException>(() => _fmg.UploadAsync("b.png", content: PngBytes));
		Assert.Empty(_fmg.StoredFiles());
	}

	[Fact]
	public async Task BR_FMG_002_FileOverItsRowsMaxSize_IsRefused()
	{
		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET MaxSizeMb = 1 WHERE Extension = '.txt'");
		var big = Enumerable.Repeat((byte)'a', 1024 * 1024 + 1).ToArray();
		await Assert.ThrowsAsync<ValidationException>(() => _fmg.UploadAsync("big.txt", content: big));
		Assert.Empty(_fmg.StoredFiles());
		await _fmg.UploadAsync("small.txt", content: "hello"u8.ToArray());
	}

	[Fact]
	public async Task BR_FMG_002_AllowedTypes_AreTheActiveRowsTheStoreCanVerify()
	{
		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET IsActive = 0 WHERE Extension = '.gif'");
		var types = (await _fmg.Service(s => s.GetAllowedTypesAsync())).Data!;

		Assert.Equal([".csv", ".doc", ".docx", ".jpeg", ".jpg", ".pdf", ".png", ".ppt", ".pptx", ".txt", ".xls", ".xlsx"],
			types.Select(t => t.Extension));
		// The row's MaxSizeMb only lowers the FileManager purpose's 10 MB.
		Assert.All(types, t => Assert.Equal(10L * 1024 * 1024, t.MaxBytes));
		Assert.Equal("application/pdf", types.Single(t => t.Extension == ".pdf").ContentType);
	}

	[Fact]
	public async Task BR_FMG_002_AllowedTypes_ComeFromTheStoresTypeSource_WithTheStoresContentTypeAndLimit()
	{
		// Final fix wave (Task 4 M1): one source. A row's MaxSizeMb lowers the limit as the store applies it, and the
		// content type is the one the store records (FileContentCheck), not the row's text.
		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET MaxSizeMb = 1, ContentType = 'text/html' WHERE Extension = '.pdf'");

		var pdf = (await _fmg.Service(s => s.GetAllowedTypesAsync())).Data!.Single(t => t.Extension == ".pdf");

		Assert.Equal(("application/pdf", 1L * 1024 * 1024), (pdf.ContentType, pdf.MaxBytes));
		var big = new byte[1024 * 1024 + 1];
		PdfBytes.CopyTo(big, 0);
		await Assert.ThrowsAsync<CAS.CoreTrack.Application.Common.Exceptions.ValidationException>(() => _fmg.UploadAsync("big.pdf", content: big));
	}

	// ---- listings -----------------------------------------------------------------------------

	[Fact]
	public async Task Folder_view_lists_subfolders_then_files_with_breadcrumb_counts_and_recursive_size()
	{
		var a = await _fmg.CreateFolderAsync("A");
		var b = await _fmg.CreateFolderAsync("B", a);
		var c = await _fmg.CreateFolderAsync("C", b);
		await _fmg.UploadAsync("one.pdf", b);
		await _fmg.UploadAsync("two.pdf", c);
		await _fmg.UploadAsync("top.pdf", a);

		var contents = (await _fmg.Service(s => s.GetFolderAsync(a))).Data!;
		Assert.Equal(["A"], contents.Breadcrumb.Select(x => x.FolderName));
		var folder = Assert.Single(contents.Folders);
		Assert.Equal("B", folder.FolderName);
		Assert.Equal(2, folder.ItemCount); // C and one.pdf
		Assert.Equal(PdfBytes.Length * 2L, folder.SizeBytes);
		var file = Assert.Single(contents.Files);
		Assert.Equal("top.pdf", file.FileName);
		Assert.True(file.ViewInline);

		var deep = (await _fmg.Service(s => s.GetFolderAsync(c))).Data!;
		Assert.Equal(["A", "B", "C"], deep.Breadcrumb.Select(x => x.FolderName));

		var root = (await _fmg.Service(s => s.GetFolderAsync(null))).Data!;
		Assert.Empty(root.Breadcrumb);
		Assert.Equal(["A"], root.Folders.Select(f => f.FolderName));

		var tree = (await _fmg.Service(s => s.GetTreeAsync())).Data!;
		Assert.Equal(3, tree.Count);
		Assert.Equal(b, tree.Single(t => t.FolderName == "C").ParentFolderId);

		await Assert.ThrowsAsync<NotFoundException>(() => _fmg.Service(s => s.GetFolderAsync(999)));
	}

	// ---- activity log -------------------------------------------------------------------------

	[Fact]
	public async Task BR_FMG_002_ActivityLog_OneRowPerAction_ViewAndDownloadNotLogged()
	{
		var folder = await _fmg.CreateFolderAsync("A");
		var other = await _fmg.CreateFolderAsync("B");
		var file = await _fmg.UploadAsync("x.pdf", folder);
		await _fmg.Service(s => s.RenameFileAsync(file, new RenameFileManagerItemRequest { Name = "y.pdf" }));
		await _fmg.Service(s => s.MoveFileAsync(file, new MoveFileManagerItemRequest { TargetFolderId = other }));
		(await _fmg.Files(f => f.ViewAsync(file))).Content.Dispose();
		(await _fmg.Files(f => f.DownloadAsync(file))).Content.Dispose();
		await _fmg.Service(s => s.DeleteFileAsync(file));
		await _fmg.Trash(t => t.RestoreFileAsync(file));
		await _fmg.Service(s => s.DeleteFileAsync(file));
		await _fmg.Trash(t => t.PurgeFileAsync(file));

		Assert.Equal(2, _fmg.Count("ActivityLog", "Action = 'CREATE'"));
		foreach (var action in new[] { "UPLOAD", "RENAME", "MOVE", "RESTORE", "PURGE" })
			Assert.Equal(1, _fmg.Count("ActivityLog", $"Action = '{action}' AND FileId = {file}"));
		Assert.Equal(2, _fmg.Count("ActivityLog", $"Action = 'DELETE' AND FileId = {file}"));
		Assert.Equal(0, _fmg.Count("ActivityLog", "Action IN ('VIEW', 'DOWNLOAD')"));
		Assert.Equal(0, _fmg.Count("ActivityLog", $"PerformedBy <> {Admin} OR PerformedAt <> '2026-12-03 10:00:00'"));
		Assert.Equal("x.pdf->y.pdf", _fmg.Text("ActivityLog", "OldValue || '->' || NewValue", "Action = 'RENAME'"));
	}
}
