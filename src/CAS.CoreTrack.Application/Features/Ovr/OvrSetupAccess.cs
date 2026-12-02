using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// BR-OVR-006: the OVR setup lists and maps are maintained by Admin only. <c>[HasPermission("ovrsettings.*")]</c> says
/// the caller's access type may use the action; this adds that the caller's REAL access types include ADMIN, so a
/// non-Admin who is ever granted an <c>ovrsettings.*</c> code (a mis-grant, a later reuse of the code) still cannot
/// change what every report offers. Every setup read and write calls it first. 409, not 403: 403 is reserved for a
/// missing permission (ADR 0006). While an Admin previews a narrower role the real type is still ADMIN, so this passes;
/// a preview is read-only because <c>PreviewReadOnlyMiddleware</c> refuses every non-read request (ADR 0007).
/// </summary>
public static class OvrSetupAccess
{
	public const string AdminOnlyMessage = "Only an Administrator can maintain the OVR setup.";

	public static async Task EnsureOvrSetupAdminAsync(this ICurrentUser currentUser, CancellationToken ct)
	{
		// BR-OVR-006: Admin only.
		if (!await currentUser.IsRealAdminAsync(ct))
			throw new ConflictException(AdminOnlyMessage);
	}
}
