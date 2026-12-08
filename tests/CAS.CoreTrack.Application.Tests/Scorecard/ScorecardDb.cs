using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Tests.Access;
using CAS.CoreTrack.Infrastructure.Documents;
using CAS.CoreTrack.Infrastructure.Persistence;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using CAS.CoreTrack.Infrastructure.Persistence.Interceptors;
using CAS.CoreTrack.Infrastructure.Persistence.UnitOfWork;
using CAS.CoreTrack.Infrastructure.Records;
using CAS.CoreTrack.Infrastructure.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using static CAS.CoreTrack.Application.Common.Access.AccessTypeCodes;

namespace CAS.CoreTrack.Application.Tests.Scorecard;

/// <summary>
/// The scr / sfr3 tables and the two HRIS views on SQLite (attached databases named after the
/// schemas), with the real <see cref="CurrentApplicationDbContext"/> model, repositories, unit of work,
/// audit interceptor, <see cref="RecordScope"/>, record lifecycle, Summary Report builder and the
/// scorecard services. Only the caller (ICurrentUser), the org chart (IEmployeeDirectory), the PDF
/// renderer and the email sender are fakes. Each <see cref="Request"/> is one DI scope (one HTTP request).
/// </summary>
public sealed class ScorecardDb : IDisposable
{
	public static readonly DateTime Now = new(2026, 12, 3, 10, 0, 0);

	// The org chart. Departments: 19 (SFR3) and 7. Teams: TlA leads {Agent10, Agent11}; TlB leads {Agent20}.
	public const int Admin = 1, TlA = 2, TlB = 3, Hr = 5, Agent10 = 10, Agent11 = 11, Agent20 = 20;
	public const int Sfr3Department = 19, OtherDepartment = 7;
	public const int AlphaTeam = 100, BravoTeam = 200;
	// Team Roster teams (app.RosterTeams, ISS-001): RosterAlpha is in department 19, RosterBravo in department 7.
	public const int RosterAlpha = 500, RosterBravo = 600;

	private static readonly Dictionary<int, (string[] Codes, int Department, int Team)> People = new()
	{
		[Admin] = ([AccessTypeCodes.Admin], OtherDepartment, BravoTeam),
		[TlA] = ([TeamLead], Sfr3Department, AlphaTeam),
		[TlB] = ([TeamLead], OtherDepartment, BravoTeam),
		[Hr] = ([HrPersonnel], OtherDepartment, BravoTeam),
		[Agent10] = ([Agent], Sfr3Department, AlphaTeam),
		[Agent11] = ([Agent], Sfr3Department, AlphaTeam),
		[Agent20] = ([Agent], OtherDepartment, BravoTeam),
	};

	private static readonly Dictionary<int, HashSet<int>> Teams = new()
	{
		[TlA] = [Agent10, Agent11],
		[TlB] = [Agent20],
	};

	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly ServiceProvider _provider;
	private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

