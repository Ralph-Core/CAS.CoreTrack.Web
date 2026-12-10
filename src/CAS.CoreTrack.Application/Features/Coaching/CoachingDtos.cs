using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>One row of the coaching table and of "My records". Names are the live HRIS names.</summary>
public sealed record CoachingListItemDto
{
	public int Id { get; init; }
	public int EmployeeId { get; init; }
	public string? EmployeeName { get; init; }

	/// <summary>The employee's current HRIS position (the old dashboard's column; not stored on the log).</summary>
	public string? EmployeePosition { get; init; }

	/// <summary>Who wrote the log (CreatedBy, the HRIS EmployeeId, ADR 0010).</summary>
	public int? SupervisorId { get; init; }
	public string? SupervisorName { get; init; }

	/// <summary>The department saved on the log (BR-CCH-006).</summary>
	public string? DepartmentName { get; init; }

	/// <summary>BR-CCH-003: the coaching date is the save date (CreatedAt), Manila time.</summary>
	public DateTime CoachingDate { get; init; }

	/// <summary>
	/// The old dashboard's "Coaching Actions": the names of the categories that have at least one tick, in display
	/// order (schema design note 2). Not sortable or searchable.
	/// </summary>
	public IReadOnlyList<string> Categories { get; init; } = [];

	/// <summary>Pending or Completed (RecordStatus), stored (BR-SIG-005).</summary>
	public string Status { get; init; } = string.Empty;
}

/// <summary>A coaching log with everything the detail page, the acknowledgement page, the edit page and the PDF show.</summary>
public sealed record CoachingDetailDto
{
	public int Id { get; init; }

	// Employee (live HRIS names and position; the department is the one saved on the log)
	public int EmployeeId { get; init; }
	public string? EmployeeFirstName { get; init; }
	public string? EmployeeLastName { get; init; }
	public string? EmployeeName { get; init; }
	public string? EmployeePosition { get; init; }

	/// <summary>The employee's current active roster team (the "Business Unit", ADR 0011; null when none); live, not saved.</summary>
	public string? BusinessUnit { get; init; }

	/// <summary>BR-CCH-006: saved at create, never changed by an edit. Null only on a migrated log.</summary>
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }

	// Supervisor: who wrote the log (CreatedBy, ADR 0010)
	public int? SupervisorId { get; init; }
	public string? SupervisorName { get; init; }

	/// <summary>BR-CCH-003: the save date (CreatedAt), stamped by the server; no request carries it.</summary>
	public DateTime CoachingDate { get; init; }

	/// <summary>
	/// BR-CCH-001 / BR-CCH-005: the checklists as this log shows them. Every category offered today for the log's
	/// department plus any category the log has a tick in; inside each, the items offered today plus every item the
	/// log ticked (a retired item stays, with <c>IsActive = false</c>). The edit page renders it directly.
	/// </summary>
	public IReadOnlyList<CoachingChecklistCategoryDto> Checklist { get; init; } = [];

	// Concern / Issue / Incident (sanitised rich text, ruling R6)
	public string? PerfConcerns { get; init; }
	public string? SupervisorNotes { get; init; }

	/// <summary>Migrated logs only (ruling R6): shown read-only when non-empty; no form sets them.</summary>
	public string? StartDoing { get; init; }
	public string? StopDoing { get; init; }
	public string? ContinueDoing { get; init; }

	// Employee acknowledgement (sanitised rich text, BR-CCH-004)
	public string? EmployeeResponse { get; init; }
	public string? EmployeeCommitment { get; init; }

	/// <summary>The live supporting PDFs (BR-CCH-003), oldest first; download each through its own route.</summary>
	public IReadOnlyList<CoachingAttachmentDto> Attachments { get; init; } = [];

	/// <summary>
	/// A migrated log's single old attachment name (ruling R4): display only, there is no download (the old file is
	/// not in the CoreTrack file store; open question (z)). Null on every log saved in CoreTrack.
	/// </summary>
	public string? MigratedAttachmentFileName { get; init; }

	public string Status { get; init; } = string.Empty;

	/// <summary>The employee has signed: the log is locked for edit (BR-CCH-004, BR-SIG-002).</summary>
	public bool IsSignedByEmployee { get; init; }

	public DateTime CreatedAt { get; init; }
	public int? CreatedBy { get; init; }

	/// <summary>
	/// The log's version (<c>UpdatedAt ?? CreatedAt</c>, <see cref="Common.Records.RecordVersion"/>). The acknowledgement
	/// sends back the one it loaded; a log edited since answers 409 (BR-CCH-004, BR-SIG-001).
	/// </summary>
	public DateTime Version { get; init; }

	public IReadOnlyList<CoachingSignatureDto> Signatures { get; init; } = [];
}

