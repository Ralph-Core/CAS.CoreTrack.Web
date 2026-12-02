namespace CAS.CoreTrack.Application.Features.Ovr;

// BR-OVR-006: the OVR setup (Admin only). Every list shares Id / Code / Name / Description / DisplayOrder / IsActive so
// one client screen can serve them. The setup lists return retired rows too (IsActive = false) so Admin can reactivate
// them; only the report form's cascade (GET /cascade) is limited to available rows (ADR 0002).

/// <summary>ovr.ViolationTypes: the VIOLATION checkboxes. <c>RequiresExplanation</c> = "Others (please specify)".</summary>
public sealed record OvrViolationTypeDto
{
	public int Id { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public string? Description { get; init; }
	public bool RequiresExplanation { get; init; }
	public int? DisplayOrder { get; init; }
	public bool IsActive { get; init; }
}

public sealed record CreateOvrViolationTypeRequest(string Code, string Name, string? Description, bool RequiresExplanation, int? DisplayOrder);

public sealed record UpdateOvrViolationTypeRequest(string Code, string Name, string? Description, bool RequiresExplanation, int? DisplayOrder, bool IsActive);

/// <summary>ovr.OffenseLevels (the table has no description).</summary>
public sealed record OvrOffenseLevelDto
{
	public int Id { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public int? DisplayOrder { get; init; }
	public bool IsActive { get; init; }
}

public sealed record CreateOvrOffenseLevelRequest(string Code, string Name, int? DisplayOrder);

public sealed record UpdateOvrOffenseLevelRequest(string Code, string Name, int? DisplayOrder, bool IsActive);

/// <summary>ovr.SanctionTypes.</summary>
public sealed record OvrSanctionTypeDto
{
	public int Id { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public string? Description { get; init; }
	public int? DisplayOrder { get; init; }
	public bool IsActive { get; init; }
}

public sealed record CreateOvrSanctionTypeRequest(string Code, string Name, string? Description, int? DisplayOrder);

public sealed record UpdateOvrSanctionTypeRequest(string Code, string Name, string? Description, int? DisplayOrder, bool IsActive);

/// <summary>
/// ovr.OffenseItems: the POLICY VIOLATION checkboxes of a violation + level pair. ViolationName / OffenseLevelName are
/// joined for the screen. A level's "Others" item has no violation (ViolationTypeId null) and RequiresExplanation set.
/// </summary>
public sealed record OvrOffenseItemDto
{
	public int Id { get; init; }
	public int? ViolationTypeId { get; init; }
	public string? ViolationName { get; init; }
	public int? OffenseLevelId { get; init; }
	public string? OffenseLevelName { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public string? Description { get; init; }
	public bool RequiresExplanation { get; init; }
	public int? DisplayOrder { get; init; }
	public bool IsActive { get; init; }
}

public sealed record CreateOvrOffenseItemRequest(int? ViolationTypeId, int OffenseLevelId, string Code, string Name,
	string? Description, bool RequiresExplanation, int? DisplayOrder);

public sealed record UpdateOvrOffenseItemRequest(int? ViolationTypeId, int OffenseLevelId, string Code, string Name,
	string? Description, bool RequiresExplanation, int? DisplayOrder, bool IsActive);

/// <summary>ovr.ViolationOffenseLevelMap: a level a violation offers. No IsActive; removing the row removes the pair.</summary>
public sealed record OvrLevelMapDto
{
	public int MapId { get; init; }
	public int ViolationTypeId { get; init; }
	public string ViolationName { get; init; } = string.Empty;
	public int OffenseLevelId { get; init; }
	public string OffenseLevelName { get; init; } = string.Empty;
}

public sealed record CreateOvrLevelMapRequest(int ViolationTypeId, int OffenseLevelId);

/// <summary>ovr.ViolationOffenseLevelSanctionMap: a sanction a violation + level offers. No IsActive.</summary>
public sealed record OvrSanctionMapDto
{
	public int MapId { get; init; }
	public int ViolationTypeId { get; init; }
	public string ViolationName { get; init; } = string.Empty;
	public int OffenseLevelId { get; init; }
	public string OffenseLevelName { get; init; } = string.Empty;
	public int SanctionTypeId { get; init; }
	public string SanctionName { get; init; } = string.Empty;
}

public sealed record CreateOvrSanctionMapRequest(int ViolationTypeId, int OffenseLevelId, int SanctionTypeId);