	/// <param name="configure">Extra registrations, added after the defaults (e.g. an IEvaluationCompletedHandler).</param>
	public ScorecardDb(Action<IServiceCollection>? configure = null)
	{
		_connection.Open();
		Exec("""
			ATTACH DATABASE ':memory:' AS app;
			ATTACH DATABASE ':memory:' AS scr;
			ATTACH DATABASE ':memory:' AS sfr3;
			CREATE TABLE app.OperationEmployeeView (IsActive INTEGER, EmployeeId INTEGER, FirstName TEXT, LastName TEXT,
				Position TEXT, ImmediateSuperior INTEGER, DepartmentId INTEGER, TeamId INTEGER, DepartmentGroupId INTEGER,
				DepartmentName TEXT, TeamName TEXT, CompanyEmail TEXT, CoreServiceId INTEGER);
			CREATE TABLE app.TraineeEmployeeView (employee_id INTEGER, eid TEXT, first_name TEXT, last_name TEXT,
				employment_status TEXT, date_hired TEXT, department_id INTEGER, department_name TEXT,
				department_group_id INTEGER, core_service_id INTEGER, team_id INTEGER, team_name TEXT,
				immediate_superior_id INTEGER, company_email TEXT, is_active INTEGER, position TEXT, regularization_date TEXT);
			CREATE TABLE app.DepartmentsView (id INTEGER, Name TEXT, alias TEXT, DepartmentStatusId INTEGER,
				DepartmentGroupId INTEGER, CoreServiceId INTEGER);
			CREATE TABLE app.RosterTeams (TeamId INTEGER PRIMARY KEY, TeamName TEXT NOT NULL, DepartmentId INTEGER,
				DefaultTeamLeadId INTEGER, IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER NOT NULL,
				CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE app.EmployeeRosters (EmployeeRosterId INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeId INTEGER NOT NULL,
				EmployeeName TEXT NOT NULL, EmployeeSystemName TEXT, TeamId INTEGER NOT NULL, TeamLeadId INTEGER,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER NOT NULL,
				CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE app.StaffingLogsView (Id INTEGER, EmployeeId INTEGER, ShiftDate TEXT, ShiftStart TEXT, ShiftEnd TEXT,
				ClockIn TEXT, ClockOut TEXT, Late TEXT, Undertime TEXT, Tag TEXT);
			CREATE TABLE scr.Scorecards (ScorecardId INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeId INTEGER NOT NULL,
				EmployeePosition TEXT, DepartmentId INTEGER, DepartmentName TEXT, EvaluatorId INTEGER NOT NULL,
				PeriodStartDate TEXT NOT NULL, PeriodEndDate TEXT NOT NULL, EvaluationDate TEXT NOT NULL,
				SupervisorComments TEXT, AgentComments TEXT,
				Status TEXT NOT NULL CHECK (Status IN ('Pending', 'Completed')), SnapshotAt TEXT,
				HasSfr3MetricsCard INTEGER NOT NULL, HasSfr3AggregateCard INTEGER NOT NULL,
				IsDeleted INTEGER NOT NULL DEFAULT 0, CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL,
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE scr.Signatures (ScorecardSignatureId INTEGER PRIMARY KEY AUTOINCREMENT,
				ScorecardId INTEGER NOT NULL REFERENCES Scorecards (ScorecardId), Role TEXT NOT NULL,
				SignedByEmployeeId INTEGER NOT NULL, Signature TEXT NOT NULL, SignedAt TEXT NOT NULL,
				IsDeleted INTEGER NOT NULL DEFAULT 0);
			CREATE TABLE scr.AttendanceRecords (AttendanceRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				ScorecardId INTEGER NOT NULL REFERENCES Scorecards (ScorecardId), ShiftDate TEXT NOT NULL,
				ShiftStart TEXT, ShiftEnd TEXT, ClockIn TEXT, ClockOut TEXT,
				AttendanceRemarks TEXT NOT NULL CHECK (AttendanceRemarks IN ('ABSENT', 'LATE', 'UNDERTIME')),
				Late TEXT, Undertime TEXT, CreatedAt TEXT NOT NULL);
			CREATE TABLE scr.ScoreSources (ScoreSourceId INTEGER PRIMARY KEY, SourceCode TEXT NOT NULL UNIQUE,
				SourceName TEXT NOT NULL, Description TEXT, DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE scr.ScoreRecords (ScoreRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				ScorecardId INTEGER NOT NULL REFERENCES Scorecards (ScorecardId),
				ScoreSourceId INTEGER NOT NULL REFERENCES ScoreSources (ScoreSourceId), SourceRecordId INTEGER,
				PeriodStartDate TEXT NOT NULL, Cadence TEXT, PerformanceScore TEXT, Color TEXT, Notes TEXT,
				CreatedAt TEXT NOT NULL);
			CREATE TABLE scr.DepartmentScoreSourceMap (MapId INTEGER PRIMARY KEY, DepartmentId INTEGER NOT NULL,
				ScoreSourceId INTEGER NOT NULL);
			CREATE TABLE sfr3.PerformanceMetrics (MetricId INTEGER PRIMARY KEY, ImportBatchId INTEGER, SystemName TEXT NOT NULL,
				EmployeeId INTEGER, Team TEXT NOT NULL, SubTeam TEXT, StartOfPeriod TEXT NOT NULL, Cadence TEXT NOT NULL,
				PerformanceScore TEXT, Notes TEXT, IsCurrent INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER,
				CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE sfr3.ScorecardAggregates (AggregateId INTEGER PRIMARY KEY, ImportBatchId INTEGER, SystemName TEXT NOT NULL,
				EmployeeId INTEGER, Team TEXT NOT NULL, SubTeam TEXT, Month TEXT NOT NULL, ScorecardCadence TEXT NOT NULL,
				PerformanceScore TEXT, Color TEXT, IsCurrent INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER,
				CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			INSERT INTO scr.ScoreSources (ScoreSourceId, SourceCode, SourceName) VALUES
				(1, 'SFR3_PERFORMANCE_METRIC', 'SFR3 Performance Metrics'),
				(2, 'SFR3_SCORECARD_AGGREGATE', 'SFR3 Scorecard Aggregate');
			""");

		foreach (var (id, person) in People)
			Exec($"INSERT INTO app.OperationEmployeeView VALUES (1, {id}, 'First{id}', 'Last{id}', 'Position{id}', NULL, " +
				$"{person.Department}, {person.Team}, 2, 'Department{person.Department}', 'Team{person.Team}', " +
				$"'e{id}@corp.test', 2)");

		// Everyone is in the HRIS directory (TraineeEmployeeView) and in the department list.
		foreach (var (id, person) in People)
			Exec($"INSERT INTO app.TraineeEmployeeView VALUES ({id}, 'E{id}', 'First{id}', 'Last{id}', 'Active', " +
				$"'2026-01-01 00:00:00', {person.Department}, 'Department{person.Department}', 2, 2, {person.Team}, " +
				$"'Team{person.Team}', NULL, 'e{id}@corp.test', 1, 'Position{id}', NULL)");
		Exec($"INSERT INTO app.DepartmentsView VALUES ({Sfr3Department}, 'Department{Sfr3Department}', NULL, 1, 2, 2), " +
			$"({OtherDepartment}, 'Department{OtherDepartment}', NULL, 1, 2, 2)");

		// The Team Roster: RosterAlpha holds TlA's people, RosterBravo holds TlB's. The HRIS teams 100/200 are unchanged.
		RosterTeam(RosterAlpha, "RosterAlpha", Sfr3Department);
		RosterTeam(RosterBravo, "RosterBravo", OtherDepartment);
		foreach (var (leadId, members) in Teams)
			foreach (var member in members)
				Roster(member, leadId == TlA ? RosterAlpha : RosterBravo, leadId);

		_clock.Now.Returns(Now);

		var services = new ServiceCollection();
		services.AddSingleton(_clock);
		services.AddScoped<Session>();
		services.AddScoped(sp =>
		{
			var session = sp.GetRequiredService<Session>();
			var user = Substitute.For<ICurrentUser>();
			user.UserId.Returns(_ => session.EmployeeId + 1000);
			user.IsAuthenticated.Returns(true);
			user.GetEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(_ => ValueTask.FromResult<int?>(session.EmployeeId));
			user.GetAccessTypeCodesAsync(Arg.Any<CancellationToken>())
				.Returns(_ => ValueTask.FromResult<IReadOnlyCollection<string>>(session.Codes));
			// The harness has no preview: the real access types are the effective ones (BR-OVR-006 setup guard).
			user.IsRealAdminAsync(Arg.Any<CancellationToken>()).Returns(_ =>
				ValueTask.FromResult(session.Codes.Contains(AccessTypeCodes.Admin)));
			// The harness models the controllers' [HasPermission] gate as passed: every permission, unless the
			// request names its own (RequestWithPermissions).
			user.HasPermissionAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(c =>
				ValueTask.FromResult(session.Permissions is not { } granted || granted.Contains(c.Arg<string>())));
			return user;
		});
		services.AddScoped(sp =>
		{
			var session = sp.GetRequiredService<Session>();
			var directory = Substitute.For<IEmployeeDirectory>();
			directory.CurrentEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(_ => (int?)session.EmployeeId);
			directory.IsRosteredAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(c => People.ContainsKey(c.Arg<int>())); // BR-ACC-010: the seeded people are rostered
			directory.GetAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(c =>
				People.TryGetValue(c.Arg<int>(), out var p)
					? new EmployeeInfo(c.Arg<int>(), "F", "L", null, p.Department, $"Department{p.Department}", null, true, p.Codes)
					: null);
			directory.TeamMemberIdsAsync(Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
				.Returns(c => (IReadOnlySet<int>)(Teams.TryGetValue(c.Arg<int>(), out var team) ? team : []));
			directory.DepartmentEmployeeIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
				.Returns(c => (IReadOnlySet<int>)People.Where(p => p.Value.Department == c.Arg<int>()).Select(p => p.Key).ToHashSet());
			directory.SeniorStaffCodesAsync(Arg.Any<CancellationToken>())
				.Returns(new Dictionary<int, IReadOnlyList<string>>());
			return directory;
		});
		services.AddScoped<AuditableEntityInterceptor>();
		services.AddDbContext<CurrentApplicationDbContext>((sp, options) => options
			.UseSqlite(_connection)
			.AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>(), _beforeSave));
		services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
		services.AddSingleton<IQueryExecutor>(Executor);
		services.AddScoped<IDataTableBuilder, DataTableBuilder>();
		services.AddScoped(_ => Substitute.For<IUserAccessRepository>());
		services.AddScoped<IUnitOfWork, UnitOfWork>();
		services.AddScoped<IRecordScope, RecordScope>();
		services.AddSingleton<IRichTextSanitizer>(Sanitizer);
		services.AddSingleton<IPdfRenderer>(Pdf);
		services.AddSingleton<IEmailSender>(Email);
		services.AddSingleton<IEmailTemplate, HtmlEmailTemplate>();
		services.AddSingleton<IEmailLinks>(Links);
		services.AddApplication();
		configure?.Invoke(services);
		_provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
	}

