using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

/// <summary>
/// Design-time only. `dotnet ef` cannot use the app's own startup path: that path
/// resolves the CurrentApplication connection string from the super application's
/// database_connections table before the host is built, so every design-time command
/// would need a reachable super application database and a decryptable key row just to
/// scaffold a migration. This factory sidesteps that by reading a plain connection
/// string from an environment variable, which keeps runtime startup exactly as strict
/// as it is — there is still no fallback connection string in the running app.
/// </summary>
/// <remarks>
/// Two DbContexts live in this assembly, so design-time commands must also name the
/// context:
/// <code>
/// $env:CAS_DESIGN_TIME_CONNECTION = "Server=...;Database=...;TrustServerCertificate=True"
/// dotnet ef migrations add &lt;Name&gt; `
///   --project src/CAS.SystemTemplate.Infrastructure `
///   --startup-project src/CAS.SystemTemplate.Infrastructure `
///   --context CurrentApplicationDbContext
/// </code>
/// Migrations are for local development only; the seed scripts in <c>db/seed/</c> remain
/// the source of truth for the deployed schema.
/// </remarks>
public sealed class CurrentApplicationDbContextFactory
	: IDesignTimeDbContextFactory<CurrentApplicationDbContext>
{
	public const string ConnectionEnvironmentVariable = "CAS_DESIGN_TIME_CONNECTION";

	public CurrentApplicationDbContext CreateDbContext(string[] args)
	{
		var connectionString = Environment.GetEnvironmentVariable(ConnectionEnvironmentVariable);

		if (string.IsNullOrWhiteSpace(connectionString))
			throw new InvalidOperationException(
				$"The {ConnectionEnvironmentVariable} environment variable is not set. " +
				"Design-time EF Core tooling needs a direct connection string for the " +
				"client application database, because the running app resolves its own " +
				"connection string from the super application database and that resolver " +
				"is deliberately unavailable here. Set it, for example: " +
				$"$env:{ConnectionEnvironmentVariable} = " +
				"\"Server=...;Database=...;TrustServerCertificate=True\"");

		var options = new DbContextOptionsBuilder<CurrentApplicationDbContext>()
			.UseSqlServer(connectionString)
			.Options;

		return new CurrentApplicationDbContext(options);
	}
}
