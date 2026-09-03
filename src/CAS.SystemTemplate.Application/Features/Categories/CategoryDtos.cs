namespace CAS.SystemTemplate.Application.Features.Categories;

public sealed record CategoryDto(
	int Id,
	string Name,
	string? Description,
	bool IsActive,
	DateTime CreatedAt,
	DateTime? UpdatedAt);

public sealed record CreateCategoryRequest(string Name, string? Description);

public sealed record UpdateCategoryRequest(string Name, string? Description, bool IsActive);