/// <summary>One checklist (cch.Categories) as a log shows it.</summary>
public sealed record CoachingChecklistCategoryDto
{
	public int CategoryId { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;

	/// <summary>False when the category has been retired since (BR-CCH-005); it shows only because the log ticked in it.</summary>
	public bool IsActive { get; init; }

	public IReadOnlyList<CoachingChecklistItemDto> Items { get; init; } = [];
}

/// <summary>One checkbox of a checklist on a log.</summary>
public sealed record CoachingChecklistItemDto
{
	public int ItemId { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;

	/// <summary>"Others": ticking it needs text (BR-CCH-002).</summary>
	public bool RequiresExplanation { get; init; }

	/// <summary>False when the item has been retired or no longer fits the department; a tick on it may stay on edit (BR-CCH-005).</summary>
	public bool IsActive { get; init; }

	public bool IsTicked { get; init; }

	/// <summary>The "Others" text saved with the tick (cch.ItemRecords.Specifics), plain text.</summary>
	public string? Specifics { get; init; }
}

/// <summary>A live supporting PDF. The original name is display only; the download route is <c>{id}/attachments/{attachmentId}</c>.</summary>
public sealed record CoachingAttachmentDto
{
	public int AttachmentId { get; init; }
	public string FileName { get; init; } = string.Empty;
	public long SizeBytes { get; init; }
	public DateTime CreatedAt { get; init; }
}

/// <summary>One signature. Role is 'supervisor' or 'employee' as stored (migrated rows may differ in case).</summary>
public sealed record CoachingSignatureDto
{
	public string Role { get; init; } = string.Empty;
	public int SignedByEmployeeId { get; init; }
	public string? SignerName { get; init; }

	/// <summary>D5 PNG data URL.</summary>
	public string Signature { get; init; } = string.Empty;

	public DateTime SignedAt { get; init; }
}

/// <summary>
/// The checklists a new log offers (BR-CCH-005, ruling R7): active categories, each with its active items that fit
/// the department, in display order.
/// </summary>
public sealed record CoachingFormDto
{
	/// <summary>
	/// The department the items were chosen for. With <c>employeeId</c> it is the employee's placement department, the
	/// one create saves (BR-CCH-006); otherwise the requested <c>departmentId</c>. Null when neither is known: then
	/// only the items with no department limit are offered.
	/// </summary>
	public int? DepartmentId { get; init; }

	/// <summary>The placement department's name (with <c>employeeId</c> only).</summary>
	public string? DepartmentName { get; init; }

	public IReadOnlyList<CoachingFormCategoryDto> Categories { get; init; } = [];
}

public sealed record CoachingFormCategoryDto
{
	public int CategoryId { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;
	public IReadOnlyList<CoachingFormItemDto> Items { get; init; } = [];
}

public sealed record CoachingFormItemDto
{
	public int ItemId { get; init; }
	public string Code { get; init; } = string.Empty;
	public string Name { get; init; } = string.Empty;

	/// <summary>"Others": ticking it needs text (BR-CCH-002).</summary>
	public bool RequiresExplanation { get; init; }
}

/// <summary>An active coaching template (cch.Templates) the PDF dialog offers (ruling R12).</summary>
public sealed record CoachingTemplateDto
{
	public int TemplateId { get; init; }

	/// <summary>The template's name: the stored file name without its extension.</summary>
	public string Name { get; init; } = string.Empty;
}

/// <summary>The table request plus the old dashboard's two filters (CoachingController.cs dashboard: departmentId, teamId).</summary>
public sealed class CoachingTableRequest : DataTableRequest
{
	/// <summary>The employee's CURRENT HRIS department.</summary>
	public int? DepartmentId { get; set; }

