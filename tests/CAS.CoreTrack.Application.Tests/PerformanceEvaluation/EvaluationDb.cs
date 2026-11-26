using CAS.CoreTrack.Application.Tests.Scorecard;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.CoreTrack.Application.Tests.PerformanceEvaluation;

/// <summary>
/// <see cref="ScorecardDb"/> (the same org chart, HRIS views, scr / sfr3 tables, real scope, lifecycle, Summary
/// Report builder and fakes) plus the pev tables, so the evaluation services run on the real
/// CurrentApplicationDbContext model over SQLite.
/// <para>Seed: template 1 (the default, BR-PEV-009) with three sections 30 / 35 / 35 holding 3 / 5 / 4
/// criteria (the BR-PEV-002 acceptance shape); template 2 with one 100% section of 2 criteria; the five shared
/// bands of BR-PEV-004 (TemplateId NULL). Department 19 is SFR3 by default (BR-SCR-003), 7 is not.</para>
/// </summary>
public sealed class EvaluationDb : IDisposable
{
	public const int DefaultTemplate = 1, OtherTemplate = 2;
	public const int Skills = 11, Quantity = 12, Approach = 13, OtherSection = 21;

	/// <summary>Criteria of template 1 by section, in display order.</summary>
	public static readonly int[] SkillsCriteria = [111, 112, 113];
	public static readonly int[] QuantityCriteria = [121, 122, 123, 124, 125];
	public static readonly int[] ApproachCriteria = [131, 132, 133, 134];
	public static readonly int[] OtherCriteria = [211, 212];

