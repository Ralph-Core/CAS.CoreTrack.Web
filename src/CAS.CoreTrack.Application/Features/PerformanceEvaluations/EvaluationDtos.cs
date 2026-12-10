using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Scorecards;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>One row of the evaluation table and of "My records". Names are the live HRIS names.</summary>
public sealed record EvaluationListItemDto
{
	public int Id { get; init; }
	public int EmployeeId { get; init; }
	public string? EmployeeName { get; init; }
	public int EvaluatorId { get; init; }
	public string? EvaluatorName { get; init; }

	/// <summary>The department copied onto the evaluation at submit.</summary>
	public string? DepartmentName { get; init; }

	public DateOnly EvaluationDate { get; init; }
	public DateOnly PeriodStartDate { get; init; }
	public DateOnly PeriodEndDate { get; init; }

	/// <summary>The stored overall, 3 decimals (BR-PEV-003); null only on a migrated row that has none.</summary>
	public decimal? OverallScore { get; init; }

	/// <summary>The band label frozen at save (BR-PEV-008).</summary>
	public string? RatingLabel { get; init; }

	/// <summary>Pending or Completed (RecordStatus), stored (BR-SIG-005).</summary>
	public string Status { get; init; } = string.Empty;

	public DateTime CreatedAt { get; init; }
}

/// <summary>An evaluation with everything the detail page, the acknowledgement page and the PDF show.</summary>
public sealed record EvaluationDetailDto
{
	public int Id { get; init; }
	public int TemplateId { get; init; }
	public string? TemplateName { get; init; }

	// Employee (position and department as copied at submit)
	public int EmployeeId { get; init; }
	public string? EmployeeFirstName { get; init; }
	public string? EmployeeLastName { get; init; }
	public string? EmployeeName { get; init; }
	public string? EmployeePosition { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }

	/// <summary>The employee's current active roster team (the "Business Unit", ADR 0011; null when none); live, not snapshotted.</summary>
	public string? BusinessUnit { get; init; }

	// Evaluator
	public int EvaluatorId { get; init; }
	public string? EvaluatorName { get; init; }

	public DateOnly EvaluationDate { get; init; }
	public DateOnly PeriodStartDate { get; init; }
	public DateOnly PeriodEndDate { get; init; }

	// Result, as saved (BR-PEV-008): never recomputed from the live template or bands.
	public decimal? OverallScore { get; init; }
	public int? RatingId { get; init; }
	public string? RatingLabel { get; init; }

	/// <summary>The scored sections with their SAVED weights (BR-PEV-008), in template display order.</summary>
	public IReadOnlyList<EvaluationSectionResultDto> Sections { get; init; } = [];

	/// <summary>
	/// The current bands of this evaluation's template, for the edit page's live preview only. The saved
	/// <see cref="RatingLabel"/> is what the evaluation shows; the server re-picks the band on save.
	/// </summary>
	public IReadOnlyList<EvaluationRatingBandDto> RatingBands { get; init; } = [];

	// Developmental Action Plan (sanitised rich text, BR-PEV-006)
	public string? Strengths { get; init; }
	public string? AreasForImprovement { get; init; }
	public string? AdditionalRemarks { get; init; }

	public string Status { get; init; } = string.Empty;

	/// <summary>The employee has signed: the evaluation is locked for edit (BR-SIG-002).</summary>
	public bool IsSignedByEmployee { get; init; }

	/// <summary>When the Summary Report was last copied onto the evaluation (BR-PEV-010).</summary>
	public DateTime? SnapshotAt { get; init; }

	public DateTime CreatedAt { get; init; }
	public int? CreatedBy { get; init; }

	/// <summary>
	/// The record's version (<c>UpdatedAt ?? CreatedAt</c>, <see cref="Common.Records.RecordVersion"/>). The acknowledgement
	/// sends back the one it loaded; a record edited since answers 409 (BR-SIG-001, SEC M4).
	/// </summary>
	public DateTime Version { get; init; }

	public IReadOnlyList<EvaluationSignatureDto> Signatures { get; init; } = [];

