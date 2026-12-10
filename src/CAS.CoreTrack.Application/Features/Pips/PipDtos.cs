using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>One row of the PIP table and of "My records" (ruling R15). Names are the live HRIS names.</summary>
public sealed record PipListItemDto
{
	public int Id { get; init; }
	public int EmployeeId { get; init; }
	public string? EmployeeName { get; init; }

	/// <summary>The position title copied onto the PIP (at create, refreshed on edit; BR-PIP-007).</summary>
	public string? EmployeePosition { get; init; }

	/// <summary>The department saved on the PIP (BR-PIP-007).</summary>
	public string? DepartmentName { get; init; }

	/// <summary>"Report Date": the save date (CreatedAt), Manila time.</summary>
	public DateTime ReportDate { get; init; }

	/// <summary>Pending or Completed (RecordStatus), stored (BR-PIP-004).</summary>
	public string Status { get; init; } = string.Empty;

	/// <summary>"Evaluator": who wrote the PIP (CreatedBy, the HRIS EmployeeId, ADR 0010).</summary>
	public int? EvaluatorId { get; init; }
	public string? EvaluatorName { get; init; }

	/// <summary>
	/// FR M3 / BR-PIP-008: the employee signed the PIP OR any live check-in. A DL/STL/TL creator may delete the PIP
	/// only while this is false (Admin/OM/BPM any, even signed).
	/// </summary>
	public bool HasEmployeeSignature { get; init; }
}

/// <summary>A PIP with everything the detail page, the acknowledgement page, the edit page and the PDF show.</summary>
public sealed record PipDetailDto
{
	public int Id { get; init; }

	// Employee (live HRIS names and team; the position and department are the ones saved on the PIP)
	public int EmployeeId { get; init; }
	public string? EmployeeFirstName { get; init; }
	public string? EmployeeLastName { get; init; }
	public string? EmployeeName { get; init; }
	public string? PositionTitle { get; init; }

	/// <summary>The employee's current active roster team (the "Business Unit", ADR 0011; null when none); live, not saved.</summary>
	public string? BusinessUnit { get; init; }

	/// <summary>BR-PIP-007: saved at create from the employee's placement, never changed by an edit.</summary>
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }

	// L1 / L2 managers (live names; position titles as saved)
	public int? L1ManagerId { get; init; }
	public string? L1ManagerName { get; init; }
	public string? L1PositionTitle { get; init; }
	public int? L2ManagerId { get; init; }
	public string? L2ManagerName { get; init; }
	public string? L2PositionTitle { get; init; }

	// Period and duration
	public DateOnly? PeriodStart { get; init; }
	public DateOnly? PeriodEnd { get; init; }

	/// <summary>BR-PIP-001: weeks, two decimals, computed by the server from the period.</summary>
	public decimal? ReviewLength { get; init; }

	public DateOnly? DurationStart { get; init; }
	public DateOnly? DurationEnd { get; init; }
	public DateOnly? FirstMonthEndReview { get; init; }
	public DateOnly? SecondMonthEndReview { get; init; }

	/// <summary>BR-PIP-002: the performance issues (sanitised rich text), in the order saved.</summary>
	public IReadOnlyList<PipIssueDto> Issues { get; init; } = [];

	/// <summary>Pending or Completed (BR-PIP-004).</summary>
	public string Status { get; init; } = string.Empty;

	/// <summary>The employee has signed the PIP itself (check-ins do not count): the PIP is locked for edit (BR-SIG-002).</summary>
	public bool IsSignedByEmployee { get; init; }

	// Supervisor: who wrote the PIP (CreatedBy, ADR 0010)
	public int? SupervisorId { get; init; }
	public string? SupervisorName { get; init; }

	public DateTime CreatedAt { get; init; }
	public int? CreatedBy { get; init; }

	/// <summary>
	/// The PIP's version (<c>UpdatedAt ?? CreatedAt</c>, <see cref="Common.Records.RecordVersion"/>). The acknowledgement
	/// sends back the one it loaded; a PIP changed since (an edit, or a check-in added, signed or deleted) answers 409.
	/// </summary>
	public DateTime Version { get; init; }

	/// <summary>The PIP's signatures: 'Supervisor' and 'Employee' (BR-PIP-006).</summary>
	public IReadOnlyList<PipSignatureDto> Signatures { get; init; } = [];

	/// <summary>The live check-ins, oldest first (CreatedAt), with their notes, signatures and the caller's flags.</summary>
	public IReadOnlyList<PipCheckInDto> CheckIns { get; init; } = [];

	// The caller's flags (ruling R15), decided by the same rules the endpoints enforce.

	/// <summary>PUT /api/pips/{id} would be accepted (BR-SIG-002).</summary>
	public bool CanEdit { get; init; }

	/// <summary>DELETE /api/pips/{id} would be accepted (BR-PIP-008).</summary>
	public bool CanDelete { get; init; }

	/// <summary>POST /api/pips/{id}/check-ins would be accepted (BR-PIP-005).</summary>
	public bool CanAddCheckIn { get; init; }

	/// <summary>POST /api/pips/{id}/acknowledge would be accepted: the caller is the subject and has not signed (BR-ACC-002).</summary>
	public bool CanAcknowledge { get; init; }
}

