using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

/// <summary>
/// scr.ScoreSources - where a score line came from. Shared with pev.ScoreRecords. A new campaign's
/// metrics are a new row here, not a new table.
/// </summary>
public class ScoreSource : IAuditableRecord
{
	public int ScoreSourceId { get; set; }
	/// <summary>Unique. One of <see cref="ScoreSourceCodes"/> today.</summary>
	public string SourceCode { get; set; } = null!;
	public string SourceName { get; set; } = null!;
	public string? Description { get; set; }
	public int? DisplayOrder { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<DepartmentScoreSourceMap> DepartmentScoreSourceMaps { get; set; } = new List<DepartmentScoreSourceMap>();
	public ICollection<ScorecardScoreRecord> ScoreRecords { get; set; } = new List<ScorecardScoreRecord>();
}

/// <summary>The seeded <c>scr.ScoreSources.SourceCode</c> values (Scorecard_Schema.sql, section 5.1).</summary>
public static class ScoreSourceCodes
{
	public const string Sfr3PerformanceMetric = "SFR3_PERFORMANCE_METRIC";
	public const string Sfr3ScorecardAggregate = "SFR3_SCORECARD_AGGREGATE";
}
