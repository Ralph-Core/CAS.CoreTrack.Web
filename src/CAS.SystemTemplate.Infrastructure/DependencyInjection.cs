using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Infrastructure.Identity;
using CAS.SystemTemplate.Infrastructure.Persistence;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using CAS.SystemTemplate.Infrastructure.Persistence.Interceptors;
using CAS.SystemTemplate.Infrastructure.Persistence.Repositories;
using CAS.SystemTemplate.Infrastructure.Persistence.UnitOfWork;
using CAS.SystemTemplate.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CAS.SystemTemplate.Infrastructure;

public static class DependencyInjection
{
	public static IServiceCollection AddInfrastructure(
		this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
	{
		// The only secret in configuration. Everything else is resolved from the
		// super application database at runtime.
		// Empty string, not just null: both appsettings files ship the key present and
		// blank, so a null check alone would let "" reach UseSqlServer, which reports
		// an opaque argument error instead of the message written for this moment.
		var superConnectionString = configuration.GetConnectionString("DefaultConnection");
		if (string.IsNullOrWhiteSpace(superConnectionString))
			throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

		services.AddHttpContextAccessor();

		services.AddDbContext<SuperApplicationDbContext>(options =>
			options.UseSqlServer(superConnectionString));

		// In Development an explicit ConnectionStrings:System_Template wins, so a
		// developer can point at a local database without a seeded
		// database_connections row. Outside Development this returns null and the
		// encrypted lookup below is the only path.
		var currentConnectionString =
			CurrentApplicationConnectionStringResolver.ResolveDevelopmentOverride(
				configuration, environment.EnvironmentName)
			?? CurrentApplicationConnectionStringResolver.Resolve(superConnectionString);

		services.AddScoped<AuditableEntityInterceptor>();

		services.AddDbContext<CurrentApplicationDbContext>((provider, options) =>
			options
				.UseSqlServer(currentConnectionString, sql => sql.EnableRetryOnFailure())
				.AddInterceptors(provider.GetRequiredService<AuditableEntityInterceptor>()));

		services.AddScoped<ICurrentUser, CurrentUser>();
		services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

		services.AddScoped<DbManagerCryptoService>();
		services.AddScoped<IApplicationSettingsService, ApplicationSettingsService>();

		services.AddScoped<IQueryExecutor, QueryExecutor>();
		services.AddScoped<IDataTableBuilder, DataTableBuilder>();
		services.AddScoped<IUserAccessRepository, UserAccessRepository>();
		services.AddScoped<IUnitOfWork, UnitOfWork>();

		return services;
	}
}
