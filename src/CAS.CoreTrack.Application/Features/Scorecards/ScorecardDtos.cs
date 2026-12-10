using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>One row of the scorecard table and of "My records". Names are the live HRIS names.</summary>
public sealed record ScorecardListItemDto
{
	public int Id { get; init; }
	public int EmployeeId { get; init; }
	public string? EmployeeName { get; init; }
	public int EvaluatorId { get; init; }
	public string? EvaluatorName { get; init; }

	/// <summary>The department copied onto the record at submit.</summary>
	public string? DepartmentName { get; init; }

	public DateOnly EvaluationDate { get; init; }
	public DateOnly PeriodStartDate { get; init; }
	public DateOnly PeriodEndDate { get; init; }

	/// <summary>Pending or Completed (RecordStatus), stored (BR-SIG-005).</summary>
	public string Status { get; init; } = string.Empty;

	public DateTime CreatedAt { get; init; }
}

/// <summary>A scorecard with everything the detail page, the acknowledgement page and the PDF show.</summary>
public sealed record ScorecardDetailDto
{
	public int Id { get; init; }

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

	public string? SupervisorComments { get; init; }
	public string? AgentComments { get; init; }

	public string Status { get; init; } = string.Empty;

	/// <summary>The employee has signed: the record is locked for edit (BR-SIG-002).</summary>
	public bool IsSignedByEmployee { get; init; }

	/// <summary>When the Summary Report was last copied onto the record (BR-SCR-005).</summary>
	public DateTime? SnapshotAt { get; init; }

	public DateTime CreatedAt { get; init; }
	public int? CreatedBy { get; init; }

	/// <summary>
	/// The record's version (<c>UpdatedAt ?? CreatedAt</c>, <see cref="Common.Records.RecordVersion"/>). The acknowledgement
	/// sends back the one it loaded; a record edited since answers 409 (BR-SIG-001, SEC M4).
	/// </summary>
	public DateTime Version { get; init; }

	public IReadOnlyList<ScorecardSignatureDto> Signatures { get; init; } = [];

	/// <summary>The stored snapshot, never recomputed on read (BR-SCR-005).</summary>
	public ScorecardSummaryReportDto SummaryReport { get; init; } = ScorecardSummaryReportDto.Empty;
}

/// <summary>One live signature. Role is 'supervisor' or 'employee' as stored (migrated rows may differ in case).</summary>
public sealed record ScorecardSignatureDto
{
	public string Role { get; init; } = string.Empty;
	public int SignedByEmployeeId { get; init; }
	public string? SignerName { get; init; }

	/// <summary>D5 PNG data URL.</summary>
	public string Signature { get; init; } = string.Empty;

	public DateTime SignedAt { get; init; }
}

/// <summary>
/// The Summary Report as the client shows it: the attendance rows and the two SFR3 cards. A card is
/// shown when its flag is true, even with no rows ("No available report"); BR-SCR-003.
/// </summary>
public sealed record ScorecardSummaryReportDto
{
	public static readonly ScorecardSummaryReportDto Empty = new();

	public IReadOnlyList<SummaryAttendanceRow> Attendance { get; init; } = [];

	/// <summary>ABSENT rows of <see cref="Attendance"/> (old Sfr3EvaluationSummaryReportDto.cs:10).</summary>
	public int AbsenceCount { get; init; }

	/// <summary>LATE rows of <see cref="Attendance"/>, after the grace rule (old :11).</summary>
	public int LateCount { get; init; }

	/// <summary>BR-SCR-003: the SFR3 Performance Metrics card applies.</summary>
	public bool ShowSfr3Metrics { get; init; }

	public IReadOnlyList<ScorecardScoreDto> Sfr3Metrics { get; init; } = [];

	/// <summary>BR-SCR-003: the SFR3 Scorecard Aggregate card applies.</summary>
	public bool ShowSfr3Aggregates { get; init; }