	public CapturingLoggerProvider Logs { get; } = new();
	public FakePdfRenderer Pdf { get; } = new();
	public RecordingEmailSender Email { get; } = new();
	public RecordingQueryExecutor Executor { get; } = new();
	public FakeEmailLinks Links { get; } = new();
	public CountingSanitizer Sanitizer { get; } = new();

	private readonly BeforeSaveHook _beforeSave = new();

	/// <summary>
	/// Runs once, inside the NEXT save of any request, before that save sends its commands: the way to let a
	/// second request commit between the first request's read and its write (a race, deterministically).
	/// </summary>
	public Func<Task>? BeforeNextSave { get => _beforeSave.Action; set => _beforeSave.Action = value; }

	/// <summary>One HTTP request as the given person, with their access types (or the override).</summary>
	public AsyncServiceScope Request(int employeeId, params string[] codes)
	{
		var scope = _provider.CreateAsyncScope();
		var session = scope.ServiceProvider.GetRequiredService<Session>();
		session.EmployeeId = employeeId;
		session.Codes = codes.Length > 0 ? codes : People[employeeId].Codes;
		return scope;
	}

	/// <summary><see cref="Request"/> holding only the given permissions (HasPermissionAsync answers from them).</summary>
	public AsyncServiceScope RequestWithPermissions(int employeeId, IReadOnlyCollection<string> permissions, params string[] codes)
	{
		var scope = Request(employeeId, codes);
		scope.ServiceProvider.GetRequiredService<Session>().Permissions = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
		return scope;
	}

