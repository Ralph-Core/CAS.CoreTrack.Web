using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>One row of the OVR table and of "My records". Names are the ones saved on the report (BR-OVR-005).</summary>
public sealed record OvrListItemDto
{
	public int Id { get; init; }
	public int EmployeeId { get; init; }

	/// <summary>The employee's name as saved on the report (BR-OVR-005).</summary>
	public string? EmployeeName { get; init; }

	/// <summary>The position title saved on the report (BR-OVR-002 / BR-OVR-005).</summary>
	public string? EmployeePosition { get; init; }

	/// <summary>The department saved on the report.</summary>
	public string? DepartmentName { get; init; }

	/// <summary>"Report Date": the save date (CreatedAt), Manila time.</summary>
	public DateTime ReportDate { get; init; }

	/// <summary>Pending or Completed (stored, BR-OVR-004 / BR-SIG-005).</summary>
	public string Status { get; init; } = string.Empty;

	/// <summary>"Supervisor": who wrote the report (CreatedBy, the HRIS EmployeeId, ADR 0010); live name.</summary>
	public int? EvaluatorId { get; init; }
	public string? EvaluatorName { get; init; }

	/// <summary>BR-OVR-007: a DL/STL/TL creator may delete only while this is false (Admin/OM/BPM any).</summary>
	public bool HasEmployeeSignature { get; init; }

	/// <summary>BR-OVR-004: the supervisor has signed.</summary>
	public bool HasSupervisorSignature { get; init; }
}

/// <summary>A person on the report (a team lead), with the live HRIS name.</summary>
public sealed record OvrPersonDto
{
	public int EmployeeId { get; init; }
	public string? Name { get; init; }
}

/// <summary>A ticked violation, with the name saved on the report (BR-OVR-005) and the "Others" text (BR-OVR-002).</summary>
public sealed record OvrViolationRecordDto
{
	public int ViolationTypeId { get; init; }
	public string? ViolationName { get; init; }
	public string? Specifics { get; init; }
}

/// <summary>A ticked offense level, derived from the ticked policy violations (no table of its own; the old portal did the same).</summary>
public sealed record OvrOffenseLevelRecordDto
{
	public int OffenseLevelId { get; init; }
	public string? OffenseLevelName { get; init; }
}

/// <summary>A ticked policy violation (offense item), with its saved name and level (BR-OVR-005) and the "Others" text.</summary>
public sealed record OvrOffenseRecordDto
{
	public int OffenseItemId { get; init; }
	public string? OffenseName { get; init; }
	public int? OffenseLevelId { get; init; }
	public string? OffenseLevelName { get; init; }
	public string? Specifics { get; init; }
}

/// <summary>A chosen sanction, with its saved name (BR-OVR-005).</summary>
public sealed record OvrSanctionRecordDto
{
	public int SanctionTypeId { get; init; }
	public string? SanctionName { get; init; }
}

/// <summary>One signature: 'Supervisor' or 'Employee' (BR-OVR-004).</summary>
public sealed record OvrSignatureDto
{
	public string Role { get; init; } = string.Empty;
	public int? SignedByEmployeeId { get; init; }
	public string? SignerName { get; init; }

	/// <summary>D5 PNG data URL.</summary>
	public string Signature { get; init; } = string.Empty;

	public DateTime SignedAt { get; init; }
}

/// <summary>An OVR with everything the detail, acknowledge and edit pages and the PDF show.</summary>
public sealed record OvrDetailDto
{
	public int Id { get; init; }

	// Employee (BR-OVR-002 / BR-OVR-005: saved on the report at create, name and position refreshed by an edit)
	public int EmployeeId { get; init; }
	public string? EmployeeName { get; init; }
	public string? PositionTitle { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }

	/// <summary>BR-OVR-002: one or two team leads (TeamLead1Id, TeamLead2Id), live names.</summary>
	public IReadOnlyList<OvrPersonDto> TeamLeads { get; init; } = [];

	// The ticks (BR-OVR-001), with the names saved on the report (BR-OVR-005), in the order saved.
	public IReadOnlyList<OvrViolationRecordDto> Violations { get; init; } = [];
	public IReadOnlyList<OvrOffenseLevelRecordDto> OffenseLevels { get; init; } = [];
	public IReadOnlyList<OvrOffenseRecordDto> OffenseItems { get; init; } = [];
	public IReadOnlyList<OvrSanctionRecordDto> Sanctions { get; init; } = [];

