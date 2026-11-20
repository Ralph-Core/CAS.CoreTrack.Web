using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using App = CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

namespace CAS.CoreTrack.Infrastructure.Persistence.DbContexts;

public class CurrentApplicationDbContext(DbContextOptions<CurrentApplicationDbContext> options)
	: DbContext(options)
{
	public DbSet<Category> Categories => Set<Category>();
	public DbSet<Item> Items => Set<Item>();
	public DbSet<UserAccess> UserAccesses => Set<UserAccess>();
	public DbSet<UserAccessType> UserAccessTypes => Set<UserAccessType>();
	public DbSet<Permission> Permissions => Set<Permission>();
	public DbSet<UserAccessTypePermission> UserAccessTypePermissions => Set<UserAccessTypePermission>();
	public DbSet<SystemMenu> SystemMenus => Set<SystemMenu>();
	public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
	public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
	public DbSet<VwCombinedUserInformation> VwCombinedUserInformations => Set<VwCombinedUserInformation>();

	// CoreTrack app schema (references/database/Sql/App_Schema.sql). The "App" prefix keeps these
	// apart from the template's dbo sets above until Task 4 moves their consumers and deletes the
	// dbo ones; then these are renamed to the plain names.
	public DbSet<App.UserAccessType> AppUserAccessTypes => Set<App.UserAccessType>();
	public DbSet<App.Permission> AppPermissions => Set<App.Permission>();
	public DbSet<App.UserAccessTypePermission> AppUserAccessTypePermissions => Set<App.UserAccessTypePermission>();
	public DbSet<App.UserAccess> AppUserAccesses => Set<App.UserAccess>();
	public DbSet<App.SystemMenu> AppSystemMenus => Set<App.SystemMenu>();
	public DbSet<App.UserAccessTypeMenu> AppUserAccessTypeMenus => Set<App.UserAccessTypeMenu>();
	public DbSet<App.EmployeeSavedSignature> AppEmployeeSavedSignatures => Set<App.EmployeeSavedSignature>();
	public DbSet<App.RosterTeam> AppRosterTeams => Set<App.RosterTeam>();
	public DbSet<App.EmployeeRoster> AppEmployeeRosters => Set<App.EmployeeRoster>();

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