	/// <summary>Moves the shared clock (every later request, save and stamp reads it). Starts at <see cref="Now"/>.</summary>
	public void SetNow(DateTime now) => _clock.Now.Returns(now);

	/// <summary>A scorecard's acknowledge version as its detail carries it (UpdatedAt ?? CreatedAt), read past the scope.</summary>
	public DateTime ScorecardVersion(int id) => ReadVersion(db =>
		db.Scorecards.Where(s => s.ScorecardId == id).Select(s => s.UpdatedAt ?? s.CreatedAt).FirstOrDefault());

	/// <summary>An evaluation's acknowledge version as its detail carries it (UpdatedAt ?? CreatedAt), read past the scope.</summary>
	public DateTime EvaluationVersion(int id) => ReadVersion(db =>
		db.Evaluations.Where(e => e.EvaluationId == id).Select(e => e.UpdatedAt ?? e.CreatedAt).FirstOrDefault());

	private DateTime ReadVersion(Func<CurrentApplicationDbContext, DateTime> read)
	{
		using var scope = _provider.CreateScope();
		return read(scope.ServiceProvider.GetRequiredService<CurrentApplicationDbContext>());
	}

	public void Exec(string sql)
	{
		using var cmd = _connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.ExecuteNonQuery();
	}

	public long Scalar(string sql)
	{
		using var cmd = _connection.CreateCommand();
		cmd.CommandText = sql;
		return Convert.ToInt64(cmd.ExecuteScalar());
	}