	// The five write-ups (sanitised rich text; BR-OVR-003, BR-OVR-004)
	public string? DiscussionSummary { get; init; }
	public string? ViolationSummary { get; init; }
	public string? SupervisorCommentsCommitments { get; init; }
	public string? AdditionalNotes { get; init; }
	public string? EmployeeCommentsCommitments { get; init; }

	/// <summary>Pending or Completed (BR-OVR-004: Completed only with both signatures).</summary>
	public string Status { get; init; } = string.Empty;

	/// <summary>The employee has signed: the form fields are locked (BR-SIG-002).</summary>
	public bool IsSignedByEmployee { get; init; }

	public bool IsSignedBySupervisor { get; init; }

	/// <summary>Who wrote the report (CreatedBy, ADR 0010), live name.</summary>
	public int? SupervisorId { get; init; }
	public string? SupervisorName { get; init; }

	public DateTime CreatedAt { get; init; }
	public int? CreatedBy { get; init; }

	/// <summary>
	/// The report's version (<c>UpdatedAt ?? CreatedAt</c>). The acknowledgement sends back the one it loaded; a report
	/// changed since (an edit, a supervisor signature) answers 409 (BR-SIG-008).
	/// </summary>
	public DateTime Version { get; init; }

	public IReadOnlyList<OvrSignatureDto> Signatures { get; init; } = [];

	// The caller's flags, decided by the same checks the endpoints run.

	/// <summary>PUT /api/violation-reports/{id} would be accepted (BR-SIG-002).</summary>
	public bool CanEdit { get; init; }

	/// <summary>DELETE /api/violation-reports/{id} would be accepted (BR-OVR-007).</summary>
	public bool CanDelete { get; init; }

	/// <summary>POST .../{id}/acknowledge would be accepted: the caller is the subject and has not signed (BR-OVR-004).</summary>
	public bool CanAcknowledge { get; init; }

	/// <summary>POST .../{id}/supervisor-sign would be accepted (BR-OVR-004, rulings R10 / R12).</summary>
	public bool CanSupervisorSign { get; init; }
}

/// <summary>The table request plus the dashboard's two filters (as PIP): the employee's CURRENT department and team.</summary>
public sealed class OvrTableRequest : DataTableRequest
{
	public int? DepartmentId { get; set; }

	/// <summary>The employee's CURRENT active roster team ("Business Unit", ADR 0011; null when none).</summary>
	public int? BusinessUnitId { get; set; }
}

/// <summary>The dashboard tiles' filters: the same two as the table.</summary>
public sealed record OvrDashboardSummaryRequest
{
	public int? DepartmentId { get; init; }
	public int? BusinessUnitId { get; init; }
}

/// <summary>The dashboard tiles (Total / Pending / Completed) over the rows the table lists.</summary>
public sealed record OvrDashboardSummaryDto
{
	public int Records { get; init; }
	public int Pending { get; init; }
	public int Completed { get; init; }
}

/// <summary>GET /cascade: the current ticks; the answer is the options of every step (BR-OVR-001).</summary>
public sealed class OvrCascadeRequest
{
	public List<int> ViolationTypeIds { get; set; } = [];
	public List<int> OffenseLevelIds { get; set; } = [];
}

public sealed record OvrViolationOptionDto
{
	public int ViolationTypeId { get; init; }
	public string Name { get; init; } = string.Empty;

	/// <summary>BR-OVR-002: show "Please specify:" when ticked.</summary>
	public bool RequiresExplanation { get; init; }
}

public sealed record OvrOffenseLevelOptionDto
{
	public int OffenseLevelId { get; init; }
	public string Name { get; init; } = string.Empty;
}

public sealed record OvrOffenseItemOptionDto
{
	public int OffenseItemId { get; init; }
	public string Name { get; init; } = string.Empty;

	/// <summary>BR-OVR-002: the "Others" item; show "Please specify:" when ticked.</summary>
	public bool RequiresExplanation { get; init; }
}

/// <summary>The "Policy violation" group of one ticked (and offered) level.</summary>
public sealed record OvrOffenseItemGroupDto
{
	public int OffenseLevelId { get; init; }
	public string OffenseLevelName { get; init; } = string.Empty;
	public IReadOnlyList<OvrOffenseItemOptionDto> Items { get; init; } = [];
}

public sealed record OvrSanctionOptionDto
{
	public int SanctionTypeId { get; init; }
	public string Name { get; init; } = string.Empty;
}