	/// <summary>
	/// The stored snapshot, never recomputed on read (BR-PEV-010). The same shape as the Scorecard's, so the
	/// client's Summary Report components (Plan 02) render both.
	/// </summary>
	public ScorecardSummaryReportDto SummaryReport { get; init; } = ScorecardSummaryReportDto.Empty;
}

/// <summary>One scored section of a saved evaluation.</summary>
public sealed record EvaluationSectionResultDto
{
	public int SectionId { get; init; }
	public string Title { get; init; } = string.Empty;
	public string? Description { get; init; }

	/// <summary>The weight saved with the evaluation (pev.Responses.SectionPercentage), 30 = 30%.</summary>
	public decimal Percentage { get; init; }

	/// <summary>
	/// BR-PEV-002: the section's weighted contribution (average x weight / 100), UNROUNDED (BR-PEV-003); the
	/// contributions add up to the overall before its one rounding. Format it for display only.
	/// </summary>
	public decimal Rating { get; init; }

	public IReadOnlyList<EvaluationScoreItemDto> Items { get; init; } = [];
}

/// <summary>One criterion's saved score and note.</summary>
public sealed record EvaluationScoreItemDto
{
	public int CriterionId { get; init; }
	public string CriterionName { get; init; } = string.Empty;
	public string? Description { get; init; }
	public decimal Score { get; init; }
	public string? Comment { get; init; }
}

/// <summary>A rating band (pev.RatingScales). The band is the highest MinScore the overall reaches (BR-PEV-004).</summary>
public sealed record EvaluationRatingBandDto
{
	public int RatingId { get; init; }
	public string Label { get; init; } = string.Empty;
	public decimal MinScore { get; init; }

	/// <summary>Display only; never used to pick a band (the old maxima leave gaps).</summary>
	public decimal? MaxScore { get; init; }
}

/// <summary>One signature. Role is 'supervisor' or 'employee' as stored (migrated rows may differ in case).</summary>
public sealed record EvaluationSignatureDto
{
	public string Role { get; init; } = string.Empty;
	public int SignedByEmployeeId { get; init; }
	public string? SignerName { get; init; }

	/// <summary>D5 PNG data URL.</summary>
	public string Signature { get; init; } = string.Empty;

	public DateTime SignedAt { get; init; }
}

/// <summary>The evaluation form a new evaluation is scored on (BR-PEV-009): active sections and criteria.</summary>
public sealed record EvaluationTemplateDto
{
	public int TemplateId { get; init; }
	public string TemplateName { get; init; } = string.Empty;
	public string? Description { get; init; }

	/// <summary>True when the department has no active mapped template and the default applies (BR-PEV-009).</summary>
	public bool IsDefault { get; init; }

	/// <summary>
	/// The department the template was chosen for. With <c>employeeId</c> it is the employee's placement department,
	/// the one create stores and scores against (FR I4); otherwise the requested <c>departmentId</c>. Null when
	/// neither is known (the default template).
	/// </summary>
	public int? DepartmentId { get; init; }

	public IReadOnlyList<EvaluationTemplateSectionDto> Sections { get; init; } = [];
	public IReadOnlyList<EvaluationRatingBandDto> RatingBands { get; init; } = [];
}

public sealed record EvaluationTemplateSectionDto
{
	public int SectionId { get; init; }
	public string Title { get; init; } = string.Empty;
	public string? Description { get; init; }

	/// <summary>The live weight, 30 = 30% (BR-PEV-001). Saved onto each response when scored (BR-PEV-008).</summary>
	public decimal Percentage { get; init; }

	public IReadOnlyList<EvaluationTemplateCriterionDto> Criteria { get; init; } = [];
}

public sealed record EvaluationTemplateCriterionDto
{
	public int CriterionId { get; init; }
	public string CriterionName { get; init; } = string.Empty;
	public string? Description { get; init; }
}

/// <summary>The table request plus the old dashboard's two filters (PerformanceEvaluationController.cs dashboard).</summary>
public sealed class EvaluationTableRequest : DataTableRequest
{
	/// <summary>The employee's CURRENT HRIS department.</summary>
	public int? DepartmentId { get; set; }