	public string? Text(string sql)
	{
		using var cmd = _connection.CreateCommand();
		cmd.CommandText = sql;
		return cmd.ExecuteScalar() as string;
	}

	/// <summary>A row of app.RosterTeams.</summary>
	public void RosterTeam(int teamId, string name, int? departmentId, int? defaultLeadId = null, bool active = true) =>
		Exec($"INSERT INTO app.RosterTeams (TeamId, TeamName, DepartmentId, DefaultTeamLeadId, IsActive, CreatedBy) VALUES " +
			$"({teamId}, '{name}', {Sql(departmentId)}, {Sql(defaultLeadId)}, {(active ? 1 : 0)}, 1)");

	/// <summary>A row of app.EmployeeRosters: the employee on a roster team under a team lead.</summary>
	public void Roster(int employeeId, int teamId, int? teamLeadId, bool active = true) =>
		Exec($"INSERT INTO app.EmployeeRosters (EmployeeId, EmployeeName, EmployeeSystemName, TeamId, TeamLeadId, IsActive, CreatedBy) " +
			$"VALUES ({employeeId}, 'Last{employeeId}, First{employeeId}', 'sys{employeeId}', {teamId}, {Sql(teamLeadId)}, {(active ? 1 : 0)}, 1)");

	private static string Sql(int? value) => value is { } v ? v.ToString() : "NULL";

	/// <summary>A row of app.StaffingLogsView. Date "yyyy-MM-dd"; late "hh:mm:ss".</summary>
	public void Staffing(int employeeId, string date, string tag, string? late = null) =>
		Exec($"INSERT INTO app.StaffingLogsView (Id, EmployeeId, ShiftDate, ShiftStart, ShiftEnd, Late, Tag) VALUES " +
			$"({Scalar("SELECT COUNT(*) FROM app.StaffingLogsView") + 1}, {employeeId}, '{date} 00:00:00', " +
			$"'{date} 08:00:00', '{date} 17:00:00', {(late is null ? "NULL" : $"'{late}'")}, '{tag}')");

	/// <summary>A row of sfr3.PerformanceMetrics.</summary>
	public void Metric(int metricId, int employeeId, string startOfPeriod, decimal score, bool current = true) =>
		Exec($"INSERT INTO sfr3.PerformanceMetrics (MetricId, SystemName, EmployeeId, Team, StartOfPeriod, Cadence, " +
			$"PerformanceScore, Notes, IsCurrent) VALUES ({metricId}, 'sys{employeeId}', {employeeId}, 'T', '{startOfPeriod}', " +
			$"'Weekly', '{score}', 'PPH: 1.5', {(current ? 1 : 0)})");

