using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

/// <summary>
/// scr.Scorecards - the header. EmployeeId, EvaluatorId, DepartmentId and the *By columns are HRIS
/// ids with no FK (cross-schema pass). CreatedBy is INT NOT NULL in the table (required in the
/// mapping); the property is int? only because IAuditableRecord declares it so.
/// </summary>
public class Scorecard : IAuditableRecord
{
	public int ScorecardId { get; set; }

	// Evaluated employee (position and department are snapshotted at submit)
	public int EmployeeId { get; set; }
	public string? EmployeePosition { get; set; }
	/// <summary>Drives scr.DepartmentScoreSourceMap.</summary>
	public int? DepartmentId { get; set; }
	public string? DepartmentName { get; set; }

	// Evaluator (supervisor)
	public int EvaluatorId { get; set; }

	// Evaluation period (inclusive at both ends)
	public DateOnly PeriodStartDate { get; set; }
	public DateOnly PeriodEndDate { get; set; }
	public DateOnly EvaluationDate { get; set; }

	// Comments
	public string? SupervisorComments { get; set; }
	public string? AgentComments { get; set; }

	// Workflow
	/// <summary>'Pending' or 'Completed' (CK_Scorecards_Status).</summary>
	public string Status { get; set; } = null!;
	/// <summary>When attendance and scores were last frozen into the snapshot tables.</summary>
	public DateTime? SnapshotAt { get; set; }
	/// <summary>SFR3 Performance Metrics card applies. Frozen at submit (BR-SCR-005); no DB default, the service sets it.</summary>
	public bool HasSfr3MetricsCard { get; set; }
	/// <summary>SFR3 Scorecard Aggregate card applies. Frozen at submit (BR-SCR-005); no DB default, the service sets it.</summary>
	public bool HasSfr3AggregateCard { get; set; }

	// Audit (IsDeleted = not available on the frontend, ADR 0002)
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public ICollection<ScorecardSignature> Signatures { get; set; } = new List<ScorecardSignature>();
	public ICollection<ScorecardAttendanceRecord> AttendanceRecords { get; set; } = new List<ScorecardAttendanceRecord>();
	public ICollection<ScorecardScoreRecord> ScoreRecords { get; set; } = new List<ScorecardScoreRecord>();
}
