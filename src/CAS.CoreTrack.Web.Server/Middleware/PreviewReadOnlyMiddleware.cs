using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Web.Server.Authorization;

namespace CAS.CoreTrack.Web.Server.Middleware;

/// <summary>
/// Admin role previews are read-only (Plan 00 Task 9): while a preview is honoured, any request
/// that is not GET, HEAD or OPTIONS is refused with 409 "Preview is read-only" before an endpoint
/// runs, unless the endpoint is explicitly marked <see cref="ReadDuringPreviewAttribute"/> (a read
/// that travels as POST, e.g. a DataTable <c>POST .../table</c>). The refusal is a
/// <see cref="ConflictException"/>, so <see cref="ExceptionHandlingMiddleware"/> writes it in exactly
/// the envelope every other 409 has.
/// </summary>
/// <remarks>
/// Middleware rather than a global MVC filter: it sits after UseRouting (so the matched endpoint
/// and its metadata are known) and UseAuthentication/UseAuthorization (so the user is known and
/// anonymous callers have already been turned away), and before the endpoint middleware, so it
/// covers every endpoint the app will ever map (controllers, minimal APIs, hubs, file endpoints),
/// not only MVC actions, and it runs before model binding, validation and every action filter.
/// Deny-by-default: no path prefixes, only endpoint metadata opts a write method out. It never
/// reads the header: whether a preview is honoured comes from
/// <see cref="ICurrentUser.GetPreviewAsync"/> (the effective-access seam), memoised per request,
/// and a non-Admin's header is never honoured, so it never triggers the block.
/// </remarks>
public sealed class PreviewReadOnlyMiddleware(RequestDelegate next)
{
	public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
	{
		if (!IsRead(context.Request.Method)
			&& context.GetEndpoint()?.Metadata.GetMetadata<ReadDuringPreviewAttribute>() is null
			&& (await currentUser.GetPreviewAsync(context.RequestAborted)).IsActive)
			throw new ConflictException(AccessPreview.ReadOnlyMessage);

		await next(context);
	}

	private static bool IsRead(string method) =>
		HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
}
