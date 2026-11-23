using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Dashboard;

/// <summary>
/// The two Home source base classes must translate to SQL, as a module's EF query will run them.
/// SQLite is relational and throws on anything it cannot translate (LINQ-to-objects and the
/// InMemory provider would silently evaluate on the client), and the real
/// <see cref="QueryExecutor"/> runs the query.
/// </summary>
public sealed class DashboardSourcesRelationalTests : IDisposable
{
	private const int Me = 10;
	private static readonly DateTime Now = new(2026, 12, 2, 9, 0, 0);

	private sealed class RecordRow
	{
		public int RecordId { get; set; }
		public int EmployeeId { get; set; }
		public string Status { get; set; } = RecordStatus.Pending;
		public bool EmployeeSigned { get; set; }
		public DateTime CreatedAt { get; set; }
		public DateTime? UpdatedAt { get; set; }
		public bool IsDeleted { get; set; }
	}

	private sealed class HomeDb(DbContextOptions<HomeDb> options) : DbContext(options)
	{
		public DbSet<RecordRow> Records => Set<RecordRow>();

		protected override void OnModelCreating(ModelBuilder b) =>
			b.Entity<RecordRow>(e => { e.ToTable("Records"); e.HasKey(x => x.RecordId); });
	}

	/// <summary>The real executor, keeping the SQL of the last list query.</summary>
	private sealed class RecordingExecutor : IQueryExecutor
	{
		private readonly QueryExecutor _inner = new();
		public string? LastSql { get; private set; }

		public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default)
		{
			LastSql = query.ToQueryString();
			return _inner.ToListAsync(query, ct);
		}