	public IReadOnlyList<ScorecardScoreDto> Sfr3Aggregates { get; init; } = [];
}

/// <summary>One SFR3 score line (scr.ScoreRecords). Notes carries the PPH / Points / Hours text of a metric.</summary>
public sealed record ScorecardScoreDto
{
	public int? SourceRecordId { get; init; }
	public DateOnly PeriodStartDate { get; init; }
	public string? Cadence { get; init; }
	public decimal? PerformanceScore { get; init; }
	public string? Color { get; init; }
	public string? Notes { get; init; }
}

/// <summary>The table request plus the old dashboard's two filters (ScorecardController.cs:72-77).</summary>
public sealed class ScorecardTableRequest : DataTableRequest
{
	/// <summary>The employee's CURRENT HRIS department.</summary>
	public int? DepartmentId { get; set; }

	/// <summary>The employee's CURRENT active roster team ("Business Unit", ADR 0011; null when none).</summary>
	public int? BusinessUnitId { get; set; }
}

/// <summary>The dashboard tiles' filters: the same two as the table, without paging or search.</summary>
public sealed record ScorecardDashboardSummaryRequest
{
	/// <summary>The employee's CURRENT HRIS department.</summary>
	public int? DepartmentId { get; init; }

	/// <summary>The employee's CURRENT active roster team ("Business Unit", ADR 0011; null when none).</summary>
	public int? BusinessUnitId { get; init; }
}

/// <summary>
/// The Scorecard dashboard tiles, all-time, over the same rows the table lists (scope and filters).
/// Sfr3Employees: distinct employees with at least one scorecard showing an SFR3 card, read from the
/// frozen flags (BR-SCR-005), so a signed record never moves in or out of it.
/// </summary>
public sealed record ScorecardDashboardSummaryDto
{
	public int Records { get; init; }
	public int Completed { get; init; }
	public int Pending { get; init; }
	public int Sfr3Employees { get; init; }
}

/// <summary>
/// BR-SCR-001. The evaluator is the signed-in employee and the employee's position and department are
/// copied from HRIS, so none of them is taken from here. DepartmentId is required by the form (the
/// department picker) but the stored department is the employee's own.
/// </summary>
public sealed record CreateScorecardRequest
{
	public int DepartmentId { get; init; }
	public int EmployeeId { get; init; }
	public DateOnly? EvaluationDate { get; init; }
	public DateOnly? PeriodStartDate { get; init; }
	public DateOnly? PeriodEndDate { get; init; }
	public string? SupervisorComments { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'supervisor' signature.</summary>
	public string? SupervisorSignature { get; init; }
}

/// <summary>Edit until the employee signs (BR-SIG-002). The employee and the signatures do not change.</summary>
public sealed record UpdateScorecardRequest
{
	public DateOnly? EvaluationDate { get; init; }
	public DateOnly? PeriodStartDate { get; init; }
	public DateOnly? PeriodEndDate { get; init; }
	public string? SupervisorComments { get; init; }
}

/// <summary>BR-SCR-004: the employee's comments or commitments and signature.</summary>
public sealed record AcknowledgeScorecardRequest
{
	public string? AgentComments { get; init; }

	/// <summary>D5 PNG data URL; stored as the 'employee' signature.</summary>
	public string? Signature { get; init; }

	/// <summary>Required: <see cref="ScorecardDetailDto.Version"/> as loaded; a different one is 409 (SEC M4).</summary>
	public DateTime? Version { get; init; }
}

/// <summary>The live Summary Report preview on the entry form, before anything is saved.</summary>
public sealed record ScorecardSummaryReportRequest
{
	public int EmployeeId { get; init; }
	public DateOnly? PeriodStartDate { get; init; }
	public DateOnly? PeriodEndDate { get; init; }
}

/// <summary>The rendered scorecard PDF.</summary>
public sealed record ScorecardPdfFile(byte[] Content, string FileName)
{
	public const string ContentType = "application/pdf";
}
