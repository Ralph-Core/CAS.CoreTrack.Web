using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

namespace CAS.CoreTrack.Application.Features.Shared.SummaryReport;

/// <summary>
/// The Summary Report as it is frozen onto a record (BR-SCR-005). Each row maps 1:1 to a column of
/// <c>scr.AttendanceRecords</c> / <c>scr.ScoreRecords</c>, so the owning service copies it without loss
/// (it adds ScorecardId and CreatedAt).
/// </summary>
public sealed record SummaryReportDto(
	IReadOnlyList<SummaryAttendanceRow> Attendance,
	IReadOnlyList<SummaryScoreRow> Scores)
{
	public static readonly SummaryReportDto Empty = new([], []);

	/// <summary>BR-SCR-003: which SFR3 cards apply to the employee's department (shown even with no rows).</summary>
	public Sfr3Cards Cards { get; init; } = Sfr3Cards.None;

	/// <summary>
	/// Absence count shown on the PDF: the ABSENT rows of the list. Same definition as the old portal
	/// (<c>Sfr3EvaluationSummaryReportDto.cs:10</c>, shown at <c>ScorecardDocumentHelper.cs:158</c>).
	/// </summary>
	public int AbsenceCount => Attendance.Count(a => a.AttendanceRemarks == ScorecardAttendanceRemarks.Absent);

	/// <summary>The LATE rows of the list, after the grace rule (old: <c>Sfr3EvaluationSummaryReportDto.cs:11</c>, <c>ScorecardDocumentHelper.cs:159</c>).</summary>
	public int LateCount => Attendance.Count(a => a.AttendanceRemarks == ScorecardAttendanceRemarks.Late);
}

/// <summary>One attendance line; columns of <c>scr.AttendanceRecords</c>.</summary>
public sealed record SummaryAttendanceRow(
	DateOnly ShiftDate,
	DateTime? ShiftStart,
	DateTime? ShiftEnd,
	DateTime? ClockIn,
	DateTime? ClockOut,
	string AttendanceRemarks,
	TimeSpan? Late,
	TimeSpan? Undertime);

/// <summary>One SFR3 score line; columns of <c>scr.ScoreRecords</c>.</summary>
public sealed record SummaryScoreRow(
	int ScoreSourceId,
	int? SourceRecordId,
	DateOnly PeriodStartDate,
	string? Cadence,
	decimal? PerformanceScore,
	string? Color,
	string? Notes);

/// <summary>
/// BR-SCR-003: the SFR3 cards that apply to a department, as the id of the <c>scr.ScoreSources</c> row
/// each card is stored under (null = the card does not apply). An applying card is shown even with no
/// rows (the old PDF's "No available report").
/// </summary>
public sealed record Sfr3Cards(int? MetricsSourceId, int? AggregatesSourceId)
{
	public static readonly Sfr3Cards None = new(null, null);

	public bool ShowMetrics => MetricsSourceId is not null;
	public bool ShowAggregates => AggregatesSourceId is not null;
}
