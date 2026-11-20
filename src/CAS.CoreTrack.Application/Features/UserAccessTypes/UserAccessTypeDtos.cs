namespace CAS.CoreTrack.Application.Features.UserAccessTypes;

/// <summary>
/// app.UserAccessTypes. MenuCount counts active menus granted through an active
/// UserAccessTypeMenus row; ActiveGrantCount counts active UserAccess rows.
/// Init properties rather than a positional record: the table filters and sorts on this
/// projection, and EF can only bind member access through a member initialiser.
/// </summary>
public sealed record UserAccessTypeDto
{
	public int Id { get; init; }
	public string AccessTypeCode { get; init; } = string.Empty;
	public string AccessTypeName { get; init; } = string.Empty;
	public int? DisplayOrder { get; init; }
	public bool IsActive { get; init; }
	public int MenuCount { get; init; }
	public int ActiveGrantCount { get; init; }
}

/// <summary>AccessTypeCode is set here once and stored trimmed and upper-cased.</summary>
public sealed record CreateUserAccessTypeRequest(string AccessTypeCode, string AccessTypeName, int? DisplayOrder);

/// <summary>Carries no AccessTypeCode: the code is read-only after create (ADR 0005; codes drive
/// access checks, names are free to change).</summary>
public sealed record UpdateUserAccessTypeRequest(string AccessTypeName, int? DisplayOrder, bool IsActive);
