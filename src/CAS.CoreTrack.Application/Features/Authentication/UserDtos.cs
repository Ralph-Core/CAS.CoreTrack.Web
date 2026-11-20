using System.Text.Json.Serialization;

namespace CAS.CoreTrack.Application.Features.Authentication;

// A record, not a class: verify_token layers access onto the repository's result with a
// `with` expression, which keeps UserDto's properties init-only.
public sealed record UserDto
{
	public int UserId { get; init; }
	public int ReferenceId { get; init; }
	public string? FirstName { get; init; }
	public string? LastName { get; init; }
	public string Email { get; init; } = string.Empty;
	public string FullName => $"{FirstName} {LastName}".Trim();
	public int? DepartmentId { get; init; }

	/// <summary>UserAccessTypeId of the highest-ranked effective access type (lowest DisplayOrder);
	/// 0 when that type is not an active row. Display only: decisions use <see cref="AccessTypes"/>.</summary>
	public int UserAccessId { get; init; }

	/// <summary>Display name of the same type. Display only.</summary>
	public string AccessType { get; init; } = string.Empty;

	/// <summary>Effective AccessTypeCodes (ADR 0005; D1), from <c>ICurrentUser.GetAccessTypeCodesAsync</c>.</summary>
	public IReadOnlyCollection<string> AccessTypes { get; init; } = [];

	/// <summary>Resolved from this application's own tables, not from the token —
	/// see <c>CurrentUser.GetPermissionsAsync</c>. The client's usePermission reads this.</summary>
	public IReadOnlyCollection<string> Permissions { get; init; } = [];

	/// <summary>The honoured Admin preview code (AGENT or HR_PERSONNEL), or null. Always serialised,
	/// null included, despite the API's WhenWritingNull default: the client contract is <c>string | null</c>.</summary>
	[JsonIgnore(Condition = JsonIgnoreCondition.Never)]
	public string? Preview { get; init; }

	/// <summary>True when the caller's REAL access types (ignoring any preview) include ADMIN.</summary>
	public bool CanPreview { get; init; }
}

/// <summary>
/// The user_menus payload: the menu tree plus the effective access type codes it was built for,
/// the honoured Admin preview (null when none; always serialised) and whether the caller may preview.
/// </summary>
public sealed record UserMenusDto(
	IReadOnlyCollection<string> AccessTypes,
	List<UserSystemMenuDto> Menus,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Preview,
	bool CanPreview);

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
