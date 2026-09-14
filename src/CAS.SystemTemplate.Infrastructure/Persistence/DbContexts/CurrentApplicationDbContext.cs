using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Views;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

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

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.ApplyConfigurationsFromAssembly(
			typeof(CurrentApplicationDbContext).Assembly,
			t => t.Namespace!.Contains("Configurations.CurrentApplication"));
	}
}
