using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Tests.Scorecard;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Ovr.OvrCascadeTests;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>
/// <see cref="ScorecardDb"/> (the same org chart, HRIS views, real scope, lifecycle and fakes) plus the ovr tables
/// (references/database/Current/ovr_tables.sql), seeded with <see cref="OvrCascadeTests.Setup"/>, so the OVR services
/// run on the real CurrentApplicationDbContext model over SQLite.
/// <para>The directory fake is decorated so a person has a real-looking name and position (the snapshot source,
/// BR-OVR-002 / BR-OVR-005): "First{id} Last{id}", Admin "Operations Manager", TlA / TlB "Team Lead", anyone else
/// "Position{id}". The view carries the same titles, so Admin, TlA and TlB are the Team Lead picker's set.</para>
/// </summary>
public sealed class OvrDb : IDisposable
{
	/// <summary>BR-ACC-003: the senior-staff map the directory answers (empty unless a test fills it).</summary>
	public Dictionary<int, IReadOnlyList<string>> Senior { get; } = new();

	public OvrDb()
	{
		Db = new ScorecardDb(DecorateDirectory);
		Db.Exec("""
			-- EF's SQLite provider drops schemas, so a table name must be unique across the attached databases: the
			-- scorecard tables that share a name with ovr's go (Signatures), with the ones that reference them.
			DROP TABLE scr.ScoreRecords;
			DROP TABLE scr.AttendanceRecords;
			DROP TABLE scr.Signatures;
			DROP TABLE scr.Scorecards;
			ATTACH DATABASE ':memory:' AS ovr;
			CREATE TABLE ovr.ViolationTypes (ViolationTypeId INTEGER PRIMARY KEY, ViolationTypeCode TEXT NOT NULL UNIQUE,
				ViolationName TEXT NOT NULL, Description TEXT, RequiresExplanation INTEGER NOT NULL DEFAULT 0, DisplayOrder INTEGER,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00',
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE ovr.OffenseLevels (OffenseLevelId INTEGER PRIMARY KEY, OffenseLevelCode TEXT NOT NULL UNIQUE,
				OffenseLevelName TEXT NOT NULL, DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER,
				CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE ovr.ViolationOffenseLevelMap (MapId INTEGER PRIMARY KEY AUTOINCREMENT,
				ViolationTypeId INTEGER NOT NULL REFERENCES ViolationTypes (ViolationTypeId),
				OffenseLevelId INTEGER NOT NULL REFERENCES OffenseLevels (OffenseLevelId),
				UNIQUE (ViolationTypeId, OffenseLevelId));
			CREATE TABLE ovr.OffenseItems (OffenseItemId INTEGER PRIMARY KEY, ViolationTypeId INTEGER REFERENCES ViolationTypes (ViolationTypeId),
				OffenseLevelId INTEGER REFERENCES OffenseLevels (OffenseLevelId), OffenseCode TEXT NOT NULL, OffenseName TEXT NOT NULL,
				Description TEXT, RequiresExplanation INTEGER NOT NULL DEFAULT 0, DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT,
				UNIQUE (ViolationTypeId, OffenseLevelId, OffenseCode),
				FOREIGN KEY (ViolationTypeId, OffenseLevelId) REFERENCES ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId));
			CREATE TABLE ovr.SanctionTypes (SanctionTypeId INTEGER PRIMARY KEY, SanctionCode TEXT NOT NULL UNIQUE, SanctionName TEXT NOT NULL,
				Description TEXT, DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER,
				CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE ovr.ViolationOffenseLevelSanctionMap (MapId INTEGER PRIMARY KEY AUTOINCREMENT, ViolationTypeId INTEGER NOT NULL,
				OffenseLevelId INTEGER NOT NULL, SanctionTypeId INTEGER NOT NULL REFERENCES SanctionTypes (SanctionTypeId),
				UNIQUE (ViolationTypeId, OffenseLevelId, SanctionTypeId),
				FOREIGN KEY (ViolationTypeId, OffenseLevelId) REFERENCES ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId));
			CREATE TABLE ovr.Templates (TemplateId INTEGER PRIMARY KEY, TemplateName TEXT NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00');
			CREATE TABLE ovr.ViolationReports (ReportId INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeId INTEGER NOT NULL,
				EmployeeFullName TEXT, PositionTitle TEXT, DepartmentName TEXT, TeamLead1Id INTEGER, TeamLead2Id INTEGER,
				DiscussionSummary TEXT, ViolationSummary TEXT, EmployeeCommentsCommitments TEXT, SupervisorCommentsCommitments TEXT,
				AdditionalNotes TEXT, CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL, IsDeleted INTEGER NOT NULL DEFAULT 0,
				DepartmentId INTEGER, Status TEXT NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending', 'Completed')),
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE ovr.ViolationRecords (ViolationRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				ReportId INTEGER NOT NULL REFERENCES ViolationReports (ReportId),
				ViolationTypeId INTEGER NOT NULL REFERENCES ViolationTypes (ViolationTypeId), Specifics TEXT,
				CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL, ViolationName TEXT, UNIQUE (ReportId, ViolationTypeId));
			CREATE TABLE ovr.OffenseRecords (OffenseRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				ReportId INTEGER NOT NULL REFERENCES ViolationReports (ReportId),
				OffenseItemId INTEGER NOT NULL REFERENCES OffenseItems (OffenseItemId), Specifics TEXT, CreatedBy INTEGER,
				CreatedAt TEXT NOT NULL, OffenseName TEXT, OffenseLevelId INTEGER REFERENCES OffenseLevels (OffenseLevelId),
				OffenseLevelName TEXT, UNIQUE (ReportId, OffenseItemId));
			CREATE TABLE ovr.SanctionRecords (SanctionRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				ReportId INTEGER NOT NULL REFERENCES ViolationReports (ReportId),
				SanctionTypeId INTEGER NOT NULL REFERENCES SanctionTypes (SanctionTypeId), CreatedBy INTEGER, CreatedAt TEXT NOT NULL,
				SanctionName TEXT, UNIQUE (ReportId, SanctionTypeId));
			CREATE TABLE ovr.Signatures (SignatureId INTEGER PRIMARY KEY AUTOINCREMENT,
				ReportId INTEGER NOT NULL REFERENCES ViolationReports (ReportId), SignedByEmployeeId INTEGER, Role TEXT NOT NULL
				CHECK (Role IN ('Employee', 'Supervisor')), Signature TEXT NOT NULL, SignedAt TEXT NOT NULL, UNIQUE (ReportId, Role));

			-- The Team Lead picker's set (BR-OVR-002, as PIP's SEC L1): Admin, TlA and TlB.
			UPDATE app.OperationEmployeeView SET Position = 'Operations Manager' WHERE EmployeeId = 1;
			UPDATE app.OperationEmployeeView SET Position = 'Team Lead' WHERE EmployeeId IN (2, 3);
			""");

		foreach (var v in Setup.Violations)
			Db.Exec($"INSERT INTO ovr.ViolationTypes (ViolationTypeId, ViolationTypeCode, ViolationName, RequiresExplanation, DisplayOrder, IsActive) " +
				$"VALUES ({v.Id}, '{v.Code}', '{v.Name}', {Bit(v.RequiresExplanation)}, {v.DisplayOrder}, {Bit(v.IsActive)})");
		foreach (var l in Setup.Levels)
			Db.Exec($"INSERT INTO ovr.OffenseLevels (OffenseLevelId, OffenseLevelCode, OffenseLevelName, DisplayOrder, IsActive) " +
				$"VALUES ({l.Id}, '{l.Code}', '{l.Name}', {l.DisplayOrder}, {Bit(l.IsActive)})");
		foreach (var m in Setup.LevelMap)
			Db.Exec($"INSERT INTO ovr.ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId) VALUES ({m.ViolationTypeId}, {m.OffenseLevelId})");
		foreach (var i in Setup.Items)
			Db.Exec($"INSERT INTO ovr.OffenseItems (OffenseItemId, ViolationTypeId, OffenseLevelId, OffenseCode, OffenseName, RequiresExplanation, " +
				$"DisplayOrder, IsActive) VALUES ({i.Id}, {Sql(i.ViolationTypeId)}, {Sql(i.OffenseLevelId)}, '{i.Code}', '{i.Name}', " +
				$"{Bit(i.RequiresExplanation)}, {i.DisplayOrder}, {Bit(i.IsActive)})");
		foreach (var s in Setup.Sanctions)
			Db.Exec($"INSERT INTO ovr.SanctionTypes (SanctionTypeId, SanctionCode, SanctionName, DisplayOrder, IsActive) " +
				$"VALUES ({s.Id}, '{s.Code}', '{s.Name}', {s.DisplayOrder}, {Bit(s.IsActive)})");
		foreach (var m in Setup.SanctionMap)
			Db.Exec($"INSERT INTO ovr.ViolationOffenseLevelSanctionMap (ViolationTypeId, OffenseLevelId, SanctionTypeId) " +
				$"VALUES ({m.ViolationTypeId}, {m.OffenseLevelId}, {m.SanctionTypeId})");
	}

