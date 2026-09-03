using CAS.SystemTemplate.Domain.Enums;

namespace CAS.SystemTemplate.Application.Features.Items;

public sealed record ItemDto(
	int Id,
	string Name,
	string? Description,
	int CategoryId,
	string CategoryName,
	decimal UnitPrice,
	int Quantity,
	ItemStatus Status,
	bool IsActive,
	DateTime CreatedAt,
	DateTime? UpdatedAt);

public sealed record CreateItemRequest(
	string Name, string? Description, int CategoryId, decimal UnitPrice, int Quantity, ItemStatus Status);

public sealed record UpdateItemRequest(
	string Name, string? Description, int CategoryId, decimal UnitPrice, int Quantity,
	ItemStatus Status, bool IsActive);
