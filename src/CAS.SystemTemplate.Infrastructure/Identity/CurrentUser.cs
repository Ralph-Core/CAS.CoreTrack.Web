using CAS.SystemTemplate.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace CAS.SystemTemplate.Infrastructure.Identity;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
	private readonly Lazy<IReadOnlyCollection<string>> _permissions = new(() =>
	{
		var raw = accessor.HttpContext?.User.FindFirst("permissions")?.Value;

		return string.IsNullOrWhiteSpace(raw)
			? []
			: raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	});

	public int? UserId =>
		int.TryParse(accessor.HttpContext?.User.FindFirst("user_id")?.Value, out var id) ? id : null;

	public string? Email => accessor.HttpContext?.User.FindFirst("email")?.Value;

	public IReadOnlyCollection<string> Permissions => _permissions.Value;

	public bool HasPermission(string permission) =>
		Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
}
