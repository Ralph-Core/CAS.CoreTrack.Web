using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;

namespace CAS.SystemTemplate.Infrastructure.Identity;

/// <summary>
/// Resolves the CurrentApplication connection string at startup. It is stored
/// AES-encrypted in the super application's database_connections table rather than
/// in appsettings, so it must be fetched before the host is built.
/// </summary>
public static class CurrentApplicationConnectionStringResolver
{
	// init-project.mjs rewrites this literal.
	public const string ConnectionName = "System_Template";

	public static string Resolve(string superApplicationConnectionString)
	{
		// Runs before the DI container exists, so dependencies are constructed by hand.
		var options = new DbContextOptionsBuilder<SuperApplicationDbContext>()
			.UseSqlServer(superApplicationConnectionString)
			.Options;

		using var dbContext = new SuperApplicationDbContext(options);

		var encrypted = dbContext.DatabaseConnections
			.Where(x => x.ConnectionName == ConnectionName && x.IsActive)
			.OrderByDescending(x => x.Id)
			.Select(x => x.EncryptedConnectionString)
			.FirstOrDefault()
			?? throw new InvalidOperationException(
				$"No active '{ConnectionName}' entry found in the database_connections table.");

		return new DbManagerCryptoService(dbContext).DecryptIfEncrypted(encrypted);
	}
}
