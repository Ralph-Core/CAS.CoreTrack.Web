using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

/// <summary>
/// pev.Evaluations - the header. EmployeeId, EvaluatorId, DepartmentId and the *By columns are HRIS
/// ids with no FK (cross-schema pass). CreatedBy is INT NOT NULL in the table (required in the
/// mapping); the property is int? only because IAuditableRecord declares it so. The score, band label
/// and section weights are frozen when saved (BR-PEV-008): never recompute them from the live template.
/// </summary>
public class Evaluation : IAuditableRecord
{
	public int EvaluationId { get; set; }
	public int TemplateId { get; set; }

	// Evaluated employee (position and department are snapshotted at submit)
	public int EmployeeId { get; set; }
	public string? EmployeePosition { get; set; }
	/// <summary>Drives pev.DepartmentTemplateMap and the HR (SFR3) scope.</summary>
	public int? DepartmentId { get; set; }
	public string? DepartmentName { get; set; }

	// Evaluator (supervisor)
	public int EvaluatorId { get; set; }

	// Evaluation period (inclusive at both ends)
	public DateOnly PeriodStartDate { get; set; }
	public DateOnly PeriodEndDate { get; set; }
	public DateOnly EvaluationDate { get; set; }

	// Result (frozen when saved)
	/// <summary>DECIMAL(6,3), rounded once to 3 decimals before the band is picked (BR-PEV-003).</summary>
	public decimal? OverallScore { get; set; }
	/// <summary>The band matched at save time.</summary>
	public int? RatingId { get; set; }
	/// <summary>Label snapshot, so a band edit never changes a saved evaluation (BR-PEV-008).</summary>
	public string? RatingLabel { get; set; }

	// Comments
	public string? Strengths { get; set; }
	public string? AreasForImprovement { get; set; }
	public string? AdditionalRemarks { get; set; }

	// Workflow
	/// <summary>'Pending' or 'Completed' (CK_Evaluations_Status; the values of RecordStatus in Application).</summary>
	public string Status { get; set; } = null!;
	/// <summary>When attendance and scores were last frozen into the snapshot tables.</summary>
	public DateTime? SnapshotAt { get; set; }
	/// <summary>SFR3 Performance Metrics card applies. Frozen at submit (BR-PEV-010); no DB default, the service sets it.</summary>
	public bool HasSfr3MetricsCard { get; set; }
	/// <summary>SFR3 Scorecard Aggregate card applies. Frozen at submit (BR-PEV-010); no DB default, the service sets it.</summary>
	public bool HasSfr3AggregateCard { get; set; }

	// Audit (IsDeleted = not available on the frontend, ADR 0002)
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public EvaluationTemplate Template { get; set; } = null!;
	public EvaluationRatingScale? Rating { get; set; }
	public ICollection<EvaluationResponse> Responses { get; set; } = new List<EvaluationResponse>();
	public ICollection<EvaluationSignature> Signatures { get; set; } = new List<EvaluationSignature>();
	public ICollection<EvaluationAttendanceRecord> AttendanceRecords { get; set; } = new List<EvaluationAttendanceRecord>();
	public ICollection<EvaluationScoreRecord> ScoreRecords { get; set; } = new List<EvaluationScoreRecord>();
}
