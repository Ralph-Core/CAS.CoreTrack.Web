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

internal sealed class PermissionFilter(ICurrentUser currentUser, string permission) : IAuthorizationFilter
{
	public void OnAuthorization(AuthorizationFilterContext context)
	{
		if (!currentUser.HasPermission(permission))
			throw new ForbiddenException($"Missing permission '{permission}'.");
	}
}