	/// <summary>The employee's CURRENT active roster team ("Business Unit", ADR 0011; null when none).</summary>
	public int? BusinessUnitId { get; set; }
}

/// <summary>The dashboard tiles' filters: the same two as the table, without paging or search.</summary>
public sealed record EvaluationDashboardSummaryRequest
{
	public int? DepartmentId { get; init; }
	public int? BusinessUnitId { get; init; }
}

/// <summary>
/// The dashboard tiles over the same rows the table lists (scope and filters). Sfr3Employees: distinct
/// employees with at least one evaluation showing an SFR3 card, from the frozen flags (BR-PEV-010).
/// </summary>
public sealed record EvaluationDashboardSummaryDto
{
	public int Records { get; init; }
	public int Completed { get; init; }
	public int Pending { get; init; }
	public int Sfr3Employees { get; init; }
}

/// <summary>One criterion's score as posted. Every criterion of the form is posted once (BR-PEV-001, S3).</summary>
public sealed record EvaluationScoreRequest
{
	public int CriterionId { get; init; }

	/// <summary>0 to 5, at most 2 decimals (pev.Responses.Score is decimal(4,2)).</summary>
	public decimal? Score { get; init; }

	/// <summary>The "Note / Remarks" column; plain text, optional.</summary>
	public string? Comment { get; init; }
}

/// <summary>
/// BR-PEV-006 / BR-SCR-001. The evaluator is the signed-in employee and the employee's position, department
/// and the template come from the server, so none of them is taken from here. DepartmentId is the form's
/// picker; the stored department is the employee's own.
/// </summary>
public sealed record CreateEvaluationRequest
{
	/// <summary>
	/// The form's department picker: required (BR-SCR-001, as Scorecard) but display-only. The stored department,
	/// the template (BR-PEV-009) and the SFR3 cards come from the employee's placement (FR I4), the same lookup
	/// <c>GET template?employeeId=</c> answers with.
	/// </summary>
	public int DepartmentId { get; init; }
	public int EmployeeId { get; init; }
	public DateOnly? EvaluationDate { get; init; }
	public DateOnly? PeriodStartDate { get; init; }
	public DateOnly? PeriodEndDate { get; init; }
	public IReadOnlyList<EvaluationScoreRequest>? Responses { get; init; }
	public string? Strengths { get; init; }
	public string? AreasForImprovement { get; init; }
	public string? AdditionalRemarks { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'supervisor' signature.</summary>
	public string? SupervisorSignature { get; init; }
}

/// <summary>Edit until the employee signs (BR-SIG-002). The employee, template, weights and signatures do not change.</summary>
public sealed record UpdateEvaluationRequest
{
	public DateOnly? EvaluationDate { get; init; }
	public DateOnly? PeriodStartDate { get; init; }
	public DateOnly? PeriodEndDate { get; init; }
	public IReadOnlyList<EvaluationScoreRequest>? Responses { get; init; }
	public string? Strengths { get; init; }
	public string? AreasForImprovement { get; init; }
	public string? AdditionalRemarks { get; init; }
}

/// <summary>
/// BR-PEV-005: the employee's acknowledgement is the signature alone (no comments), sent with the version of the
/// evaluation the employee read.
/// </summary>
public sealed record AcknowledgeEvaluationRequest
{
	/// <summary>D5 PNG data URL; stored as the 'employee' signature.</summary>
	public string? Signature { get; init; }

	/// <summary>Required: <see cref="EvaluationDetailDto.Version"/> as loaded; a different one is 409 (SEC M4).</summary>
	public DateTime? Version { get; init; }
}

/// <summary>The live Summary Report preview on the entry form, before anything is saved.</summary>
public sealed record EvaluationSummaryReportRequest
{
	public int EmployeeId { get; init; }
	public DateOnly? PeriodStartDate { get; init; }
	public DateOnly? PeriodEndDate { get; init; }
}

/// <summary>The rendered evaluation PDF.</summary>
public sealed record EvaluationPdfFile(byte[] Content, string FileName)
{
	public const string ContentType = "application/pdf";
}
