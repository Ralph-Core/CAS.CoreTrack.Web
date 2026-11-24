namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// The <c>Email</c> configuration section. Committed settings leave every key empty; each environment fills
/// them (credentials never go in a committed file). Keys not listed here (AppUrl, Graph) are read elsewhere.
/// </summary>
public sealed class EmailOptions
{
	public const string SectionName = "Email";

	/// <summary>The sender address. Empty means email is not configured and sends are skipped (D9).</summary>
	public string? From { get; set; }

	public SmtpOptions Smtp { get; set; } = new();
}

public sealed class SmtpOptions
{
	/// <summary>Empty means email is not configured and sends are skipped (D9).</summary>
	public string? Host { get; set; }

	/// <summary>Null (the committed empty value) means the default, 587.</summary>
	public int? Port { get; set; }

	/// <summary>Upgrade with STARTTLS. Null (the committed empty value) means true. When false, port 465 uses implicit TLS and anything else is plain.</summary>
	public bool? UseStartTls { get; set; }

	public string? Username { get; set; }
	public string? Password { get; set; }
}
