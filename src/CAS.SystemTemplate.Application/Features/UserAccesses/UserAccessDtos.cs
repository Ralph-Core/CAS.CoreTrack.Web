namespace CAS.SystemTemplate.Application.Features.UserAccesses;

public sealed record UserAccessDto(
	int Id,
	int UserId,
	string UserFullName,
	string UserEmail,
	int UserAccessId,
	string AccessType,
	bool IsActive,
	DateTime CreatedDate);

public sealed record CreateUserAccessRequest(int UserId, int UserAccessId);

public sealed record UpdateUserAccessRequest(int UserAccessId, bool IsActive);
