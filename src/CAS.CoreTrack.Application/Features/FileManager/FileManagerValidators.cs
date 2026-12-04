using System.Globalization;
using ValidationException = CAS.CoreTrack.Application.Common.Exceptions.ValidationException;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>The File Manager texts; the old portal's where one existed (old-portal-policies.md §10).</summary>
public static class FileManagerMessages
{
	// BR-FMG-002 / ruling R16: names
	public const string NameRequired = "Enter a name.";
	public static readonly string NameTooLong = $"The name must be {FileManagerRules.MaxNameLength} characters or fewer.";
	public const string NameInvalid =
		"The name contains invalid characters. It cannot contain \\ / : * ? \" < > | or control characters, and cannot be . or ..";
	public const string ExtensionChanged = "The file extension cannot be changed.";
	public const string InvalidFolder = "Choose a valid folder.";

	// BR-FMG-002: unique names (old texts, FMS:226-227)
	public const string FolderNameTaken = "A folder with the same name already exists.";
	public const string FileNameTaken = "A file with the same name already exists.";
	public const string MoveIntoItself = "A folder cannot be moved into itself or one of its subfolders.";

	// BR-FMG-002: upload (old "No file uploaded", PC:~781)
	public const string NoFiles = "No file uploaded.";
	public static readonly string TooManyFiles = $"Upload at most {FileManagerRules.MaxFilesPerUpload} files at a time.";

	// BR-FMG-003: Trash, Restore, Purge
	public const string RestoreFolderFirst = "Restore its folder first.";
	public const string NotInTrash = "This item is not in the Trash.";
	public const string PurgedCannotRestore = "This item was purged and cannot be restored.";
	public const string AlreadyPurged = "This item was already purged.";
	public const string PurgeLiveItem = "Only items in the Trash can be purged.";

	// Success texts (old FMS:145-488 where one existed; delete is honest: to the Trash, not permanent)
	public const string FolderCreated = "Folder created successfully.";
	public const string FolderRenamed = "Folder renamed successfully.";
	public const string FolderMoved = "Folder moved successfully.";
	public const string FolderTrashed = "Folder moved to the Trash.";
	public const string FilesUploaded = "{0} file(s) uploaded successfully.";
	public const string FileRenamed = "File renamed successfully.";
	public const string FileMoved = "File moved successfully.";
	public const string FileTrashed = "File moved to the Trash.";
	public const string Restored = "Restored successfully.";
	public const string FilePurged = "File purged.";
	public const string FolderPurged = "Folder purged.";
}

/// <summary>Limits and name rules of the File Manager (BR-FMG-002, ruling R16).</summary>
public static class FileManagerRules
{
	/// <summary>fmg.Folders.FolderName / fmg.Files.FileName NVARCHAR(255).</summary>
	public const int MaxNameLength = 255;

	/// <summary>
	/// BR-FMG-002: files per upload request. Five at the FileManager purpose's 10 MB each, as Coaching's attachments;
	/// see <c>FileManagerController.UploadRequestLimit</c> for the request size against IIS's 30 MB default.
	/// </summary>
	public const int MaxFilesPerUpload = 5;

	/// <summary>The download base for a file whose stored name is unusable.</summary>
	public const string DefaultFileName = "file";

	/// <summary>The characters a name may not contain (R16), besides control and format characters.</summary>
	public static readonly IReadOnlySet<char> InvalidCharacters = new HashSet<char> { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };

	/// <summary>
	/// BR-FMG-002: the error for <paramref name="name"/> after trimming, or null when it is a valid name: 1 to 255
	/// characters, none of <see cref="InvalidCharacters"/>, no control characters (nor Unicode format characters, so a
	/// name cannot display its extension reversed, Plan 04 SEC L2), not "." or "..".
	/// </summary>
	public static string? NameError(string? name)
	{
		var trimmed = name?.Trim() ?? string.Empty;
		if (trimmed.Length == 0) return FileManagerMessages.NameRequired;
		if (trimmed.Length > MaxNameLength) return FileManagerMessages.NameTooLong;
		if (trimmed is "." or ".."
			|| trimmed.Any(c => InvalidCharacters.Contains(c) || char.IsControl(c)
				|| char.GetUnicodeCategory(c) == UnicodeCategory.Format))
			return FileManagerMessages.NameInvalid;
		return null;
	}

	/// <summary>The trimmed name, or a 400 keyed to <paramref name="field"/> (BR-FMG-002).</summary>
	public static string ValidName(string? name, string field = "Name") =>
		NameError(name) is { } error
			? throw new ValidationException(new Dictionary<string, string[]> { [field] = [error] })
			: name!.Trim();

	/// <summary>The text from the last dot of <paramref name="name"/> (".pdf"), lowercase; empty when there is none.</summary>
	public static string ExtensionOf(string name)
	{
		var dot = name.LastIndexOf('.');
		return dot < 0 ? string.Empty : name[dot..].ToLowerInvariant();
	}
}

/// <summary>BR-FMG-002: a valid name and, when given, a valid parent id. Lookups are the service's.</summary>
public sealed class CreateFileManagerFolderRequestValidator : AbstractValidator<CreateFileManagerFolderRequest>
{
	public CreateFileManagerFolderRequestValidator()
	{
		RuleFor(x => x.Name).Must(n => FileManagerRules.NameError(n) is null)
			.WithMessage(x => FileManagerRules.NameError(x.Name)!);
		RuleFor(x => x.ParentFolderId).Must(id => id is null or > 0).WithMessage(FileManagerMessages.InvalidFolder);
	}
}

/// <summary>BR-FMG-002: a valid name (the extension rule needs the stored file, so it is the service's).</summary>
public sealed class RenameFileManagerItemRequestValidator : AbstractValidator<RenameFileManagerItemRequest>
{
	public RenameFileManagerItemRequestValidator() =>
		RuleFor(x => x.Name).Must(n => FileManagerRules.NameError(n) is null)
			.WithMessage(x => FileManagerRules.NameError(x.Name)!);
}

/// <summary>BR-FMG-002: the target folder id when given (null = the top level).</summary>
public sealed class MoveFileManagerItemRequestValidator : AbstractValidator<MoveFileManagerItemRequest>
{
	public MoveFileManagerItemRequestValidator() =>
		RuleFor(x => x.TargetFolderId).Must(id => id is null or > 0).WithMessage(FileManagerMessages.InvalidFolder);
}

/// <summary>BR-FMG-002: the target folder id when given (null = the top level).</summary>
public sealed class UploadFileManagerFilesRequestValidator : AbstractValidator<UploadFileManagerFilesRequest>
{
	public UploadFileManagerFilesRequestValidator() =>
		RuleFor(x => x.FolderId).Must(id => id is null or > 0).WithMessage(FileManagerMessages.InvalidFolder);
}
