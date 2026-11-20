namespace CAS.CoreTrack.Application.Features.UserAccesses;

/// <summary>
/// One app.UserAccess row: a user holding one access type. A user may hold several.
/// Init properties rather than a positional record: the table filters and sorts on this
/// projection, and EF can only bind member access through a member initialiser.
/// </summary>
public sealed record UserAccessDto
{
	public int Id { get; init; }
	public int UserId { get; init; }
	public string UserFullName { get; init; } = string.Empty;
	public string UserEmail { get; init; } = string.Empty;
	public int UserAccessTypeId { get; init; }
	public string AccessTypeCode { get; init; } = string.Empty;
	public string AccessTypeName { get; init; } = string.Empty;
	public bool IsActive { get; init; }
	public DateTime CreatedAt { get; init; }
}

public sealed record CreateUserAccessRequest(int UserId, int UserAccessTypeId);

public sealed record UpdateUserAccessRequest(int UserAccessTypeId, bool IsActive);
