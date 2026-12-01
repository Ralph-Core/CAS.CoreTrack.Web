using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CAS.CoreTrack.Web.Server.Authorization;

/// <summary>
/// The caller must hold AT LEAST ONE of the permissions (403 otherwise). <see cref="HasPermissionAttribute"/> takes one
/// code, and stacking it means ALL of them; this is the "either" case, e.g. a policy file read by a manager
/// (<c>policy.view</c>) or an assignee (<c>policy.acknowledge</c>, Plan 06 R7). The service then decides the record
/// access (404 / 409) as usual.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class HasAnyPermissionAttribute(params string[] permissions) : Attribute, IFilterFactory
{
	public IReadOnlyList<string> Permissions { get; } = permissions.Length > 0
		? permissions
		: throw new ArgumentException("Name at least one permission.", nameof(permissions));

	public bool IsReusable => false;

	public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) =>
		new AnyPermissionFilter(serviceProvider.GetRequiredService<ICurrentUser>(), Permissions);
}

// Async for the same reason as PermissionFilter (permissions are resolved from the database).
internal sealed class AnyPermissionFilter(ICurrentUser currentUser, IReadOnlyList<string> permissions)
	: IAsyncAuthorizationFilter
{
	public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
	{
		foreach (var permission in permissions)
			if (await currentUser.HasPermissionAsync(permission, context.HttpContext.RequestAborted))
				return;

		throw new ForbiddenException($"Missing permission: one of '{string.Join("', '", permissions)}'.");
	}
}
