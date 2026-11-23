using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;

namespace CAS.CoreTrack.Infrastructure.Persistence.DbContexts;

public class CurrentApplicationDbContext(DbContextOptions<CurrentApplicationDbContext> options)
	: DbContext(options)
{
	// Logins (super application + HRIS), app.CombinedUserInformationView. The template's
	// system_settings / audit_logs tables are not deployed in [cas.coretrack] and are not mapped;
	// a SystemSettings table comes with the System Settings phase, under CoreTrack's naming.
	public DbSet<VwCombinedUserInformation> VwCombinedUserInformations => Set<VwCombinedUserInformation>();

	// CoreTrack app schema (deployed: references/database/Current/app_tables.sql). Access control and menus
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

	// Read-only HRIS views as deployed on the dev server (references/database/Current/app_views.sql).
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
