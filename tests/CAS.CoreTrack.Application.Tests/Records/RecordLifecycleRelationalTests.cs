using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Domain.Common;
using CAS.CoreTrack.Infrastructure.Persistence.Interceptors;
using CAS.CoreTrack.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Records;

/// <summary>
/// The signature lifecycle on a real relational store (SQLite) with a small signed test entity, the
/// production <see cref="GenericRepository{T}"/> and the audit interceptor. Each <see cref="Request"/>
/// is one DI scope (one HTTP request), so the record is reloaded from the database every time: this is
/// what proves a module can get the record WITH its signatures (GetTrackedAsync + Include).
/// </summary>
public sealed class RecordLifecycleRelationalTests : IDisposable
{
	private static readonly DateTime Now = new(2026, 11, 20, 9, 30, 0);
	private const string Png = Records.TestPngs.DataUrl;
	private static readonly SignatureRoles Roles = new("Employee", "Supervisor");
	private static readonly RecordRef Ref = new("TestRecord", 1);

	private const int SubjectEmployee = 10;
	private const int SupervisorEmployee = 20;

	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly ServiceProvider _provider;

	public RecordLifecycleRelationalTests()
	{
		_connection.Open();

		var clock = Substitute.For<IDateTimeProvider>();
		clock.Now.Returns(Now);

		var services = new ServiceCollection();
		services.AddSingleton(clock);
		services.AddScoped<Signer>();
		services.AddScoped(sp =>
		{
			var user = Substitute.For<ICurrentUser>();
			user.UserId.Returns(sp.GetRequiredService<Signer>().UserId);
			// The audit interceptor stamps the signer's EmployeeId (ADR 0010).
			user.GetEmployeeIdAsync(Arg.Any<CancellationToken>())
				.Returns(_ => ValueTask.FromResult<int?>(sp.GetRequiredService<Signer>().EmployeeId));
			return user;
		});
		services.AddScoped(sp =>
		{
			var directory = Substitute.For<IEmployeeDirectory>();
			directory.CurrentEmployeeIdAsync(Arg.Any<CancellationToken>())
				.Returns(_ => sp.GetRequiredService<Signer>().EmployeeId);
				directory.IsRosteredAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true); // BR-ACC-010
			return directory;
		});
		// Scope is not under test here (RecordScope has its own suites): everyone may sign.
		services.AddSingleton(Substitute.For<IRecordScope>());
		services.AddScoped<AuditableEntityInterceptor>();
		services.AddDbContext<SignedDb>((sp, options) => options
			.UseSqlite(_connection)
			.AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>()));
		services.AddScoped<IGenericRepository<TestRecord>>(sp => new GenericRepository<TestRecord>(sp.GetRequiredService<SignedDb>()));
		services.AddScoped<IRecordLifecycle, RecordLifecycle>();
		_provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

		using var scope = _provider.CreateScope();
		scope.ServiceProvider.GetRequiredService<SignedDb>().Database.EnsureCreated();
	}

	public void Dispose()
	{
		_provider.Dispose();
		_connection.Dispose();
	}

	private AsyncServiceScope Request(int userId, int employeeId)
	{
		var scope = _provider.CreateAsyncScope();
		var signer = scope.ServiceProvider.GetRequiredService<Signer>();
		signer.UserId = userId;
		signer.EmployeeId = employeeId;
		return scope;
	}

	private long Scalar(string sql)
	{
		using var cmd = _connection.CreateCommand();
		cmd.CommandText = sql;
		return Convert.ToInt64(cmd.ExecuteScalar());
	}

	private void Exec(string sql)
	{
		using var cmd = _connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.ExecuteNonQuery();
	}

	private async Task<int> SeedRecordAsync()
	{
		await using var request = Request(userId: 200, employeeId: SupervisorEmployee);
		var record = new TestRecord { SubjectEmployeeId = SubjectEmployee, Status = RecordStatus.Pending };
		await request.ServiceProvider.GetRequiredService<IGenericRepository<TestRecord>>().AddAsync(record);
		await request.ServiceProvider.GetRequiredService<SignedDb>().SaveChangesAsync();
		return record.TestRecordId;
	}

	/// <summary>What a module does in one request: load tracked with signatures, sign, complete, save once.</summary>
	private async Task<bool> SignAsync(int recordId, int userId, int employeeId, string role, CompletionRule rule)
	{
		await using var request = Request(userId, employeeId);
		var services = request.ServiceProvider;
		var record = await services.GetRequiredService<IGenericRepository<TestRecord>>()
			.GetTrackedAsync(r => r.TestRecordId == recordId, default, r => r.Signatures);

		var lifecycle = services.GetRequiredService<IRecordLifecycle>();
		await lifecycle.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, record, role, Roles, Png);
		var completed = lifecycle.Complete(record!, rule);
		await services.GetRequiredService<SignedDb>().SaveChangesAsync();
		return completed;
	}

	[Fact]
	public async Task BR_SIG_006_SecondSignatureOfTheSameRole_InALaterRequest_Is409()
	{
		var id = await SeedRecordAsync();
		await SignAsync(id, 200, SupervisorEmployee, "Supervisor", CompletionRule.EmployeeOnly("Employee"));

		await Assert.ThrowsAsync<ConflictException>(() =>
			SignAsync(id, 201, 21, "Supervisor", CompletionRule.EmployeeOnly("Employee")));

		Assert.Equal(1, Scalar($"SELECT COUNT(*) FROM TestSignatures WHERE TestRecordId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_006_MigratedLowercaseRow_BlocksTheSameRoleAfterAReload()
	{
		var id = await SeedRecordAsync();
		Exec($"INSERT INTO TestSignatures (TestRecordId, Role, EmployeeId, SignatureImage, SignedAt, IsDeleted) " +
			$"VALUES ({id}, 'employee', {SubjectEmployee}, '{Png}', '2020-01-01 00:00:00', 0)");

		await Assert.ThrowsAsync<ConflictException>(() =>
			SignAsync(id, 100, SubjectEmployee, "Employee", CompletionRule.EmployeeOnly("Employee")));
	}

	[Fact]
	public async Task BR_SIG_005_AllOf_CompletesAcrossTwoSeparateLoads()
	{
		var id = await SeedRecordAsync();
		var rule = CompletionRule.AllOf("Supervisor", "Employee");

		Assert.False(await SignAsync(id, 200, SupervisorEmployee, "Supervisor", rule));
		Assert.Equal(RecordStatus.Pending, (await ReloadAsync(id)).Status);

		Assert.True(await SignAsync(id, 100, SubjectEmployee, "Employee", rule));

		var stored = await ReloadAsync(id);
		Assert.Equal(RecordStatus.Completed, stored.Status);
		Assert.Equal(["Employee", "Supervisor"], stored.Signatures.Select(s => s.Role).Order());
		Assert.All(stored.Signatures, s => Assert.Equal(Now, s.SignedAt));
		Assert.Equal([SubjectEmployee, SupervisorEmployee], stored.Signatures.Select(s => s.EmployeeId).Order());
	}

	[Fact]
	public async Task BR_SIG_001_CompletedRecord_ReloadedInALaterRequest_RefusesASignature()
	{
		var id = await SeedRecordAsync();
		Assert.True(await SignAsync(id, 100, SubjectEmployee, "Employee", CompletionRule.EmployeeOnly("Employee")));

		await Assert.ThrowsAsync<ConflictException>(() =>
			SignAsync(id, 200, SupervisorEmployee, "Supervisor", CompletionRule.EmployeeOnly("Employee")));
	}

	[Fact]
	public async Task GetTracked_ReturnsNull_ForAMissingRow()
	{
		await using var request = Request(200, SupervisorEmployee);
		var repo = request.ServiceProvider.GetRequiredService<IGenericRepository<TestRecord>>();

		Assert.Null(await repo.GetTrackedAsync(r => r.TestRecordId == 999, default, r => r.Signatures));
	}

	private async Task<TestRecord> ReloadAsync(int id)
	{
		await using var request = Request(200, SupervisorEmployee);
		return (await request.ServiceProvider.GetRequiredService<IGenericRepository<TestRecord>>()
			.GetTrackedAsync(r => r.TestRecordId == id, default, r => r.Signatures))!;
	}

	// ---- The test entity: the shape a record module maps (ISignedRecord + ISignature) -------------

	private sealed class Signer
	{
		public int UserId { get; set; }
		public int EmployeeId { get; set; }
	}

	public sealed class TestRecord : ISignedRecord<TestSignature>, IAuditableRecord
	{
		public int TestRecordId { get; set; }
		public int SubjectEmployeeId { get; set; }
		public int? DepartmentId { get; set; }
		public string Status { get; set; } = RecordStatus.Pending;
		public ICollection<TestSignature> Signatures { get; set; } = new List<TestSignature>();
		public bool IsSignedByEmployee =>
			Signatures.Any(s => !s.IsDeleted && string.Equals(s.Role, Roles.EmployeeRole, StringComparison.OrdinalIgnoreCase));

		public DateTime CreatedAt { get; set; }
		public int? CreatedBy { get; set; }
		public DateTime? UpdatedAt { get; set; }
		public int? UpdatedBy { get; set; }
	}

	public sealed class TestSignature : ISignature
	{
		public int TestSignatureId { get; set; }
		public int TestRecordId { get; set; }
		public string Role { get; set; } = "";
		public int EmployeeId { get; set; }
		public string SignatureImage { get; set; } = "";
		public DateTime SignedAt { get; set; }
		public bool IsDeleted { get; set; }
	}

	private sealed class SignedDb(DbContextOptions<SignedDb> options) : DbContext(options)
	{
		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			modelBuilder.Entity<TestRecord>(b =>
			{
				b.ToTable("TestRecords");
				b.HasKey(r => r.TestRecordId);
				b.Ignore(r => r.IsSignedByEmployee);
				b.HasMany(r => r.Signatures).WithOne().HasForeignKey(s => s.TestRecordId);
			});
			modelBuilder.Entity<TestSignature>(b =>
			{
				b.ToTable("TestSignatures");
				b.HasKey(s => s.TestSignatureId);
			});
		}
	}
}