/// <summary>One performance issue (BR-PIP-002).</summary>
public sealed record PipIssueDto
{
	public int IssueId { get; init; }

	/// <summary>"Performance Issue", sanitised rich text (legacy rows may be plain text).</summary>
	public string Issue { get; init; } = string.Empty;

	/// <summary>"Performance Issue Detail", sanitised rich text.</summary>
	public string? IssueDetails { get; init; }
}

/// <summary>One signature. Role is 'Supervisor' / 'Employee' on the PIP, 'Manager' / 'Employee' on a check-in.</summary>
public sealed record PipSignatureDto
{
	public string Role { get; init; } = string.Empty;
	public int? SignedByEmployeeId { get; init; }
	public string? SignerName { get; init; }

	/// <summary>D5 PNG data URL.</summary>
	public string Signature { get; init; } = string.Empty;

	public DateTime SignedAt { get; init; }
}

/// <summary>A live weekly check-in (BR-PIP-003, BR-PIP-005).</summary>
public sealed record PipCheckInDto
{
	public int CheckInId { get; init; }

	public DateOnly? CheckInDate { get; init; }
	public DateOnly? WeeklyCheckoutDate { get; init; }
	public DateOnly? EvaluationStart { get; init; }
	public DateOnly? EvaluationEnd { get; init; }

	/// <summary>Who added it (server-set: the caller at create).</summary>
	public int? ManagerId { get; init; }
	public string? ManagerName { get; init; }

	public DateTime CreatedAt { get; init; }

	/// <summary>The check-in's version (<c>UpdatedAt ?? CreatedAt</c>); its acknowledgement sends it back (409 when stale).</summary>
	public DateTime Version { get; init; }

	/// <summary>The employee has signed it: it is locked (BR-PIP-005).</summary>
	public bool IsSignedByEmployee { get; init; }

	/// <summary>One note per objective, in objective display order; the name is the one copied at save (BR-PIP-003).</summary>
	public IReadOnlyList<PipCheckInNoteDto> Notes { get; init; } = [];

	/// <summary>'Manager' and 'Employee' (BR-PIP-006).</summary>
	public IReadOnlyList<PipSignatureDto> Signatures { get; init; } = [];

	/// <summary>PUT .../check-ins/{checkInId} would be accepted (BR-PIP-005).</summary>
	public bool CanEdit { get; init; }

	/// <summary>DELETE .../check-ins/{checkInId} would be accepted (BR-PIP-008).</summary>
	public bool CanDelete { get; init; }

	/// <summary>POST .../check-ins/{checkInId}/acknowledge would be accepted (BR-PIP-005).</summary>
	public bool CanAcknowledge { get; init; }
}

/// <summary>One objective's note on a check-in.</summary>
public sealed record PipCheckInNoteDto
{
	public int ObjectiveId { get; init; }

	/// <summary>The objective's name as copied at the last save (BR-PIP-003).</summary>
	public string? ObjectiveName { get; init; }

	/// <summary>Sanitised rich text.</summary>
	public string? Notes { get; init; }
}

/// <summary>BR-PIP-002 / BR-PIP-003 / ruling R8: what the entry form and the check-in form need from the server.</summary>
public sealed record PipFormDto
{
	/// <summary>BR-PIP-002: the number of empty issue cards a new PIP starts with (4).</summary>
	public int DefaultIssueCount { get; init; }

	/// <summary>BR-PIP-002: the most issues a PIP holds (20).</summary>
	public int MaxIssues { get; init; }

	/// <summary>BR-PIP-003: the ACTIVE review objectives, in display order: a new check-in needs a note on each.</summary>
	public IReadOnlyList<PipReviewObjectiveDto> ReviewObjectives { get; init; } = [];
}

public sealed record PipReviewObjectiveDto
{
	public int ObjectiveId { get; init; }
	public string Name { get; init; } = string.Empty;
	public int? DisplayOrder { get; init; }
}

/// <summary>The table request plus the old dashboard's two filters (PipTable.jsx: department, business unit).</summary>
public sealed class PipTableRequest : DataTableRequest
{
	/// <summary>The employee's CURRENT HRIS department.</summary>
	public int? DepartmentId { get; set; }

	/// <summary>The employee's CURRENT active roster team ("Business Unit", ADR 0011; null when none).</summary>
	public int? BusinessUnitId { get; set; }
}

/// <summary>The dashboard tiles' filters: the same two as the table, without paging or search.</summary>
public sealed record PipDashboardSummaryRequest
{
	public int? DepartmentId { get; init; }
	public int? BusinessUnitId { get; init; }
}

