namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>fmg.ActivityLog.Action values the File Manager writes (CK_ActivityLog_Action; VIEW / DOWNLOAD are not logged, R16).</summary>
public static class FileManagerActions
{
	public const string Create = "CREATE";
	public const string Upload = "UPLOAD";
	public const string Rename = "RENAME";
	public const string Move = "MOVE";
	public const string Delete = "DELETE";
	public const string Restore = "RESTORE";
	public const string Purge = "PURGE";
}

/// <summary>The kinds of item in the Trash.</summary>
public static class FileManagerItemTypes
{
	public const string Folder = "folder";
	public const string File = "file";
}

// ---- requests -----------------------------------------------------------------------------------

/// <summary>POST /api/file-manager/folders.</summary>
public sealed record CreateFileManagerFolderRequest
{
	/// <summary>Null = the top level.</summary>
	public int? ParentFolderId { get; init; }

	/// <summary>Trimmed, 1 to 255 characters, none of \ / : * ? " &lt; &gt; |, not . or .. (BR-FMG-002).</summary>
	public string? Name { get; init; }
}

/// <summary>PUT /api/file-manager/folders/{id}/rename and /files/{id}/rename. A file keeps its extension.</summary>
public sealed record RenameFileManagerItemRequest
{
	public string? Name { get; init; }
}

/// <summary>PUT /api/file-manager/folders/{id}/move and /files/{id}/move.</summary>
public sealed record MoveFileManagerItemRequest
{
	/// <summary>Null = the top level.</summary>
	public int? TargetFolderId { get; init; }
}

/// <summary>POST /api/file-manager/files, multipart/form-data: <c>FolderId</c> plus the files in <c>files</c>.</summary>
public sealed record UploadFileManagerFilesRequest
{
	/// <summary>Null = the top level.</summary>
	public int? FolderId { get; init; }
}

// ---- responses ----------------------------------------------------------------------------------

/// <summary>One live folder of the tree (flat; the client builds the tree from ParentFolderId).</summary>
public sealed record FileManagerFolderNodeDto(int FolderId, int? ParentFolderId, string FolderName);

/// <summary>One step of a breadcrumb, top level first.</summary>
public sealed record FileManagerBreadcrumbDto(int FolderId, string FolderName);

/// <summary>A live sub-folder in a folder listing.</summary>
public sealed record FileManagerFolderItemDto
{
	public int FolderId { get; init; }
	public int? ParentFolderId { get; init; }
	public string FolderName { get; init; } = string.Empty;
	public DateTime CreatedAt { get; init; }

	/// <summary>Live sub-folders plus live files directly inside.</summary>
	public int ItemCount { get; init; }

	/// <summary>Bytes of the live files in the folder and every live sub-folder below it (the old listing's recursive size).</summary>
	public long SizeBytes { get; init; }
}

/// <summary>A live file in a folder listing.</summary>
public sealed record FileManagerFileItemDto
{
	public int FileId { get; init; }
	public int? FolderId { get; init; }
	public string FileName { get; init; } = string.Empty;

	/// <summary>Lowercase with its dot (".pdf").</summary>
	public string Extension { get; init; } = string.Empty;
	public string ContentType { get; init; } = string.Empty;
	public long SizeBytes { get; init; }
	public DateTime UploadedAt { get; init; }

	/// <summary>BR-FMG-004: <c>GET /files/{id}/view</c> answers inline (otherwise it is an attachment).</summary>
	public bool ViewInline { get; init; }
}

/// <summary>GET /api/file-manager/folders/root and /folders/{id}: sub-folders then files, with the breadcrumb.</summary>
public sealed record FileManagerFolderContentsDto
{
	/// <summary>Null for the top level.</summary>
	public int? FolderId { get; init; }

	/// <summary>Null for the top level.</summary>
	public string? FolderName { get; init; }
	public int? ParentFolderId { get; init; }

	/// <summary>Top level first, ending with this folder; empty for the top level.</summary>
	public IReadOnlyList<FileManagerBreadcrumbDto> Breadcrumb { get; init; } = [];
	public IReadOnlyList<FileManagerFolderItemDto> Folders { get; init; } = [];
	public IReadOnlyList<FileManagerFileItemDto> Files { get; init; } = [];
}

/// <summary>A top-level item in the Trash (BR-FMG-003).</summary>
public sealed record FileManagerTrashItemDto
{
	/// <summary>One of <see cref="FileManagerItemTypes"/>.</summary>
	public string ItemType { get; init; } = string.Empty;
	public int Id { get; init; }
	public string Name { get; init; } = string.Empty;

	/// <summary>Files only.</summary>
	public string? Extension { get; init; }

	/// <summary>Files only.</summary>
	public long? SizeBytes { get; init; }

	/// <summary>Where it was: the parent folder's path ("Forms / 2026"); empty for the top level.</summary>
	public string Location { get; init; } = string.Empty;
	public DateTime DeletedAt { get; init; }

	/// <summary>HRIS employee id of who deleted it.</summary>
	public int? DeletedBy { get; init; }

	/// <summary>The HRIS name of <see cref="DeletedBy"/> ("Employee #id" when HRIS does not know it; null with no id).</summary>
	public string? DeletedByName { get; init; }
}

/// <summary>GET /api/file-manager/allowed-types: what the upload dialog may offer (R14: active rows the file store can verify).</summary>
/// <param name="Extension">Lowercase with its dot (".pdf").</param>
/// <param name="ContentType">The row's content type.</param>
/// <param name="MaxBytes">The smaller of the row's MaxSizeMb and the FileManager purpose's default limit.</param>
public sealed record FileManagerAllowedTypeDto(string Extension, string ContentType, long MaxBytes);

/// <summary>A file to send back: the controller sets the headers from <see cref="Inline"/> (BR-FMG-004).</summary>
/// <param name="Content">The stored file, opened for reading; the response disposes it.</param>
/// <param name="ContentType">From the stored row, never sniffed.</param>
/// <param name="FileName">The original name, cleaned like the siblings' download names.</param>
/// <param name="Inline">True only from <see cref="FileManagerServing.IsInline"/> on the view route.</param>
public sealed record FileManagerFileContent(Stream Content, string ContentType, string FileName, bool Inline);
