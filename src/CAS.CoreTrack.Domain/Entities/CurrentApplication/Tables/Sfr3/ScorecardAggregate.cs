using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Sfr3;

/// <summary>
/// sfr3.ScorecardAggregates - rows of the monthly scorecard export. Readers use
/// <c>IsCurrent = 1</c>: older uploads stay as history (IsCurrent = 0).
/// </summary>
public class ScorecardAggregate : IAuditableRecord
{
	public int AggregateId { get; set; }
	public int? ImportBatchId { get; set; }

	// Person (as named in SFR3, plus matched employee)
	public string SystemName { get; set; } = null!;
	/// <summary>NULL = no roster match yet.</summary>
	public int? EmployeeId { get; set; }
	public string Team { get; set; } = null!;
	public string? SubTeam { get; set; }

	// Period
	public DateOnly Month { get; set; }
	public string ScorecardCadence { get; set; } = null!;

	// Score
	public decimal? PerformanceScore { get; set; }
	public string? Color { get; set; }
	public bool IsCurrent { get; set; } = true;

	// Audit
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public Sfr3ImportBatch? ImportBatch { get; set; }
}
