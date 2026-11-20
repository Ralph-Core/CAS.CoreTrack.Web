using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>
/// Security audit M2: System Configuration (menus, access types, access grants) decides who is an
/// Admin, so its writes need more than <c>[HasPermission("systemsettings.*")]</c>. A caller who holds
/// a write code through any other type (e.g. a later settings page reusing <c>systemsettings.edit</c>)
/// could otherwise grant themselves ADMIN. Every write in <c>SystemMenuService</c>,
/// <c>UserAccessTypeService</c> and <c>UserAccessService</c> calls <see cref="EnsureRealAdminAsync"/> first.
/// </summary>
public static class SystemConfigurationAccess
{
	public const string RealAdminOnlyMessage = "Only an Administrator can change System Configuration.";

	/// <summary>
	/// 409 unless the caller's REAL access types include ADMIN. 409, not 403: 403 is reserved for a
	/// missing <c>[HasPermission]</c> code (ADR 0006), and this caller holds the code but breaks a rule.
	/// </summary>
	public static async Task EnsureRealAdminAsync(this ICurrentUser currentUser, CancellationToken ct)
	{
		if (!await currentUser.IsRealAdminAsync(ct))
			throw new ConflictException(RealAdminOnlyMessage);
	}
}