	public EvaluationDb(Action<IServiceCollection>? configure = null)
	{
		Db = new ScorecardDb(configure);
		Db.Exec("""
			-- EF's SQLite provider drops schemas, so a table name must be unique across the attached databases:
			-- the scorecard tables that share a name with pev's go (the Summary Report keeps scr.ScoreSources and
			-- scr.DepartmentScoreSourceMap).
			DROP TABLE scr.ScoreRecords;
			DROP TABLE scr.AttendanceRecords;
			DROP TABLE scr.Signatures;
			DROP TABLE scr.Scorecards;
			ATTACH DATABASE ':memory:' AS pev;
			CREATE TABLE pev.Templates (TemplateId INTEGER PRIMARY KEY, TemplateName TEXT NOT NULL, Description TEXT,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00',
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE pev.Sections (SectionId INTEGER PRIMARY KEY, TemplateId INTEGER NOT NULL REFERENCES Templates (TemplateId),
				Title TEXT NOT NULL, Description TEXT, Percentage TEXT NOT NULL, DisplayOrder INTEGER,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00',
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE pev.Criteria (CriterionId INTEGER PRIMARY KEY, SectionId INTEGER NOT NULL REFERENCES Sections (SectionId),
				CriterionName TEXT NOT NULL, Description TEXT, DisplayOrder INTEGER NOT NULL,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00',
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE pev.RatingScales (RatingId INTEGER PRIMARY KEY, TemplateId INTEGER REFERENCES Templates (TemplateId),
				Label TEXT NOT NULL, MinScoreInclusive TEXT NOT NULL, MaxScoreInclusive TEXT, DisplayOrder INTEGER,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00',
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE pev.DepartmentTemplateMap (MapId INTEGER PRIMARY KEY, DepartmentId INTEGER NOT NULL,
				TemplateId INTEGER NOT NULL REFERENCES Templates (TemplateId));
			CREATE TABLE pev.Evaluations (EvaluationId INTEGER PRIMARY KEY AUTOINCREMENT,
				TemplateId INTEGER NOT NULL REFERENCES Templates (TemplateId), EmployeeId INTEGER NOT NULL, EmployeePosition TEXT,
				DepartmentId INTEGER, DepartmentName TEXT, EvaluatorId INTEGER NOT NULL,
				PeriodStartDate TEXT NOT NULL, PeriodEndDate TEXT NOT NULL, EvaluationDate TEXT NOT NULL,
				OverallScore TEXT, RatingId INTEGER REFERENCES RatingScales (RatingId), RatingLabel TEXT,
				Strengths TEXT, AreasForImprovement TEXT, AdditionalRemarks TEXT,
				Status TEXT NOT NULL CHECK (Status IN ('Pending', 'Completed')), SnapshotAt TEXT,
				HasSfr3MetricsCard INTEGER NOT NULL, HasSfr3AggregateCard INTEGER NOT NULL,
				IsDeleted INTEGER NOT NULL DEFAULT 0, CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL,
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE pev.Responses (EvaluationResponseId INTEGER PRIMARY KEY AUTOINCREMENT,
				EvaluationId INTEGER NOT NULL REFERENCES Evaluations (EvaluationId),
				SectionId INTEGER NOT NULL REFERENCES Sections (SectionId), SectionPercentage TEXT NOT NULL,
				CriterionId INTEGER NOT NULL REFERENCES Criteria (CriterionId), Score TEXT NOT NULL CHECK (CAST(Score AS REAL) >= 0),
				Comment TEXT, CreatedAt TEXT NOT NULL, UpdatedAt TEXT,
				UNIQUE (EvaluationId, CriterionId));
			CREATE TABLE pev.Signatures (EvaluationSignatureId INTEGER PRIMARY KEY AUTOINCREMENT,
				EvaluationId INTEGER NOT NULL REFERENCES Evaluations (EvaluationId), Role TEXT NOT NULL,
				SignedByEmployeeId INTEGER NOT NULL, Signature TEXT NOT NULL, SignedAt TEXT NOT NULL,
				UNIQUE (EvaluationId, Role));
			CREATE TABLE pev.AttendanceRecords (AttendanceRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				EvaluationId INTEGER NOT NULL REFERENCES Evaluations (EvaluationId), ShiftDate TEXT NOT NULL,
				ShiftStart TEXT, ShiftEnd TEXT, ClockIn TEXT, ClockOut TEXT,
				AttendanceRemarks TEXT NOT NULL CHECK (AttendanceRemarks IN ('ABSENT', 'LATE', 'UNDERTIME')),
				Late TEXT, Undertime TEXT, CreatedAt TEXT NOT NULL);
			CREATE TABLE pev.ScoreRecords (ScoreRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				EvaluationId INTEGER NOT NULL REFERENCES Evaluations (EvaluationId),
				ScoreSourceId INTEGER NOT NULL, SourceRecordId INTEGER,
				PeriodStartDate TEXT NOT NULL, Cadence TEXT, PerformanceScore TEXT, Color TEXT, Notes TEXT,
				CreatedAt TEXT NOT NULL);

			INSERT INTO pev.Templates (TemplateId, TemplateName) VALUES (1, 'Default form'), (2, 'Department 7 form');
			INSERT INTO pev.Sections (SectionId, TemplateId, Title, Percentage, DisplayOrder) VALUES
				(11, 1, 'Skills and Knowledge', '30', 1),
				(12, 1, 'Quantity and Quality of Work', '35', 2),
				(13, 1, 'Approach to Work', '35', 3),
				(21, 2, 'Overall Contribution', '100', 1);
			INSERT INTO pev.Criteria (CriterionId, SectionId, CriterionName, DisplayOrder) VALUES
				(111, 11, 'Job knowledge', 1), (112, 11, 'Tools', 2), (113, 11, 'Learning', 3),
				(121, 12, 'Accuracy', 1), (122, 12, 'Output', 2), (123, 12, 'Timeliness', 3), (124, 12, 'Quality', 4), (125, 12, 'Volume', 5),
				(131, 13, 'Attitude', 1), (132, 13, 'Teamwork', 2), (133, 13, 'Initiative', 3), (134, 13, 'Attendance', 4),
				(211, 21, 'Contribution', 1), (212, 21, 'Ownership', 2);
			INSERT INTO pev.RatingScales (RatingId, TemplateId, Label, MinScoreInclusive, MaxScoreInclusive, DisplayOrder) VALUES
				(1, NULL, 'Outstanding', '4.9', '5', 1),
				(2, NULL, 'Exceeds', '4', '4.89', 2),
				(3, NULL, 'Meets', '3', '3.99', 3),
				(4, NULL, 'Needs Improvement/Marginal', '2', '2.99', 4),
				(5, NULL, 'Unsatisfactory', '0', '1.99', 5);
			""");
	}

	public ScorecardDb Db { get; }

	public void Dispose() => Db.Dispose();
}
