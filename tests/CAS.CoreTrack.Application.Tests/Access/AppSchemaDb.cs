using System.Security.Claims;
using CAS.CoreTrack.Application;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Infrastructure.Identity;
using CAS.CoreTrack.Infrastructure.Persistence;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using CAS.CoreTrack.Infrastructure.Persistence.Interceptors;
using CAS.CoreTrack.Infrastructure.Persistence.Repositories;
using CAS.CoreTrack.Infrastructure.Persistence.UnitOfWork;
using CAS.CoreTrack.Infrastructure.Records;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// The app access tables on SQLite with the real model and the production service graph. The app
/// schema is an attached database; the views are plain tables with only the columns the code reads.
/// Each <see cref="Request"/> is one DI scope, i.e. one HTTP request.
/// </summary>
public sealed class AppSchemaDb : IDisposable
{
	public static readonly DateTime Now = new(2026, 11, 20, 9, 30, 0);

	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly ServiceProvider _provider;

	public AppSchemaDb()
	{
		_connection.Open();
		// SEC H1: CurrentUser compares the HR-list emails under SQL Server's Latin1_General_CI_AS on both sides.
		// SQLite has no such collation; this stand-in (case-insensitive, as on SQL Server) keeps the tests running
		// that exact query rather than bypassing it.
		_connection.CreateCollation(CurrentUser.HrEmailCollation,
			(x, y) => string.Compare(x, y, StringComparison.OrdinalIgnoreCase));
		Exec("""
			ATTACH DATABASE ':memory:' AS app;
			CREATE TABLE app.CombinedUserInformationView (user_id INTEGER, user_email TEXT, user_type INTEGER,
				is_active INTEGER, is_lock_out INTEGER, login_attemps INTEGER, user_reference_id INTEGER,
				first_name TEXT, last_name TEXT, DepartmentId INTEGER);
			CREATE TABLE app.TraineeEmployeeView (employee_id INTEGER, first_name TEXT, last_name TEXT,
				position TEXT, department_id INTEGER, department_name TEXT, team_name TEXT, is_active INTEGER);
			CREATE TABLE app.UserAccessTypes (UserAccessTypeId INTEGER PRIMARY KEY, AccessTypeCode TEXT NOT NULL UNIQUE,
				AccessTypeName TEXT NOT NULL, DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE app.Permissions (PermissionId INTEGER PRIMARY KEY, PermissionCode TEXT NOT NULL UNIQUE,
				Description TEXT, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE app.UserAccessTypePermissions (UserAccessTypePermissionId INTEGER PRIMARY KEY,
				UserAccessTypeId INTEGER NOT NULL, PermissionId INTEGER NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, UpdatedBy INTEGER, UpdatedAt TEXT,
				UNIQUE (UserAccessTypeId, PermissionId));
			CREATE TABLE app.UserAccess (UserAccessId INTEGER PRIMARY KEY, UserId INTEGER NOT NULL,
				UserAccessTypeId INTEGER NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, UpdatedBy INTEGER, UpdatedAt TEXT,
				UNIQUE (UserId, UserAccessTypeId));
			CREATE TABLE app.SystemMenus (MenuId INTEGER PRIMARY KEY, ParentMenuId INTEGER, MenuName TEXT NOT NULL,
				MenuPath TEXT NOT NULL, MenuIcon TEXT, IsParent INTEGER NOT NULL DEFAULT 0,
				IsSubParent INTEGER NOT NULL DEFAULT 0, DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE app.UserAccessTypeMenus (UserAccessTypeMenuId INTEGER PRIMARY KEY,
				UserAccessTypeId INTEGER NOT NULL, MenuId INTEGER NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
				UNIQUE (UserAccessTypeId, MenuId));
			CREATE TABLE app.HrAccessEmails (HrAccessEmailId INTEGER PRIMARY KEY, Email TEXT NOT NULL,
				Scope TEXT NOT NULL, IsDeleted INTEGER NOT NULL DEFAULT 0,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, UpdatedBy INTEGER, UpdatedAt TEXT);
			""");

		var clock = Substitute.For<IDateTimeProvider>();
		clock.Now.Returns(Now);

		var services = new ServiceCollection();
		services.AddScoped<TestHttpContextAccessor>();
		services.AddScoped<IHttpContextAccessor>(sp => sp.GetRequiredService<TestHttpContextAccessor>());
		services.AddSingleton(clock);
		services.AddScoped<AuditableEntityInterceptor>();
		services.AddDbContext<CurrentApplicationDbContext>((sp, options) => options
			.UseSqlite(_connection)
			.AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>()));
		services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
		services.AddScoped<PreviewContext>();
		services.AddScoped<ICurrentUser, CurrentUser>();
		services.AddScoped<IEmployeeDirectorySource, EmployeeDirectorySource>();
		services.AddScoped<IEmployeeDirectory, EmployeeDirectory>();
		services.AddScoped<IRecordScope, RecordScope>();
		services.AddScoped<IQueryExecutor, QueryExecutor>();
		services.AddScoped<IDataTableBuilder, DataTableBuilder>();
		services.AddScoped<IUserAccessRepository, UserAccessRepository>();
		services.AddScoped<IUnitOfWork, UnitOfWork>();
		services.AddApplication();
		_provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
	}

	/// <summary>Every log entry written through the container's loggers.</summary>
	public CapturingLoggerProvider Logs { get; } = new();

	/// <summary>The open SQLite connection (main + attached app database), for hosts that bring their own DbContext registration.</summary>
	public SqliteConnection Connection => _connection;

	/// <summary>
	/// One HTTP request signed in as <paramref name="userId"/> (null = no user_id claim), with the
	/// given method and, when <paramref name="preview"/> is not null, an <c>X-CoreTrack-Preview</c>
	/// header carrying it (several values = the header sent several times).
	/// </summary>
	public AsyncServiceScope Request(int? userId, string? method = null, params string[]? preview) =>
		RequestWithClaims(userId, [], method, preview);

	/// <summary>
	/// <see cref="Request"/> with an email claim. <paramref name="claimType"/> defaults to the token's
	/// own name; pass <see cref="ClaimTypes.Email"/> for the name JwtBearer maps it to by default.
	/// </summary>
	public AsyncServiceScope RequestWithEmail(int? userId, string email, string claimType = "email",
		string? method = null, params string[]? preview) =>
		RequestWithClaims(userId, [new Claim(claimType, email)], method, preview);

	private AsyncServiceScope RequestWithClaims(int? userId, Claim[] extraClaims, string? method, string[]? preview)
	{
		var scope = _provider.CreateAsyncScope();
		Claim[] claims = userId is { } id ? [new Claim("user_id", id.ToString()), .. extraClaims] : extraClaims;
		var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) };
		context.Request.Method = method ?? HttpMethods.Get;
		context.Request.Path = "/api/test";
		context.Response.Body = new MemoryStream();
		if (preview is { Length: > 0 }) context.Request.Headers[PreviewContext.HeaderName] = preview;
		context.RequestServices = scope.ServiceProvider;
		scope.ServiceProvider.GetRequiredService<TestHttpContextAccessor>().HttpContext = context;
		return scope;
	}

	public static HttpContext HttpContextOf(AsyncServiceScope scope) =>
		scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext!;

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

	private static int Bit(bool value) => value ? 1 : 0;

	public void Type(int id, string code, int order, bool active = true, string? name = null) =>
		Exec($"INSERT INTO app.UserAccessTypes (UserAccessTypeId, AccessTypeCode, AccessTypeName, DisplayOrder, IsActive) " +
			$"VALUES ({id}, '{code}', '{name ?? code + " name"}', {order}, {Bit(active)})");

	public void Permission(int id, string code, bool active = true) =>
		Exec($"INSERT INTO app.Permissions (PermissionId, PermissionCode, IsActive) VALUES ({id}, '{code}', {Bit(active)})");

	public void GrantPermission(int typeId, int permissionId, bool active = true) =>
		Exec($"INSERT INTO app.UserAccessTypePermissions (UserAccessTypeId, PermissionId, IsActive) " +
			$"VALUES ({typeId}, {permissionId}, {Bit(active)})");

	public void Access(int userId, int typeId, bool active = true) =>
		Exec($"INSERT INTO app.UserAccess (UserId, UserAccessTypeId, IsActive) VALUES ({userId}, {typeId}, {Bit(active)})");

	public void Menu(int id, string name, int? order, int? parentId = null, bool active = true) =>
		Exec($"INSERT INTO app.SystemMenus (MenuId, ParentMenuId, MenuName, MenuPath, DisplayOrder, IsActive) " +
			$"VALUES ({id}, {parentId?.ToString() ?? "NULL"}, '{name}', '/{name.ToLowerInvariant()}', " +
			$"{order?.ToString() ?? "NULL"}, {Bit(active)})");

	public void GrantMenu(int typeId, int menuId, bool active = true) =>
		Exec($"INSERT INTO app.UserAccessTypeMenus (UserAccessTypeId, MenuId, IsActive) VALUES ({typeId}, {menuId}, {Bit(active)})");

	/// <summary>An app.HrAccessEmails row (BR-PEV-011), stored exactly as given.</summary>
	public void HrEmail(string email, bool deleted = false, string scope = "SFR3_PEV") =>
		Exec($"INSERT INTO app.HrAccessEmails (Email, Scope, IsDeleted) VALUES ('{email}', '{scope}', {Bit(deleted)})");

	/// <summary>Sets a login's canonical email (CombinedUserInformationView.user_email), stored exactly as given.</summary>
	public void LoginEmail(int userId, string email) =>
		Exec($"UPDATE app.CombinedUserInformationView SET user_email = '{email}' WHERE user_id = {userId}");

	/// <summary>An active employee login (user_type 1) for an HRIS employee.</summary>
	public void EmployeeLogin(int userId, int employeeId)
	{
		Exec($"INSERT INTO app.TraineeEmployeeView VALUES ({employeeId}, 'F{employeeId}', 'L{employeeId}', 'Agent', 1, 'Dept1', 'Team', 1)");
		Exec($"INSERT INTO app.CombinedUserInformationView VALUES ({userId}, 'u{userId}@x', {LoginUserTypes.Employee}, 1, 0, 0, {employeeId}, 'First{userId}', 'Last{userId}', 1)");
	}

	/// <summary>A client login (user_type 2); its reference id is not an employee id.</summary>
	public void ClientLogin(int userId, int referenceId) =>
		Exec($"INSERT INTO app.CombinedUserInformationView VALUES ({userId}, 'c{userId}@x', {LoginUserTypes.Client}, 1, 0, 0, {referenceId}, 'Client', '{userId}', NULL)");

	public void Dispose()
	{
		_provider.Dispose();
		_connection.Dispose();
	}

	private sealed class TestHttpContextAccessor : IHttpContextAccessor
	{
		public HttpContext? HttpContext { get; set; }
	}
}

public sealed record LogEntry(string Category, LogLevel Level, string Message, Exception? Exception = null);

/// <summary>Records every log entry (rendered message) so tests can assert on level and content.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
	private readonly List<LogEntry> _entries = [];

	public IReadOnlyList<LogEntry> Entries { get { lock (_entries) return [.. _entries]; } }

	public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

	public void Dispose() { }

	private sealed class Logger(CapturingLoggerProvider owner, string category) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter)
		{
			lock (owner._entries) owner._entries.Add(new LogEntry(category, logLevel, formatter(state, exception), exception));
		}
	}
}
