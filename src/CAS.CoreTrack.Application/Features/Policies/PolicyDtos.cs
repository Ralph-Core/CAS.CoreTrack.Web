using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>Per-employee status of a document (BR-POL-004). There is no Pending / Completed on the document itself.</summary>
public static class PolicyStatuses
{
	public const string Acknowledged = "Acknowledged";
	public const string Pending = "Pending";
}

/// <summary>
/// The derived assignment-level label (BR-POL-002, ruling R3): Department over Business Unit over Specific Employees,
/// so employees added later to a department document keep the label "Department".
/// </summary>
public static class PolicyAssignmentLevels
{
	public const string Department = "Department";
	public const string BusinessUnit = "Business Unit";
	public const string SpecificEmployees = "Specific Employees";
}

/// <summary>Why Add Employees skipped an id (ruling R9; the first three are the old portal's, DPS:402-436).</summary>
public static class PolicySkipReasons
{
	public const string NotFound = "not_found";
	public const string AlreadyAcknowledged = "already_acknowledged";
	public const string AlreadyAssigned = "already_assigned";
	public const string OutsideDepartment = "outside_department";
}

/// <summary>The summary's status filter (ruling R10; default all, fixing OP§12.11).</summary>
public static class PolicySummaryFilters
{
	public const string All = "all";
	public const string Acknowledged = "acknowledged";
	public const string Pending = "pending";

	public static readonly IReadOnlyList<string> Values = [All, Acknowledged, Pending];
}

// ---- requests -----------------------------------------------------------------------------------

/// <summary>POST /api/policies/table (ruling R10): the Plan 02 table shape plus the Department filter.</summary>
public sealed class PolicyTableRequest : DataTableRequest
{
	/// <summary>Documents with at least one assignment row for this department.</summary>
	public int? DepartmentId { get; set; }
}

/// <summary>GET /api/policies/{id}/summary filters (ruling R10).</summary>
public sealed record PolicySummaryRequest
{
	/// <summary>all (default), acknowledged or pending; case-insensitive.</summary>
	public string? Status { get; init; }

	/// <summary>Matches the employee's name (contains, case-insensitive).</summary>
	public string? Search { get; init; }
}

/// <summary>
/// POST /api/policies, multipart/form-data (ruling R3): the fields below plus the .docx in <c>file</c>. Exactly ONE of
/// the three target lists is non-empty (BR-POL-002).
/// </summary>
public sealed record CreatePolicyRequest
{
	/// <summary>Required, trimmed, at most 550 characters.</summary>
	public string? DocumentName { get; init; }

	/// <summary>Department level: HRIS department ids.</summary>
	public IReadOnlyList<int>? DepartmentIds { get; init; }

	/// <summary>Business Unit level: HRIS team ids.</summary>
	public IReadOnlyList<int>? BusinessUnitIds { get; init; }

	/// <summary>Specific Employees level: HRIS employee ids.</summary>
	public IReadOnlyList<int>? EmployeeIds { get; init; }

	/// <summary>Optional required signers (active roles only, BR-POL-006). None = the "Management" role.</summary>
	public IReadOnlyList<int>? ManagementRoleIds { get; init; }
}

/// <summary>POST /api/policies/{id}/employees (ruling R9).</summary>
public sealed record AddPolicyEmployeesRequest
{
	public IReadOnlyList<int>? EmployeeIds { get; init; }
}

/// <summary>POST /api/policies/{id}/management-signatures (ruling R6): sign or re-sign as one required role.</summary>
public sealed record SignPolicyRequest
{
	public int ManagementRoleId { get; init; }

	/// <summary>D5 PNG data URL (drawn or saved), validated like every sibling signature.</summary>
	public string? Signature { get; init; }
}

/// <summary>POST /api/policies/{id}/employees/{employeeId}/copy-signature (ruling R6, old "Sign Copy").</summary>
public sealed record SignPolicyCopyRequest
{
	public string? Signature { get; init; }
}

/// <summary>POST /api/policies/{id}/acknowledge (ruling R5): a signature only, no comment.</summary>
public sealed record AcknowledgePolicyRequest
{
	public string? Signature { get; init; }
}

// ---- responses ----------------------------------------------------------------------------------

/// <summary>One row of the dashboard table and card view (ruling R10).</summary>
public sealed record PolicyListItemDto
{
	public int Id { get; init; }
	public string DocumentName { get; init; } = string.Empty;

	/// <summary>One of <see cref="PolicyAssignmentLevels"/>.</summary>
	public string AssignmentLevel { get; init; } = string.Empty;

	/// <summary>The names at the label's level (departments, business units or employees), for the badges.</summary>
	public IReadOnlyList<string> Targets { get; init; } = [];

	/// <summary>Required employees now (BR-POL-004).</summary>
	public int Required { get; init; }

	/// <summary>Required employees who acknowledged (acknowledgements by employees no longer required do not count).</summary>
	public int Acknowledged { get; init; }

	public int Pending { get; init; }

	/// <summary>Acknowledged ÷ Required as a whole 0 to 100 (0 when nobody is required).</summary>
	public int Progress { get; init; }

	/// <summary>Every required signer has an active management signature (BR-POL-006).</summary>
	public bool ManagementSigned { get; init; }

	/// <summary>False for a migrated document whose file has not been copied yet (preview / download answer 409).</summary>
	public bool FileAvailable { get; init; }

	public DateTime CreatedAt { get; init; }

	/// <summary>DELETE /api/policies/{id} would be accepted.</summary>
	public bool CanDelete { get; init; }
}

