namespace CAS.CoreTrack.Application.Features.SystemMenus;

/// <summary>
/// One app.SystemMenus row (each menu once; ADR 0005) with the active access types it is granted
/// to through app.UserAccessTypeMenus. Init properties rather than a positional record: the table
/// sorts on this projection, and EF binds member access through a member initialiser.
/// </summary>
public sealed record SystemMenuDto
{
	public int Id { get; init; }
	public string MenuName { get; init; } = string.Empty;
	public string MenuPath { get; init; } = string.Empty;
	public string? MenuIcon { get; init; }
	public int? ParentMenuId { get; init; }
	public string? ParentMenuName { get; init; }
	public bool IsParent { get; init; }
	public bool IsSubParent { get; init; }
	public int? DisplayOrder { get; init; }
	public bool IsActive { get; init; }

	/// <summary>Active access types that see this menu, ordered by DisplayOrder (the multi-select value).</summary>
	public IReadOnlyList<int> UserAccessTypeIds { get; init; } = [];

	/// <summary>Display names of the same types, in the same order.</summary>
	public IReadOnlyList<string> AccessTypeNames { get; init; } = [];
}

/// <summary><paramref name="UserAccessTypeIds"/> is the full set of access types that see the menu.</summary>
public sealed record CreateSystemMenuRequest(
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentMenuId,
	bool IsParent,
	bool IsSubParent,
	int? DisplayOrder,
	IReadOnlyList<int> UserAccessTypeIds);

/// <summary><paramref name="UserAccessTypeIds"/> replaces the set of active access types that see the menu.</summary>
public sealed record UpdateSystemMenuRequest(
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentMenuId,
	bool IsParent,
	bool IsSubParent,
	int? DisplayOrder,
	IReadOnlyList<int> UserAccessTypeIds,
	bool IsActive);