/// <summary>
/// BR-OVR-001: the form's options for the given ticks. <see cref="OffenseLevels"/> is empty until a violation is
/// ticked; one <see cref="OffenseItemGroups"/> entry per ticked level that is still offered; <see cref="Sanctions"/>
/// empty until a level is ticked. A tick no longer offered is ignored downstream (the client drops it).
/// </summary>
public sealed record OvrCascadeDto
{
	public IReadOnlyList<OvrViolationOptionDto> Violations { get; init; } = [];
	public IReadOnlyList<OvrOffenseLevelOptionDto> OffenseLevels { get; init; } = [];
	public IReadOnlyList<OvrOffenseItemGroupDto> OffenseItemGroups { get; init; } = [];
	public IReadOnlyList<OvrSanctionOptionDto> Sanctions { get; init; } = [];
}

/// <summary>BR-OVR-002: what picking an employee fills in (position read-only; department when none is chosen).</summary>
public sealed record OvrEmployeePlacementDto
{
	public int EmployeeId { get; init; }
	public string? PositionTitle { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }
}

/// <summary>A ticked violation as posted; <see cref="Specifics"/> only for a RequiresExplanation type (BR-OVR-002).</summary>
public sealed record OvrViolationTickRequest
{
	public int ViolationTypeId { get; init; }
	public string? Specifics { get; init; }
}

/// <summary>A ticked policy violation as posted; <see cref="Specifics"/> only for a RequiresExplanation item (BR-OVR-002).</summary>
public sealed record OvrOffenseTickRequest
{
	public int OffenseItemId { get; init; }
	public string? Specifics { get; init; }
}

/// <summary>
/// BR-OVR-001/002/003. JSON. No position, department or names: the server copies them (BR-OVR-005). The supervisor
/// is the signed-in employee; the supervisor signature is optional (BR-OVR-003).
/// </summary>
public sealed record CreateOvrRequest
{
	public int EmployeeId { get; init; }

	/// <summary>BR-OVR-002: one or two, distinct, never the employee; from GET dropdowns/team-leads.</summary>
	public IReadOnlyList<int>? TeamLeadIds { get; init; }

	public IReadOnlyList<OvrViolationTickRequest>? Violations { get; init; }
	public IReadOnlyList<int>? OffenseLevelIds { get; init; }
	public IReadOnlyList<OvrOffenseTickRequest>? OffenseItems { get; init; }
	public IReadOnlyList<int>? SanctionTypeIds { get; init; }

	// BR-OVR-003: the four required write-ups (rich text).
	public string? DiscussionSummary { get; init; }
	public string? ViolationSummary { get; init; }
	public string? SupervisorCommentsCommitments { get; init; }
	public string? AdditionalNotes { get; init; }

	/// <summary>Optional D5 PNG data URL; stored as the 'Supervisor' signature (BR-OVR-003).</summary>
	public string? SupervisorSignature { get; init; }
}

/// <summary>
/// BR-SIG-002: edit the form fields until the employee signs. The employee, the department and the signatures never
/// change here (the supervisor signs through POST /{id}/supervisor-sign).
/// </summary>
public sealed record UpdateOvrRequest
{
	public IReadOnlyList<int>? TeamLeadIds { get; init; }
	public IReadOnlyList<OvrViolationTickRequest>? Violations { get; init; }
	public IReadOnlyList<int>? OffenseLevelIds { get; init; }
	public IReadOnlyList<OvrOffenseTickRequest>? OffenseItems { get; init; }
	public IReadOnlyList<int>? SanctionTypeIds { get; init; }
	public string? DiscussionSummary { get; init; }
	public string? ViolationSummary { get; init; }
	public string? SupervisorCommentsCommitments { get; init; }
	public string? AdditionalNotes { get; init; }
}

/// <summary>BR-OVR-004: the subject's comments and signature, once, carrying the version they read.</summary>
public sealed record AcknowledgeOvrRequest
{
	/// <summary>Rich text, required ("Employee Comments and Commitments").</summary>
	public string? EmployeeCommentsCommitments { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'Employee' signature.</summary>
	public string? Signature { get; init; }

	/// <summary>Required: <see cref="OvrDetailDto.Version"/> as loaded; a different one is 409.</summary>
	public DateTime? Version { get; init; }
}

/// <summary>BR-OVR-004 / rulings R10, R12: the supervisor signature added later, while Pending.</summary>
public sealed record SupervisorSignOvrRequest
{
	/// <summary>D5 PNG data URL; stored as the 'Supervisor' signature.</summary>
	public string? Signature { get; init; }
}

/// <summary>The rendered OVR PDF.</summary>
public sealed record OvrPdfFile(byte[] Content, string FileName)
{
	public const string ContentType = "application/pdf";
}

/// <summary>What <c>IPdfRenderer</c> receives for the "ovr" template: the report as saved (BR-OVR-005).</summary>
public sealed record OvrDocumentModel(OvrDetailDto Report);
