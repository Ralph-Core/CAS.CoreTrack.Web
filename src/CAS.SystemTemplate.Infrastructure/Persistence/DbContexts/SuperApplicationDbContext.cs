using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

public class SuperApplicationDbContext(DbContextOptions<SuperApplicationDbContext> options)
	: DbContext(options)
{
	public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
	public DbSet<DatabaseConnection> DatabaseConnections => Set<DatabaseConnection>();
	public DbSet<LoginCredential> LoginCredentials => Set<LoginCredential>();
	public DbSet<UserType> UserTypes => Set<UserType>();
	public DbSet<CoreSystem> CoreSystems => Set<CoreSystem>();
	public DbSet<CoreSystemAccess> CoreSystemAccesses => Set<CoreSystemAccess>();
	public DbSet<ClientInformation> ClientInformations => Set<ClientInformation>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.ApplyConfigurationsFromAssembly(
			typeof(SuperApplicationDbContext).Assembly,
			t => t.Namespace!.Contains("Configurations.SuperApplication"));
	}
}
