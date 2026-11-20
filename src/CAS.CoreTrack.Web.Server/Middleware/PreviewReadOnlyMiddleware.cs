using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Web.Server.Middleware;

/// <summary>
/// Admin role previews are read-only (Plan 00 Task 9): while a preview is honoured, any request
/// that is not GET, HEAD or OPTIONS is refused with 409 "Preview is read-only" before an endpoint
/// runs. The refusal is a <see cref="ConflictException"/>, so <see cref="ExceptionHandlingMiddleware"/>
/// writes it in exactly the envelope every other 409 has.
/// </summary>
/// <remarks>
/// Middleware rather than a global MVC filter: it sits after UseAuthentication/UseAuthorization
/// (so the user is known and anonymous callers have already been turned away) and before the
/// endpoint middleware, so it covers every endpoint the app will ever map (controllers, minimal
/// APIs, hubs, file endpoints), not only MVC actions, and it runs before model binding, validation
/// and every action filter. It never reads the header: whether a preview is honoured comes from
/// <see cref="ICurrentUser.GetPreviewAsync"/> (the effective-access seam), memoised per request,
/// and a non-Admin's header is never honoured, so it never triggers the block.
/// </remarks>
public sealed class PreviewReadOnlyMiddleware(RequestDelegate next)
{
	/// <summary>
	/// Write endpoints a preview may still call. Empty: no auth endpoint POSTs today
	/// (verify_token, user_menus and user_menu_paths are GETs; sign-in is the identity server's,
	/// and there is no logout or token-refresh endpoint here). Add a path only for an endpoint
	/// that changes no CoreTrack data, e.g. a future logout.
	/// </summary>
	private static readonly PathString[] AllowedDuringPreview = [];

	public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
	{
		var request = context.Request;

		if (!IsRead(request.Method)
			&& !AllowedDuringPreview.Any(path => request.Path.StartsWithSegments(path))
			&& (await currentUser.GetPreviewAsync(context.RequestAborted)).IsActive)
			throw new ConflictException(AccessPreview.ReadOnlyMessage);

		await next(context);
	}

	private static bool IsRead(string method) =>
		HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
}