/// <summary>GET /api/policies/{id}/summary (ruling R10).</summary>
public sealed record PolicySummaryDto
{
	public int DocumentId { get; init; }
	public string DocumentName { get; init; } = string.Empty;
	public string AssignmentLevel { get; init; } = string.Empty;
	public IReadOnlyList<string> Targets { get; init; } = [];
	public DateTime CreatedAt { get; init; }
	public bool FileAvailable { get; init; }

	// Figures over the whole document (not the filtered list)
	public int Required { get; init; }
	public int Acknowledged { get; init; }
	public int Pending { get; init; }
	public int Progress { get; init; }
	public bool ManagementSigned { get; init; }

	/// <summary>POST /{id}/employees would be accepted (policy.edit).</summary>
	public bool CanAddEmployees { get; init; }

	/// <summary>DELETE /{id} would be accepted (policy.delete).</summary>
	public bool CanDelete { get; init; }

	/// <summary>The required signers, in display order (BR-POL-006).</summary>
	public IReadOnlyList<PolicySignerDto> Signers { get; init; } = [];

	/// <summary>The employees matching the filter: required ones (Acknowledged / Pending) and acknowledgements by
	/// employees no longer required (Acknowledged, <c>IsRequired</c> false), by name.</summary>
	public IReadOnlyList<PolicyEmployeeStatusDto> Employees { get; init; } = [];
}

/// <summary>One required management signer of a document (ruling R6). UI words: "Sign" / "Re-sign".</summary>
public sealed record PolicySignerDto
{
	public int ManagementRoleId { get; init; }
	public string RoleLabel { get; init; } = string.Empty;
	public bool Signed { get; init; }
	public string? SignerName { get; init; }
	public DateTime? SignedAt { get; init; }

	/// <summary>POST /{id}/management-signatures for this role would be accepted (policy.sign).</summary>
	public bool CanSign { get; init; }
}

/// <summary>One employee of the document summary (ruling R10).</summary>
public sealed record PolicyEmployeeStatusDto
{
	public int EmployeeId { get; init; }
	public string? EmployeeName { get; init; }
	public string? DepartmentName { get; init; }
	public string? BusinessUnit { get; init; }

	/// <summary>One of <see cref="PolicyStatuses"/>.</summary>
	public string Status { get; init; } = PolicyStatuses.Pending;
	public DateTime? AcknowledgedAt { get; init; }

	/// <summary>In the required set now; false for an acknowledgement by someone who has since left the audience.</summary>
	public bool IsRequired { get; init; }

	/// <summary>An active copy signature exists ("Re-sign Copy" instead of "Sign Copy").</summary>
	public bool CopySigned { get; init; }
	public string? CopySignedBy { get; init; }
	public DateTime? CopySignedAt { get; init; }

	/// <summary>POST /{id}/employees/{employeeId}/copy-signature would be accepted (acknowledged, policy.sign).</summary>
	public bool CanSignCopy { get; init; }

	/// <summary>GET /{id}/download?employeeId= would be accepted (acknowledged).</summary>
	public bool CanDownload { get; init; }
}

/// <summary>POST /api/policies/{id}/employees answer (old shape, OP§5).</summary>
public sealed record AddPolicyEmployeesResultDto
{
	public IReadOnlyList<int> Added { get; init; } = [];
	public IReadOnlyList<PolicySkippedEmployeeDto> Skipped { get; init; } = [];
}

/// <param name="Reason">One of <see cref="PolicySkipReasons"/>.</param>
public sealed record PolicySkippedEmployeeDto(int EmployeeId, string Reason);

/// <summary>GET /api/policies/mine: a live document assigned to me or acknowledged by me (My Records, BR-ACC-002; R10).</summary>
public sealed record PolicyMineItemDto
{
	public int DocumentId { get; init; }
	public string DocumentName { get; init; } = string.Empty;

	/// <summary>My status: <see cref="PolicyStatuses"/>.</summary>
	public string Status { get; init; } = PolicyStatuses.Pending;
	public DateTime? AcknowledgedAt { get; init; }
	public DateTime CreatedAt { get; init; }
	public bool FileAvailable { get; init; }
}

/// <summary>GET /api/policies/{id}: the employee page header (ruling R10).</summary>
public sealed record PolicyDocumentHeaderDto
{
	public int DocumentId { get; init; }
	public string DocumentName { get; init; } = string.Empty;

	/// <summary>When I acknowledged it, or null.</summary>
	public DateTime? AcknowledgedAt { get; init; }

	/// <summary>I am in the document's required set (BR-POL-004).</summary>
	public bool IsAssigned { get; init; }

	/// <summary>POST /{id}/acknowledge would be accepted: assigned and not acknowledged yet (BR-POL-005).</summary>
	public bool CanAcknowledge { get; init; }

	public bool FileAvailable { get; init; }
}

/// <summary>GET /api/policies/management-roles: the active signer roles for the upload picker (BR-POL-006).</summary>
public sealed record PolicyManagementRoleDto
{
	public int ManagementRoleId { get; init; }
	public string RoleCode { get; init; } = string.Empty;
	public string RoleLabel { get; init; } = string.Empty;
	public string TemplatePlaceholder { get; init; } = string.Empty;
	public int? DisplayOrder { get; init; }
}

/// <summary>A stamped copy for preview or download (ruling R7): .docx bytes and the cleaned download name.</summary>
public sealed record PolicyFile(byte[] Content, string FileName)
{
	public const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
}
