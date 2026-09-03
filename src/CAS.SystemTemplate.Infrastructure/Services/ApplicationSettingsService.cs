using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Infrastructure.Identity;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

namespace CAS.SystemTemplate.Infrastructure.Services;

public sealed class ApplicationSettingsService(
	SuperApplicationDbContext db,
	DbManagerCryptoService crypto) : IApplicationSettingsService
{
	public string? GetValue(string name)
	{
		var value = db.ApplicationSettings
			.Where(x => x.Name == name && x.IsActive)
			.Select(x => x.Value)
			.FirstOrDefault();

		return value is null ? null : crypto.DecryptIfEncrypted(value);
	}

	public string GetRequiredValue(string name) =>
		GetValue(name)
		?? throw new InvalidOperationException(
			$"'{name}' is not configured in the application_settings table.");
}
