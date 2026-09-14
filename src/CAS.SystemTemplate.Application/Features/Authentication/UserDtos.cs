namespace CAS.SystemTemplate.Application.Features.Authentication;

// A record, not a class: verify_token layers permissions onto the repository's result
// with a `with` expression, which keeps UserDto's properties init-only.
public sealed record UserDto
{
	public int UserId { get; init; }
	public int ReferenceId { get; init; }
	public string? FirstName { get; init; }
	public string? LastName { get; init; }
	public string Email { get; init; } = string.Empty;
	public string FullName => $"{FirstName} {LastName}".Trim();
	public int? DepartmentId { get; init; }
	public int UserAccessId { get; init; }
	public string AccessType { get; init; } = string.Empty;

	/// <summary>Resolved from this application's own tables, not from the token —
	/// see <c>CurrentUser.Permissions</c>. The client's usePermission reads this.</summary>
	public IReadOnlyCollection<string> Permissions { get; init; } = [];
}

public sealed class UserSystemMenuDto
{
	public int MenuId { get; init; }
	public string MenuName { get; init; } = string.Empty;
	public string Path { get; init; } = string.Empty;
	public string? Icon { get; init; }
	public int? ParentId { get; init; }
	public bool? IsParent { get; init; }
	public bool? IsSubParent { get; init; }
	public List<UserSystemMenuDto> SubMenus { get; set; } = [];
}
