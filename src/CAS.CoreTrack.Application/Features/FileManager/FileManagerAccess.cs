using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>The permission codes the File Manager controller gates on (identical strings on the client).</summary>
public static class FileManagerPermissions
{
	public const string View = "filemanager.view";
	public const string Create = "filemanager.create";
	public const string Edit = "filemanager.edit";
	public const string Delete = "filemanager.delete";
}

/// <summary>
/// BR-FMG-001 / ruling R13: the File Manager is for Administrators only. <c>[HasPermission("filemanager.*")]</c> gates
/// each action (403 when the code is missing); every service method then calls <see cref="EnsureFileManagerAdminAsync"/>
/// FIRST, so a holder of a <c>filemanager.*</c> code whose EFFECTIVE access types lack ADMIN is refused with 409 (the
/// precedent of <see cref="SystemConfigurationAccess"/>: 403 is only a missing permission code). Effective means an
/// Admin previewing a Team Lead is refused, as the menu is. <c>fmg.FolderPermissions</c> is mapped and unused
/// (BR-SIG-009).
/// </summary>
public static class FileManagerAccess
{
	public const string AdminOnlyMessage = "File Manager is for Administrators only.";

	/// <summary>
	/// ADR 0010 (the Policies precedent, task-3a-report "Login with no HRIS id"): a login with no HRIS employee id changes
	/// nothing. The same text AuditableEntityInterceptor answers (403), given before any file is stored, because every
	/// fmg who-column (UploadedBy, DeletedBy, PerformedBy) is a NOT NULL HRIS id the service writes itself.
	/// </summary>
	public const string NotAnEmployeeMessage = "Only HRIS employees can change CoreTrack data, and this login is not linked to one.";

	/// <summary>BR-FMG-001: 409 unless the caller's EFFECTIVE access-type codes include ADMIN.</summary>
	public static async Task EnsureFileManagerAdminAsync(this ICurrentUser currentUser, CancellationToken ct)
	{
		var codes = await currentUser.GetAccessTypeCodesAsync(ct);
		if (!codes.Contains(AccessTypeCodes.Admin))
			throw new ConflictException(AdminOnlyMessage);
	}

	/// <summary>
	/// The guard, then the caller's HRIS id for the who-columns (R16): a login with none gets 403 before anything is
	/// stored or written.
	/// </summary>
	public static async Task<int> FileManagerActorAsync(this ICurrentUser currentUser, CancellationToken ct)
	{
		await currentUser.EnsureFileManagerAdminAsync(ct);
		return await currentUser.GetEmployeeIdAsync(ct) ?? throw new ForbiddenException(NotAnEmployeeMessage);
	}
}
