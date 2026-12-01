using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.FileManager;
using CAS.CoreTrack.Application.Tests.Scorecard;
using CAS.CoreTrack.Infrastructure.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.FileManager;

/// <summary>
/// <see cref="ScorecardDb"/> (SQLite, the real CurrentApplicationDbContext model, unit of work, audit interceptor and the
/// Application services) plus the fmg tables (references/database/Current/fmg_tables.sql: the filtered unique name
/// indexes, the activity CHECKs; NO GETDATE defaults on UploadedAt / CreatedAt / PerformedAt, so a service that leaves
/// one to the database fails here), the production AllowedFileTypes seed, the REAL <see cref="LocalFileStore"/> /
/// <see cref="LocalFileReader"/> over a temporary <c>Files:Root</c>, and the real
/// <see cref="FileManagerFileTypePolicySource"/>.
/// </summary>
public sealed class FileManagerDb : IDisposable
{
	public const int Admin = ScorecardDb.Admin, TlA = ScorecardDb.TlA, Om = 50;

	public static readonly byte[] PdfBytes = "%PDF-1.7 file manager test"u8.ToArray();
	public static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

	public FileManagerDb()
	{
		Directory.CreateDirectory(FilesRoot);
		Db = new ScorecardDb(services =>
		{
			var configuration = new ConfigurationBuilder()
				.AddInMemoryCollection(new Dictionary<string, string?> { ["Files:Root"] = FilesRoot }).Build();
			var environment = Substitute.For<IHostEnvironment>();
			environment.ContentRootPath.Returns(ContentRoot);
			services.AddScoped<IFileTypePolicySource, FileManagerFileTypePolicySource>();
			services.AddScoped<IFileStore>(sp =>
				new LocalFileStore(configuration, environment, sp.GetRequiredService<IFileTypePolicySource>()));
			services.AddScoped<IFileReader>(_ => new LocalFileReader(configuration, environment));

			services.AddScoped<FmgSession>();
			services.AddScoped(sp =>
			{
				var session = sp.GetRequiredService<FmgSession>();
				var user = Substitute.For<ICurrentUser>();
				user.UserId.Returns(_ => (session.EmployeeId ?? 0) + 1000);
				user.IsAuthenticated.Returns(true);
				user.GetEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult(session.EmployeeId));
				user.GetAccessTypeCodesAsync(Arg.Any<CancellationToken>())
					.Returns(_ => ValueTask.FromResult<IReadOnlyCollection<string>>(session.Codes));
				user.HasPermissionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(true));
				return user;
			});
		});

		Db.Exec("""
			ATTACH DATABASE ':memory:' AS fmg;
			CREATE TABLE fmg.AllowedFileTypes (FileTypeId INTEGER PRIMARY KEY AUTOINCREMENT,
				Extension TEXT NOT NULL UNIQUE CHECK (Extension LIKE '.%'), ContentType TEXT NOT NULL, Category TEXT NOT NULL,
				AllowInlineView INTEGER NOT NULL DEFAULT 0, MaxSizeMb INTEGER CHECK (MaxSizeMb IS NULL OR MaxSizeMb > 0),
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00',
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE fmg.Folders (FolderId INTEGER PRIMARY KEY AUTOINCREMENT,
				ParentFolderId INTEGER REFERENCES Folders (FolderId), FolderName TEXT NOT NULL, Description TEXT,
				IsDeleted INTEGER NOT NULL DEFAULT 0, DeletedBy INTEGER, DeletedAt TEXT,
				CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL, UpdatedBy INTEGER, UpdatedAt TEXT,
				CHECK (ParentFolderId IS NULL OR ParentFolderId <> FolderId));
			CREATE UNIQUE INDEX fmg.UX_Folders_Parent_Name_Active ON Folders (ParentFolderId, FolderName) WHERE IsDeleted = 0;
			CREATE TABLE fmg.Files (FileId INTEGER PRIMARY KEY AUTOINCREMENT, FolderId INTEGER REFERENCES Folders (FolderId),
				FileName TEXT NOT NULL, Description TEXT, FileTypeId INTEGER REFERENCES AllowedFileTypes (FileTypeId),
				Extension TEXT NOT NULL, ContentType TEXT NOT NULL, SizeBytes INTEGER NOT NULL CHECK (SizeBytes >= 0),
				Checksum TEXT, StoragePath TEXT NOT NULL, StoredFileName TEXT NOT NULL UNIQUE,
				UploadedBy INTEGER NOT NULL, UploadedAt TEXT NOT NULL, IsDeleted INTEGER NOT NULL DEFAULT 0,
				DeletedBy INTEGER, DeletedAt TEXT, UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE UNIQUE INDEX fmg.UX_Files_Folder_Name_Active ON Files (FolderId, FileName) WHERE IsDeleted = 0;
			CREATE TABLE fmg.ActivityLog (ActivityId INTEGER PRIMARY KEY AUTOINCREMENT,
				FileId INTEGER REFERENCES Files (FileId), FolderId INTEGER REFERENCES Folders (FolderId),
				Action TEXT NOT NULL CHECK (Action IN ('PERMISSION_CHANGE', 'DOWNLOAD', 'VIEW', 'PURGE', 'RESTORE', 'DELETE',
					'EDIT', 'MOVE', 'RENAME', 'UPLOAD', 'CREATE')),
				OldValue TEXT, NewValue TEXT, PerformedBy INTEGER NOT NULL, PerformedAt TEXT NOT NULL,
				CHECK ((FileId IS NOT NULL AND FolderId IS NULL) OR (FileId IS NULL AND FolderId IS NOT NULL)));

			INSERT INTO fmg.AllowedFileTypes (Extension, ContentType, Category, AllowInlineView, MaxSizeMb) VALUES
				('.pdf', 'application/pdf', 'Document', 1, 50),
				('.doc', 'application/msword', 'Document', 0, 50),
				('.docx', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', 'Document', 0, 50),
				('.xls', 'application/vnd.ms-excel', 'Spreadsheet', 0, 50),
				('.xlsx', 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet', 'Spreadsheet', 0, 50),
				('.csv', 'text/csv', 'Spreadsheet', 0, 50),
				('.ppt', 'application/vnd.ms-powerpoint', 'Presentation', 0, 100),
				('.pptx', 'application/vnd.openxmlformats-officedocument.presentationml.presentation', 'Presentation', 0, 100),
				('.txt', 'text/plain', 'Text', 1, 10),
				('.jpg', 'image/jpeg', 'Image', 1, 20),
				('.jpeg', 'image/jpeg', 'Image', 1, 20),
				('.png', 'image/png', 'Image', 1, 20),
				('.gif', 'image/gif', 'Image', 1, 20),
				('.mp4', 'video/mp4', 'Video', 1, 500),
				('.mp3', 'audio/mpeg', 'Audio', 1, 100);
			""");
	}

	public ScorecardDb Db { get; }

	public string FilesRoot { get; } = Path.Combine(Path.GetTempPath(), "ct-fmg-files-" + Guid.NewGuid().ToString("N"));

	private string ContentRoot { get; } = Path.Combine(Path.GetTempPath(), "ct-fmg-content-" + Guid.NewGuid().ToString("N"));

	/// <summary>The store's real disk folder for the File Manager purpose.</summary>
	public string PurposeFolder => Path.Combine(FilesRoot, FilePurposes.Folder(FilePurpose.FileManager));

	/// <summary>One HTTP request as <paramref name="employeeId"/> (null = a login with no HRIS id) with <paramref name="codes"/> (default ADMIN).</summary>
	public AsyncServiceScope Request(int? employeeId = Admin, params string[] codes)
	{
		var scope = Db.Request(Admin, AccessTypeCodes.Admin);
		var session = scope.ServiceProvider.GetRequiredService<FmgSession>();
		session.EmployeeId = employeeId;
		session.Codes = codes.Length > 0 ? codes : [AccessTypeCodes.Admin];
		return scope;
	}

	public async Task<T> As<T>(Func<IServiceProvider, Task<T>> action, int? employeeId = Admin, params string[] codes)
	{
		await using var scope = Request(employeeId, codes);
		return await action(scope.ServiceProvider);
	}

	public Task<T> Service<T>(Func<IFileManagerService, Task<T>> action) =>
		As(sp => action(sp.GetRequiredService<IFileManagerService>()));

	public Task<T> Trash<T>(Func<IFileManagerTrashService, Task<T>> action) =>
		As(sp => action(sp.GetRequiredService<IFileManagerTrashService>()));

	public Task<T> Files<T>(Func<IFileManagerFileService, Task<T>> action) =>
		As(sp => action(sp.GetRequiredService<IFileManagerFileService>()));

	public static FileUpload Upload(string name, byte[] content) => new(name, () => new MemoryStream(content));

	public async Task<int> CreateFolderAsync(string name, int? parentId = null) =>
		(await Service(s => s.CreateFolderAsync(new CreateFileManagerFolderRequest { Name = name, ParentFolderId = parentId }))).Data!.FolderId;

	public async Task<int> UploadAsync(string name, int? folderId = null, byte[]? content = null) =>
		(await Service(s => s.UploadAsync(new UploadFileManagerFilesRequest { FolderId = folderId },
			[Upload(name, content ?? PdfBytes)]))).Data!.Single().FileId;

	/// <summary>Files written under the File Manager purpose folder (the store's real disk).</summary>
	public string[] StoredFiles() => Directory.Exists(PurposeFolder) ? Directory.GetFiles(PurposeFolder) : [];

	public string StoredFileName(int fileId) => Text("Files", "StoredFileName", $"FileId = {fileId}")!;

	public bool OnDisk(int fileId) => File.Exists(Path.Combine(PurposeFolder, StoredFileName(fileId)));

	public long Count(string table, string where = "1 = 1") => Db.Scalar($"SELECT COUNT(*) FROM fmg.{table} WHERE {where}");

	public string? Text(string table, string column, string where) =>
		Db.Text($"SELECT CAST({column} AS TEXT) FROM fmg.{table} WHERE {where}");

	public void Dispose()
	{
		Db.Dispose();
		foreach (var dir in new[] { FilesRoot, ContentRoot })
			if (Directory.Exists(dir)) Directory.Delete(dir, true);
	}

	private sealed class FmgSession
	{
		public int? EmployeeId { get; set; }
		public IReadOnlyCollection<string> Codes { get; set; } = [];
	}
}
