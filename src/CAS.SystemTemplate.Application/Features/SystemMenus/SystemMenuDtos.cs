namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public sealed record SystemMenuDto(
	int Id,
	int UserAccessTypeId,
	string AccessType,
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentId,
	string? ParentName,
	bool? IsParent,
	bool? IsSubParent,
	int? OrderBy);

public sealed record CreateSystemMenuRequest(
	int UserAccessTypeId,
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentId,
	bool? IsParent,
	bool? IsSubParent,
	int? OrderBy);

public sealed record UpdateSystemMenuRequest(
	int UserAccessTypeId,
	string MenuName,
	string MenuPath,
	string? MenuIcon,
	int? ParentId,
	bool? IsParent,
	bool? IsSubParent,
	int? OrderBy);
