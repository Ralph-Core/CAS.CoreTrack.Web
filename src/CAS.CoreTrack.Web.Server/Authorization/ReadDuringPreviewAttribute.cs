namespace CAS.CoreTrack.Web.Server.Authorization;

/// <summary>
/// Marks a non-GET action as a READ, so an Admin role preview (which refuses every write with
/// 409 "Preview is read-only", see <c>PreviewReadOnlyMiddleware</c>) still lets it through.
/// Exists for the template's DataTable endpoints, which list via <c>POST .../table</c> because the
/// paging/sort/search request travels in the body.
/// </summary>
/// <remarks>
/// <para><b>Only for actions whose whole service call is side-effect free:</b> no insert, update,
/// delete, signature, upload, email, file write or status change, directly or indirectly. The
/// preview's read-only guarantee rests on this attribute being true; putting it on anything that
/// writes reopens writes for every previewing Admin.</para>
/// <para>Method-level only, never on a controller. Deny-by-default: an action without it is a
/// write. A reflection test (<c>PreviewEndpointMetadataTests</c>) keeps it on every
/// <c>[HttpPost("table")]</c> action and off every Create/Update/Delete/Toggle/Activate/Deactivate/
/// Sign/Upload action and every PUT/PATCH/DELETE action. The module generator emits it on
/// generated table actions.</para>
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class ReadDuringPreviewAttribute : Attribute;