	/// <summary>A row of sfr3.ScorecardAggregates.</summary>
	public void Aggregate(int aggregateId, int employeeId, string month, decimal score, bool current = true) =>
		Exec($"INSERT INTO sfr3.ScorecardAggregates (AggregateId, SystemName, EmployeeId, Team, Month, ScorecardCadence, " +
			$"PerformanceScore, Color, IsCurrent) VALUES ({aggregateId}, 'sys{employeeId}', {employeeId}, 'T', '{month}', " +
			$"'Monthly', '{score}', 'green', {(current ? 1 : 0)})");

	public void Dispose()
	{
		_provider.Dispose();
		_connection.Dispose();
	}

	private sealed class Session
	{
		public int EmployeeId { get; set; }
		public IReadOnlyCollection<string> Codes { get; set; } = [];

		/// <summary>Null = every permission (the default).</summary>
		public IReadOnlySet<string>? Permissions { get; set; }
	}
}

/// <summary>Records each render; fails on demand.</summary>
public sealed class FakePdfRenderer : IPdfRenderer
{
	public static readonly byte[] Bytes = "%PDF-1.7 fake"u8.ToArray();

	public List<(string Template, object? Model)> Rendered { get; } = [];
	public Exception? Fail { get; set; }

	public Task<byte[]> RenderAsync<TModel>(string templateName, TModel model, CancellationToken ct = default)
	{
		if (Fail is not null) throw Fail;
		Rendered.Add((templateName, model));
		return Task.FromResult(Bytes);
	}
}

/// <summary>The real <see cref="HtmlRichTextSanitizer"/>, counting its calls (R19: a refused comment is never sanitised).</summary>
public sealed class CountingSanitizer : IRichTextSanitizer
{
	private readonly HtmlRichTextSanitizer _inner = new();
	private int _calls;

	public int Calls => Volatile.Read(ref _calls);

	public RichTextContent Sanitize(string? input)
	{
		Interlocked.Increment(ref _calls);
		return _inner.Sanitize(input);
	}
}

/// <summary>Records each message; fails on demand.</summary>
public sealed class RecordingEmailSender : IEmailSender
{
	public List<EmailMessage> Sent { get; } = [];
	public Exception? Fail { get; set; }

	public Task SendAsync(EmailMessage message, CancellationToken ct = default)
	{
		if (Fail is not null) throw Fail;
		Sent.Add(message);
		return Task.CompletedTask;
	}
}

/// <summary>The real executor; keeps the SQL of every list query so a test can check what ran in the database.</summary>
public sealed class RecordingQueryExecutor : IQueryExecutor
{
	private readonly QueryExecutor _inner = new();
	private readonly List<string> _sql = [];

	public IReadOnlyList<string> Sql { get { lock (_sql) return [.. _sql]; } }

	public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default)
	{
		lock (_sql) _sql.Add(query.ToQueryString());
		return _inner.ToListAsync(query, ct);
	}

	public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default) => _inner.CountAsync(query, ct);

	public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default) =>
		_inner.FirstOrDefaultAsync(query, ct);
}

/// <summary>A configurable <see cref="IEmailLinks"/>; set <see cref="AppUrl"/> to null for "not configured".</summary>
public sealed class FakeEmailLinks : IEmailLinks
{
	public string? AppUrl { get; set; } = "https://coretrack.example.test/cas/coretrack/";
}

/// <summary>Runs a one-shot action at the start of a save (see <see cref="ScorecardDb.BeforeNextSave"/>).</summary>
internal sealed class BeforeSaveHook : SaveChangesInterceptor
{
	public Func<Task>? Action { get; set; }

	public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
		DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
	{
		// One-shot, cleared first, so the other request's own save does not run it again.
		if (Action is { } action)
		{
			Action = null;
			await action();
		}

		return await base.SavingChangesAsync(eventData, result, ct);
	}
}