	/// <summary>The employee's CURRENT active roster team ("Business Unit", ADR 0011; null when none).</summary>
	public int? BusinessUnitId { get; set; }
}

/// <summary>The dashboard tiles' filters: the same two as the table, without paging or search.</summary>
public sealed record CoachingDashboardSummaryRequest
{
	public int? DepartmentId { get; init; }
	public int? BusinessUnitId { get; init; }
}

/// <summary>The dashboard tiles over the same rows the table lists (scope and filters).</summary>
public sealed record CoachingDashboardSummaryDto
{
	public int Records { get; init; }
	public int Pending { get; init; }
	public int Completed { get; init; }
}

/// <summary>One ticked checkbox as posted: the category it was ticked under and the item (BR-CCH-001).</summary>
public sealed record CoachingTickRequest
{
	public int CategoryId { get; init; }
	public int ItemId { get; init; }

	/// <summary>The "Others" text (BR-CCH-002), plain text. Ignored (not stored) for an item that needs no explanation.</summary>
	public string? Specifics { get; init; }
}

/// <summary>
/// BR-CCH-001…003, BR-CCH-006, ruling R11. Posted as multipart/form-data with the supporting PDFs in <c>files</c>
/// (<c>Ticks[0].CategoryId</c>, <c>Ticks[0].ItemId</c>, <c>Ticks[0].Specifics</c>, ...). There is no date: the coaching
/// date is the server's save time (BR-CCH-003). The supervisor is the signed-in employee.
/// </summary>
public sealed record CreateCoachingRequest
{
	/// <summary>
	/// The form's Campaign/Department, display only (BR-CCH-006): the saved department is the employee's placement;
	/// a value sent here must equal it (else 400 on DepartmentId). Optional.
	/// </summary>
	public int? DepartmentId { get; init; }

	public int EmployeeId { get; init; }

	public IReadOnlyList<CoachingTickRequest>? Ticks { get; init; }

	/// <summary>"Describe performance concerns or issues", rich text, required.</summary>
	public string? PerfConcerns { get; init; }

	/// <summary>"Supervisor Notes", rich text, required.</summary>
	public string? SupervisorNotes { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'supervisor' signature.</summary>
	public string? SupervisorSignature { get; init; }
}

/// <summary>
/// Edit while Pending (BR-SIG-002, ruling R11). Multipart like create, with new PDFs in <c>files</c>. The employee,
/// the department and the coaching date never change; the signatures stay.
/// </summary>
public sealed record UpdateCoachingRequest
{
	public IReadOnlyList<CoachingTickRequest>? Ticks { get; init; }
	public string? PerfConcerns { get; init; }
	public string? SupervisorNotes { get; init; }

	/// <summary>Live attachments of THIS log to remove (soft delete; the file is kept).</summary>
	public IReadOnlyList<int>? RemovedAttachmentIds { get; init; }
}

/// <summary>BR-CCH-004: the coached employee's response, commitment and signature, with the version of the log they read.</summary>
public sealed record AcknowledgeCoachingRequest
{
	/// <summary>Rich text, required.</summary>
	public string? EmployeeResponse { get; init; }

	/// <summary>Rich text, required.</summary>
	public string? EmployeeCommitment { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'employee' signature.</summary>
	public string? Signature { get; init; }

	/// <summary>Required: <see cref="CoachingDetailDto.Version"/> as loaded; a different one is 409.</summary>
	public DateTime? Version { get; init; }
}

/// <summary>The rendered coaching log PDF.</summary>
public sealed record CoachingPdfFile(byte[] Content, string FileName)
{
	public const string ContentType = "application/pdf";
}

/// <summary>
/// What <c>IPdfRenderer</c> receives for the "coaching" template (CoachingDocument): the log and the chosen template.
/// <see cref="Template"/> is null when no template is active (FR I2, BR-SIG-009: empty settings behave as today): the
/// document is the same default layout either way.
/// </summary>
public sealed record CoachingDocumentModel(CoachingDetailDto Log, CoachingTemplateDto? Template);

/// <summary>A supporting PDF opened for download, scope already checked. The caller disposes <see cref="Content"/>.</summary>
public sealed record CoachingAttachmentFile(Stream Content, string FileName, string ContentType);
