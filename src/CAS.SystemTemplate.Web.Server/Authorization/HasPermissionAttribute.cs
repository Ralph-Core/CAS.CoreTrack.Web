using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CAS.SystemTemplate.Web.Server.Authorization;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class HasPermissionAttribute(string permission) : Attribute, IFilterFactory
{
	public bool IsReusable => false;

	public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) =>
		new PermissionFilter(serviceProvider.GetRequiredService<ICurrentUser>(), permission);
}

// Async, not IAuthorizationFilter: resolving permissions queries the database, and
// blocking on that from the synchronous filter deadlocks against the DbContext's
// retry-on-failure execution strategy.
internal sealed class PermissionFilter(ICurrentUser currentUser, string permission)
	: IAsyncAuthorizationFilter
{
	public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
	{
		if (!await currentUser.HasPermissionAsync(permission, context.HttpContext.RequestAborted))
			throw new ForbiddenException($"Missing permission '{permission}'.");
	}
}
