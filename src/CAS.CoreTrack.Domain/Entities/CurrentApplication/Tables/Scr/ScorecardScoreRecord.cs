namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

/// <summary>
/// scr.ScoreRecords - frozen copy of the performance scores, one table for every source (told apart
/// by ScoreSourceId). CreatedAt is set by the service (D6). No CreatedBy column.
/// </summary>
public class ScorecardScoreRecord
{
	public int ScoreRecordId { get; set; }
	public int ScorecardId { get; set; }

	// Source
	public int ScoreSourceId { get; set; }
	/// <summary>Id of the source row, for traceability.</summary>
	public int? SourceRecordId { get; set; }

	// Score
	public DateOnly PeriodStartDate { get; set; }
	public string? Cadence { get; set; }
	public decimal? PerformanceScore { get; set; }
	public string? Color { get; set; }
	public string? Notes { get; set; }

	public DateTime CreatedAt { get; set; }

	public Scorecard Scorecard { get; set; } = null!;
	public ScoreSource ScoreSource { get; set; } = null!;
}
