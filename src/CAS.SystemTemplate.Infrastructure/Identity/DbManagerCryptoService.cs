using System.Security.Cryptography;
using System.Text;
using CAS.SystemTemplate.Infrastructure.Persistence.DbContexts;

namespace CAS.SystemTemplate.Infrastructure.Identity;

public sealed class DbManagerCryptoService(SuperApplicationDbContext dbContext)
{
	private const string Prefix = "ENC:";
	private const string KeySettingName = "DbManagerEncryptionKey";

	// Lazy so resolving the service does not hit the database until a crypto
	// operation actually needs the key.
	private readonly Lazy<byte[]> _key = new(() => LoadKey(dbContext));

	public string Encrypt(string plaintext)
	{
		using var aes = Aes.Create();
		aes.Key = _key.Value;
		aes.GenerateIV();

		using var encryptor = aes.CreateEncryptor();
		var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
		var ciphertextBytes = encryptor.TransformFinalBlock(plaintextBytes, 0, plaintextBytes.Length);

		var combined = new byte[16 + ciphertextBytes.Length];
		Buffer.BlockCopy(aes.IV, 0, combined, 0, 16);
		Buffer.BlockCopy(ciphertextBytes, 0, combined, 16, ciphertextBytes.Length);

		return Prefix + Convert.ToBase64String(combined);
	}

	public string Decrypt(string ciphertext)
	{
		if (!ciphertext.StartsWith(Prefix, StringComparison.Ordinal))
			throw new ArgumentException("Value is not an encrypted string.");

		var combined = Convert.FromBase64String(ciphertext[Prefix.Length..]);
		if (combined.Length < 17)
			throw new ArgumentException("Encrypted value is too short to be valid.");

		using var aes = Aes.Create();
		aes.Key = _key.Value;
		aes.IV = combined[..16];

		using var decryptor = aes.CreateDecryptor();
		var decrypted = decryptor.TransformFinalBlock(combined, 16, combined.Length - 16);
		return Encoding.UTF8.GetString(decrypted);
	}

	public string DecryptIfEncrypted(string value)
	{
		if (value.StartsWith(Prefix, StringComparison.Ordinal))
			value = Decrypt(value);

		// Tolerate values seeded with surrounding quotes; SqlClient rejects them as malformed.
		return value.Trim('"');
	}

	private static byte[] LoadKey(SuperApplicationDbContext dbContext)
	{
		var keyBase64 = dbContext.ApplicationSettings
			.Where(x => x.Name == KeySettingName && x.IsActive)
			// Deterministic: two active key rows must not resolve by luck of the query plan.
			.OrderByDescending(x => x.Id)
			.Select(x => x.Value)
			.FirstOrDefault()
			?? throw new InvalidOperationException(
				$"{KeySettingName} is not configured in the application_settings table.");

		var key = Convert.FromBase64String(keyBase64);
		if (key.Length != 32)
			throw new InvalidOperationException($"{KeySettingName} must decode to exactly 32 bytes.");

		return key;
	}
}
