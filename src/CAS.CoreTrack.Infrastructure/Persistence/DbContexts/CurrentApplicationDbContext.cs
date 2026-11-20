using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Infrastructure.Persistence.DbContexts;

public class CurrentApplicationDbContext(DbContextOptions<CurrentApplicationDbContext> options)
	: DbContext(options)
{
	// Template sample module (removed in Task 12) and template tables.
	public DbSet<Category> Categories => Set<Category>();
	public DbSet<Item> Items => Set<Item>();
	public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
	public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
	public DbSet<VwCombinedUserInformation> VwCombinedUserInformations => Set<VwCombinedUserInformation>();

	// CoreTrack app schema (references/database/Sql/App_Schema.sql). Access control and menus
	// live here, not in the template's dbo tables (ADR 0005).
	public DbSet<UserAccessType> UserAccessTypes => Set<UserAccessType>();
	public DbSet<Permission> Permissions => Set<Permission>();
	public DbSet<UserAccessTypePermission> UserAccessTypePermissions => Set<UserAccessTypePermission>();
	public DbSet<UserAccess> UserAccesses => Set<UserAccess>();
	public DbSet<SystemMenu> SystemMenus => Set<SystemMenu>();
	public DbSet<UserAccessTypeMenu> UserAccessTypeMenus => Set<UserAccessTypeMenu>();
	public DbSet<EmployeeSavedSignature> EmployeeSavedSignatures => Set<EmployeeSavedSignature>();
	public DbSet<RosterTeam> RosterTeams => Set<RosterTeam>();
	public DbSet<EmployeeRoster> EmployeeRosters => Set<EmployeeRoster>();

	// Read-only HRIS views in the app schema (references/database/Sql/App_Views.sql).
	public DbSet<VwEvrTraineeEmployee> VwEvrTraineeEmployees => Set<VwEvrTraineeEmployee>();
	public DbSet<VwEvrShiftAttendanceLog> VwEvrShiftAttendanceLogs => Set<VwEvrShiftAttendanceLog>();
	public DbSet<VwOperationEmployee> VwOperationEmployees => Set<VwOperationEmployee>();
	public DbSet<VwStaffing> VwStaffings => Set<VwStaffing>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.ApplyConfigurationsFromAssembly(
			typeof(CurrentApplicationDbContext).Assembly,
			t => t.Namespace!.Contains("Configurations.CurrentApplication"));
	}
}
