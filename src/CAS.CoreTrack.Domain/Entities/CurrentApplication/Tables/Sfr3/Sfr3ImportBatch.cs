namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Sfr3;

/// <summary>
/// sfr3.ImportBatches - one row per uploaded SFR3 file. Mapped faithfully for the FK from the score
/// tables; the SFR3 module (Plan 08) extends it. ImportedAt is set by the service (D6).
/// </summary>
public class Sfr3ImportBatch
{
	public int ImportBatchId { get; set; }

	// Upload
	/// <summary>One of <see cref="Sfr3ImportTypes"/> (CK_ImportBatches_ImportType).</summary>
	public string ImportType { get; set; } = null!;
	public string FileName { get; set; } = null!;

	// Result
	public int RowsRead { get; set; }
	public int RowsImported { get; set; }
	public int RowsUpdated { get; set; }
	public int RowsUnmatched { get; set; }
	public int RowsRejected { get; set; }
	public string? ErrorsJson { get; set; }

	// Who / when
	/// <summary>HRIS employee id.</summary>
	public int ImportedBy { get; set; }
	public DateTime ImportedAt { get; set; }

	public ICollection<PerformanceMetric> PerformanceMetrics { get; set; } = new List<PerformanceMetric>();
	public ICollection<ScorecardAggregate> ScorecardAggregates { get; set; } = new List<ScorecardAggregate>();
}

/// <summary>The values CK_ImportBatches_ImportType allows. Add here and to the CHECK together.</summary>
public static class Sfr3ImportTypes
{
	public const string PerformanceMetrics = "PERFORMANCE_METRICS";
	public const string ScorecardAggregates = "SCORECARD_AGGREGATES";
}