	public ScorecardDb Db { get; }

	/// <summary>A report's acknowledge version as its detail carries it (UpdatedAt ?? CreatedAt), read past the scope.</summary>
	public DateTime Version(int id) =>
		DateTime.Parse(Db.Text($"SELECT COALESCE(UpdatedAt, CreatedAt) FROM ovr.ViolationReports WHERE ReportId = {id}")!);

	/// <summary>The title HRIS gives a person in these tests.</summary>
	public static string PositionOf(int employeeId) => employeeId switch
	{
		ScorecardDb.Admin => "Operations Manager",
		ScorecardDb.TlA or ScorecardDb.TlB => "Team Lead",
		_ => $"Position{employeeId}"
	};

	public void Dispose() => Db.Dispose();

	private static string Bit(bool value) => value ? "1" : "0";

	private static string Sql(int? value) => value?.ToString() ?? "NULL";

	private void DecorateDirectory(IServiceCollection services)
	{
		var original = services.Last(d => d.ServiceType == typeof(IEmployeeDirectory));
		services.Remove(original);
		services.AddScoped<IEmployeeDirectory>(sp => new NamedDirectory((IEmployeeDirectory)original.ImplementationFactory!(sp), Senior));
	}

	/// <summary>The org chart's directory with names and positions (everything else forwarded).</summary>
	private sealed class NamedDirectory(IEmployeeDirectory inner, IReadOnlyDictionary<int, IReadOnlyList<string>> senior) : IEmployeeDirectory
	{
		public async Task<EmployeeInfo?> GetAsync(int employeeId, CancellationToken ct = default) =>
			await inner.GetAsync(employeeId, ct) is { } info
				? info with { FirstName = $"First{employeeId}", LastName = $"Last{employeeId}", Position = PositionOf(employeeId) }
				: null;

		public Task<int?> CurrentEmployeeIdAsync(CancellationToken ct = default) => inner.CurrentEmployeeIdAsync(ct);

		public Task<IReadOnlySet<int>> TeamMemberIdsAsync(int leadEmployeeId, bool includeSubTeams, CancellationToken ct = default) =>
			inner.TeamMemberIdsAsync(leadEmployeeId, includeSubTeams, ct);

		public Task<bool> IsRosteredAsync(int employeeId, CancellationToken ct = default) =>
			inner.IsRosteredAsync(employeeId, ct);

		public Task<IReadOnlySet<int>> DepartmentEmployeeIdsAsync(int departmentId, CancellationToken ct = default) =>
			inner.DepartmentEmployeeIdsAsync(departmentId, ct);

		public Task<IReadOnlyDictionary<int, IReadOnlyList<string>>> SeniorStaffCodesAsync(CancellationToken ct = default) =>
			Task.FromResult(senior);
	}
}