/// <summary>The dashboard tiles (Total / Pending / Completed) over the same rows the table lists.</summary>
public sealed record PipDashboardSummaryDto
{
	public int Records { get; init; }
	public int Pending { get; init; }
	public int Completed { get; init; }
}

/// <summary>One issue card as posted. Both fields are rich text; a card with both empty is dropped (BR-PIP-002).</summary>
public sealed record PipIssueRequest
{
	public string? Issue { get; init; }
	public string? IssueDetails { get; init; }
}

/// <summary>
/// BR-PIP-001/002/007, ruling R7. JSON. There is no review length, department or position: the server computes and
/// copies them. The supervisor is the signed-in employee.
/// </summary>
public sealed record CreatePipRequest
{
	public int EmployeeId { get; init; }
	public int? L1ManagerId { get; init; }
	public int? L2ManagerId { get; init; }
	public DateOnly? PeriodStart { get; init; }
	public DateOnly? PeriodEnd { get; init; }
	public DateOnly? DurationStart { get; init; }
	public DateOnly? DurationEnd { get; init; }
	public DateOnly? FirstMonthEndReview { get; init; }

	/// <summary>Optional (validation.js:46).</summary>
	public DateOnly? SecondMonthEndReview { get; init; }

	public IReadOnlyList<PipIssueRequest>? Issues { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'Supervisor' signature.</summary>
	public string? SupervisorSignature { get; init; }
}

/// <summary>
/// Edit until the employee signs the PIP (BR-SIG-002, ruling R9). The employee, the department and the supervisor
/// signature never change; the issue set is replaced and the review length recomputed.
/// </summary>
public sealed record UpdatePipRequest
{
	public int? L1ManagerId { get; init; }
	public int? L2ManagerId { get; init; }
	public DateOnly? PeriodStart { get; init; }
	public DateOnly? PeriodEnd { get; init; }
	public DateOnly? DurationStart { get; init; }
	public DateOnly? DurationEnd { get; init; }
	public DateOnly? FirstMonthEndReview { get; init; }
	public DateOnly? SecondMonthEndReview { get; init; }
	public IReadOnlyList<PipIssueRequest>? Issues { get; init; }
}

/// <summary>Ruling R10: the employee signs the PIP with a signature only (no comment), carrying the version read.</summary>
public sealed record AcknowledgePipRequest
{
	/// <summary>D5 PNG data URL; stored as the 'Employee' signature.</summary>
	public string? Signature { get; init; }

	/// <summary>Required: <see cref="PipDetailDto.Version"/> as loaded; a different one is 409.</summary>
	public DateTime? Version { get; init; }
}

/// <summary>One objective's note as posted (BR-PIP-003).</summary>
public sealed record PipCheckInNoteRequest
{
	public int ObjectiveId { get; init; }

	/// <summary>Rich text, required.</summary>
	public string? Notes { get; init; }
}

/// <summary>
/// BR-PIP-003 / ruling R11: a new check-in. The employee (the PIP's subject) and the manager (the caller) are set by
/// the server; the notes must cover exactly the ACTIVE review objectives.
/// </summary>
public sealed record CreatePipCheckInRequest
{
	public DateOnly? CheckInDate { get; init; }
	public DateOnly? WeeklyCheckoutDate { get; init; }
	public DateOnly? EvaluationStart { get; init; }
	public DateOnly? EvaluationEnd { get; init; }
	public IReadOnlyList<PipCheckInNoteRequest>? Notes { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'Manager' signature.</summary>
	public string? ManagerSignature { get; init; }
}

/// <summary>
/// BR-PIP-003 / BR-PIP-005: edit an unsigned check-in. The notes must cover exactly the objectives already on it (a
/// since-retired one stays, a new one is not added); the manager signature is not asked again.
/// </summary>
public sealed record UpdatePipCheckInRequest
{
	public DateOnly? CheckInDate { get; init; }
	public DateOnly? WeeklyCheckoutDate { get; init; }
	public DateOnly? EvaluationStart { get; init; }
	public DateOnly? EvaluationEnd { get; init; }
	public IReadOnlyList<PipCheckInNoteRequest>? Notes { get; init; }
}

/// <summary>BR-PIP-005: the employee signs a check-in (signature only), carrying the check-in's version.</summary>
public sealed record AcknowledgePipCheckInRequest
{
	public string? Signature { get; init; }

	/// <summary>Required: <see cref="PipCheckInDto.Version"/> as loaded; a different one is 409.</summary>
	public DateTime? Version { get; init; }
}

/// <summary>The rendered PIP PDF (ruling R14).</summary>
public sealed record PipPdfFile(byte[] Content, string FileName)
{
	public const string ContentType = "application/pdf";
}

/// <summary>
/// What <c>IPdfRenderer</c> receives for the "pip" template: the PIP with its live check-ins in CreatedAt order
/// (ruling R14: one document, the PIP then each check-in).
/// </summary>
public sealed record PipDocumentModel(PipDetailDto Pip);
