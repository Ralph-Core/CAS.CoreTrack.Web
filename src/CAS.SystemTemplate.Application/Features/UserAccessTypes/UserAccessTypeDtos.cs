namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

public sealed record UserAccessTypeDto(
	int Id,
	string AccessType,
	bool IsActive,
	int MenuCount,
	int ActiveGrantCount);

public sealed record CreateUserAccessTypeRequest(string AccessType);

public sealed record UpdateUserAccessTypeRequest(string AccessType, bool IsActive);
