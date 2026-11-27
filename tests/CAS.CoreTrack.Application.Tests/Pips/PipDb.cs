using CAS.CoreTrack.Application.Tests.Scorecard;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>
/// <see cref="ScorecardDb"/> (the same org chart, HRIS views, real scope, lifecycle and fakes) plus the pip tables
/// (references/database/Current/pip_tables.sql + pip_align_1's Status), so the PIP services run on the real
/// CurrentApplicationDbContext model over SQLite.
/// <para>Seed: review objectives 1-6 active in display order, 7 retired (the working assumption of six,
/// BR-PIP-003). Admin is an "Operations Manager", TlA and TlB are "Team Lead"s (the L1 / L2 picker's set, SEC L1).</para>
/// </summary>
public sealed class PipDb : IDisposable
{
	public const int Objective1 = 1, Objective6 = 6, RetiredObjective = 7;

	public static readonly int[] ActiveObjectives = [1, 2, 3, 4, 5, 6];

	public PipDb()
	{
		Db = new ScorecardDb();
		Db.Exec("""
			-- EF's SQLite provider drops schemas, so a table name must be unique across the attached databases: the
			-- scorecard tables that share a name with pip's go (Signatures), with the ones that reference them.
			DROP TABLE scr.ScoreRecords;
			DROP TABLE scr.AttendanceRecords;
			DROP TABLE scr.Signatures;
			DROP TABLE scr.Scorecards;
			ATTACH DATABASE ':memory:' AS pip;
			CREATE TABLE pip.Statuses (StatusId INTEGER PRIMARY KEY, StatusName TEXT NOT NULL, Description TEXT,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', StatusCode TEXT NOT NULL UNIQUE,
				DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1, UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE pip.ReviewObjectives (ObjectiveId INTEGER PRIMARY KEY, ObjectiveName TEXT NOT NULL, Description TEXT,
				DisplayOrder INTEGER, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00',
				IsActive INTEGER NOT NULL DEFAULT 1, UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE pip.Templates (TemplateId INTEGER PRIMARY KEY, TemplateName TEXT NOT NULL,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00');
			CREATE TABLE pip.Sessions (SessionId INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeId INTEGER NOT NULL,
				PositionTitle TEXT, DepartmentName TEXT, L1ManagerId INTEGER, L1PositionTitle TEXT, L2ManagerId INTEGER,
				L2PositionTitle TEXT, StatusId INTEGER REFERENCES Statuses (StatusId), PeriodStart TEXT, PeriodEnd TEXT,
				ReviewLength TEXT CHECK (ReviewLength IS NULL OR CAST(ReviewLength AS REAL) >= 0), DurationStart TEXT,
				DurationEnd TEXT, FirstMonthEndReview TEXT, SecondMonthEndReview TEXT, AttachmentFileName TEXT,
				CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL, IsDeleted INTEGER NOT NULL DEFAULT 0,
				DepartmentId INTEGER, UpdatedBy INTEGER, UpdatedAt TEXT,
				Status TEXT NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending', 'Completed')),
				CHECK (PeriodEnd IS NULL OR PeriodStart IS NULL OR PeriodEnd >= PeriodStart),
				CHECK (DurationEnd IS NULL OR DurationStart IS NULL OR DurationEnd >= DurationStart));
			CREATE TABLE pip.Issues (IssueId INTEGER PRIMARY KEY AUTOINCREMENT,
				SessionId INTEGER NOT NULL REFERENCES Sessions (SessionId), Issue TEXT NOT NULL, IssueDetails TEXT,
				CreatedAt TEXT NOT NULL);
			CREATE TABLE pip.Signatures (SignatureId INTEGER PRIMARY KEY AUTOINCREMENT,
				SessionId INTEGER NOT NULL REFERENCES Sessions (SessionId), SignedByEmployeeId INTEGER, Role TEXT NOT NULL
				CHECK (Role IN ('Employee', 'Supervisor')), Signature TEXT NOT NULL, SignedAt TEXT NOT NULL,
				UNIQUE (SessionId, Role));
			CREATE TABLE pip.WeeklyCheckInLogs (WeeklyCheckInId INTEGER PRIMARY KEY AUTOINCREMENT,
				SessionId INTEGER NOT NULL REFERENCES Sessions (SessionId), EvaluationStart TEXT, EvaluationEnd TEXT,
				CheckInDate TEXT, WeeklyCheckoutDate TEXT, EmployeeId INTEGER, ManagerId INTEGER, CreatedBy INTEGER,
				CreatedAt TEXT NOT NULL, IsDeleted INTEGER NOT NULL DEFAULT 0, UpdatedBy INTEGER, UpdatedAt TEXT,
				UNIQUE (WeeklyCheckInId, SessionId),
				CHECK (EvaluationEnd IS NULL OR EvaluationStart IS NULL OR EvaluationEnd >= EvaluationStart));
			CREATE TABLE pip.WeeklyCheckInSignatures (WeeklyCheckInSignatureId INTEGER PRIMARY KEY AUTOINCREMENT,
				WeeklyCheckInId INTEGER NOT NULL REFERENCES WeeklyCheckInLogs (WeeklyCheckInId), Role TEXT NOT NULL
				CHECK (Role IN ('Manager', 'Employee')), SignedByEmployeeId INTEGER, Signature TEXT NOT NULL,
				SignedAt TEXT NOT NULL, UNIQUE (WeeklyCheckInId, Role));
			CREATE TABLE pip.ReviewObjectiveRecords (ObjectiveRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				SessionId INTEGER NOT NULL REFERENCES Sessions (SessionId), WeeklyCheckInId INTEGER NOT NULL,
				ObjectiveId INTEGER NOT NULL REFERENCES ReviewObjectives (ObjectiveId), Notes TEXT, CreatedBy INTEGER,
				CreatedAt TEXT NOT NULL, ObjectiveName TEXT, UpdatedBy INTEGER, UpdatedAt TEXT,
				UNIQUE (WeeklyCheckInId, ObjectiveId),
				FOREIGN KEY (WeeklyCheckInId, SessionId) REFERENCES WeeklyCheckInLogs (WeeklyCheckInId, SessionId));

			INSERT INTO pip.ReviewObjectives (ObjectiveId, ObjectiveName, DisplayOrder, IsActive) VALUES
				(1, 'Quality', 1, 1),
				(2, 'Productivity', 2, 1),
				(3, 'Attendance', 3, 1),
				(4, 'Behaviour', 4, 1),
				(5, 'Communication', 5, 1),
				(6, 'Process Compliance', 6, 1),
				(7, 'Retired Objective', 7, 0);

			-- SEC L1: L1 / L2 must be in the manager picker's set (a Team Lead or a Manager), so the people the tests
			-- name as managers hold such titles: Admin (1) is the L2, TlA (2) the L1, TlB (3) another picker entry.
			UPDATE app.OperationEmployeeView SET Position = 'Operations Manager' WHERE EmployeeId = 1;
			UPDATE app.OperationEmployeeView SET Position = 'Team Lead' WHERE EmployeeId IN (2, 3);
			""");
	}

	public ScorecardDb Db { get; }

	/// <summary>A PIP's acknowledge version as its detail carries it (UpdatedAt ?? CreatedAt), read past the scope.</summary>
	public DateTime Version(int id) =>
		DateTime.Parse(Db.Text($"SELECT COALESCE(UpdatedAt, CreatedAt) FROM pip.Sessions WHERE SessionId = {id}")!);

	/// <summary>A check-in's acknowledge version (UpdatedAt ?? CreatedAt), read past the scope.</summary>
	public DateTime CheckInVersion(int checkInId) =>
		DateTime.Parse(Db.Text($"SELECT COALESCE(UpdatedAt, CreatedAt) FROM pip.WeeklyCheckInLogs WHERE WeeklyCheckInId = {checkInId}")!);

	public void Dispose() => Db.Dispose();
}