		public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default) => _inner.CountAsync(query, ct);
		public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default) => _inner.FirstOrDefaultAsync(query, ct);
	}

	private sealed class DbAwaitingSource(ICurrentUser user, IQueryExecutor executor, HomeDb db)
		: AwaitingSignatureSource<RecordRow>(user, executor)
	{
		public override string ModuleKey => DashboardModuleKeys.Scorecard;
		protected override IQueryable<RecordRow> Query() => db.Records.AsNoTracking().Where(r => !r.IsDeleted);
		protected override Expression<Func<RecordRow, int>> SubjectEmployeeId => r => r.EmployeeId;
		protected override Expression<Func<RecordRow, bool>> AwaitingEmployeeSignature =>
			r => r.Status == RecordStatus.Pending && !r.EmployeeSigned;
	}

	private sealed class DbRecentSource(IRecordScope scope, IQueryExecutor executor, HomeDb db)
		: RecentActivitySource<RecordRow>(scope, executor)
	{
		public override string ModuleKey => DashboardModuleKeys.Scorecard;
		protected override ScopePolicy Policy => ScopePolicies.EmployeeRecord;
		protected override IQueryable<RecordRow> Query() => db.Records.AsNoTracking().Where(r => !r.IsDeleted);
		protected override Expression<Func<RecordRow, int>> SubjectEmployeeId => r => r.EmployeeId;

		// A computed At (last change, else creation) and a nullable ActorName, as a module is likely to write them.
		protected override Expression<Func<RecordRow, RecentActivityRow>> Project => r => new RecentActivityRow
		{
			RecordId = r.RecordId, SubjectName = "Employee", Action = "updated",
			ActorName = r.UpdatedAt != null ? "Supervisor" : null, At = r.UpdatedAt ?? r.CreatedAt
		};
	}

	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly HomeDb _db;

	public DashboardSourcesRelationalTests()
	{
		_connection.Open();
		_db = new HomeDb(new DbContextOptionsBuilder<HomeDb>().UseSqlite(_connection).Options);
		_db.Database.EnsureCreated();
	}

	public void Dispose()
	{
		_db.Dispose();
		_connection.Dispose();
	}

	private static ICurrentUser User(int? employeeId)
	{
		var user = Substitute.For<ICurrentUser>();
		user.GetEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(new ValueTask<int?>(employeeId));
		return user;
	}

	/// <summary>A translatable scope filter (subject IN visible), as <c>RecordScope</c> builds one.</summary>
	private static IRecordScope ScopeOf(params int[] visible)
	{
		var scope = Substitute.For<IRecordScope>();
		scope.ApplyAsync(Arg.Any<IQueryable<RecordRow>>(), Arg.Any<ScopePolicy>(),
				Arg.Any<Expression<Func<RecordRow, int>>>(), Arg.Any<CancellationToken>())
			.Returns(c => Task.FromResult(c.Arg<IQueryable<RecordRow>>().Where(r => visible.Contains(r.EmployeeId))));
		return scope;
	}

	[Fact]
	public async Task BR_ACC_007_count_translates_to_sql()
	{
		_db.Records.AddRange(
			new RecordRow { RecordId = 1, EmployeeId = Me, CreatedAt = Now },
			new RecordRow { RecordId = 2, EmployeeId = Me, EmployeeSigned = true, CreatedAt = Now },
			new RecordRow { RecordId = 3, EmployeeId = Me, Status = RecordStatus.Completed, EmployeeSigned = true, CreatedAt = Now },
			new RecordRow { RecordId = 4, EmployeeId = 77, CreatedAt = Now },
			new RecordRow { RecordId = 5, EmployeeId = Me, IsDeleted = true, CreatedAt = Now });
		await _db.SaveChangesAsync();

		var count = await new DbAwaitingSource(User(Me), new RecordingExecutor(), _db).CountAsync();

		Assert.Equal(1, count);
	}

	[Fact]
	public async Task BR_ACC_008_scope_then_order_on_projected_at_translates_to_sql()
	{
		const int visible = 20, hidden = 99;
		// 12 rows; the newest by the PROJECTED At (UpdatedAt ?? CreatedAt) are the hidden ones.
		// Row 12 was created first but updated last among the visible rows, so it must lead.
		for (var i = 1; i <= 12; i++)
			_db.Records.Add(new RecordRow
			{
				RecordId = i,
				EmployeeId = i <= 3 ? hidden : visible,
				CreatedAt = Now.AddMinutes(-i),
				UpdatedAt = i == 12 ? Now.AddMinutes(-3.5) : null
			});
		await _db.SaveChangesAsync();
		var executor = new RecordingExecutor();

		var rows = await new DbRecentSource(ScopeOf(visible), executor, _db).GetRecentAsync(HomeService.RecentLimit);

		Assert.Equal([12, 4, 5, 6, 7, 8, 9, 10], rows.Select(r => r.RecordId));
		Assert.Equal(Now.AddMinutes(-3.5), rows[0].At);
		// The nullable ActorName projects in SQL: set for the updated row, null for the rest.
		Assert.Equal("Supervisor", rows[0].ActorName);
		Assert.All(rows.Skip(1), r => Assert.Null(r.ActorName));
		// Ordered and limited by the database, not on the client.
		Assert.Contains("ORDER BY", executor.LastSql);
		Assert.Contains("LIMIT", executor.LastSql);
	}

	[Fact]
	public async Task BR_ACC_008_equal_at_rows_order_by_record_id_descending_in_sql()
	{
		const int visible = 20, hidden = 99;
		// Ten visible rows share one At (inserted out of order) and one older row trails them; a
		// hidden row at the same At must still take no slot. Ties break on RecordId, newest id first.
		foreach (var id in new[] { 3, 9, 1, 7, 5, 10, 2, 8, 4, 6 })
			_db.Records.Add(new RecordRow { RecordId = id, EmployeeId = visible, CreatedAt = Now });
		_db.Records.Add(new RecordRow { RecordId = 11, EmployeeId = visible, CreatedAt = Now.AddMinutes(-1) });
		_db.Records.Add(new RecordRow { RecordId = 12, EmployeeId = hidden, CreatedAt = Now });
		await _db.SaveChangesAsync();
		var executor = new RecordingExecutor();
		var source = new DbRecentSource(ScopeOf(visible), executor, _db);

		var first = await source.GetRecentAsync(HomeService.RecentLimit);
		var second = await source.GetRecentAsync(HomeService.RecentLimit);

		Assert.Equal([10, 9, 8, 7, 6, 5, 4, 3], first.Select(r => r.RecordId));
		Assert.Equal(first.Select(r => r.RecordId), second.Select(r => r.RecordId));
		// The tie-breaker is in the SQL ORDER BY, applied before LIMIT.
		var sql = Assert.IsType<string>(executor.LastSql);
		var orderBy = sql[sql.IndexOf("ORDER BY", StringComparison.Ordinal)..];
		Assert.Contains("\"RecordId\" DESC", orderBy);
		Assert.Contains("LIMIT", orderBy);
	}
}
