using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Application.Tests.Persistence;

/// <summary>
/// ISS-001: app.DepartmentsView (active HRIS departments) is mapped read-only as VwDepartment. The view is a
/// plain table here, with the columns of references/database/Current/app_views.sql.
/// </summary>
public sealed class DepartmentsViewMappingTests : IDisposable
{
	private readonly SqliteConnection _connection = new("DataSource=:memory:");
	private readonly CurrentApplicationDbContext _db;

	public DepartmentsViewMappingTests()
	{
		_connection.Open();
		using (var cmd = _connection.CreateCommand())
		{
			cmd.CommandText = """
				ATTACH DATABASE ':memory:' AS app;
				CREATE TABLE app.DepartmentsView (id INTEGER, Name TEXT, alias TEXT, DepartmentStatusId INTEGER,
					DepartmentGroupId INTEGER, CoreServiceId INTEGER);
				INSERT INTO app.DepartmentsView VALUES (19, 'Sfr3Dept', 'SFR', 1, 2, 3);
				""";
			cmd.ExecuteNonQuery();
		}

		_db = new CurrentApplicationDbContext(
			new DbContextOptionsBuilder<CurrentApplicationDbContext>().UseSqlite(_connection).Options);
	}

	public void Dispose()
	{
		_db.Dispose();
		_connection.Dispose();
	}

	[Fact]
	public void DepartmentsView_maps_id_and_name()
	{
		var department = _db.VwDepartments.Single();

		Assert.Equal(19, department.Id);
		Assert.Equal("Sfr3Dept", department.Name);
		Assert.Equal("SFR", department.Alias);
		Assert.Equal(1, department.DepartmentStatusId);
		Assert.Equal(2, department.DepartmentGroupId);
		Assert.Equal(3, department.CoreServiceId);
	}
}
