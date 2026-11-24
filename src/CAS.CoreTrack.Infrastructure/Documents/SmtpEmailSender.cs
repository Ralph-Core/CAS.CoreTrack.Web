using CAS.CoreTrack.Application.Common.Documents;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// <see cref="IEmailSender"/> over SMTP with MailKit (Plan 02 Task 4b). When <c>Email:From</c> or
/// <c>Email:Smtp:Host</c> is empty the send is logged and skipped without an exception (D9). Anything else
/// that goes wrong (bad header, bad address, unreachable or refusing server) throws, so the explicit
/// "email this scorecard" action reports it and a best-effort caller can log it.
/// </summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
	private const int DefaultPort = 587;

	public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
	{
		var settings = options.Value;
		if (string.IsNullOrWhiteSpace(settings.From) || string.IsNullOrWhiteSpace(settings.Smtp.Host))
		{
			// D9: email is optional until an environment configures it. Never log the body or attachments.
			logger.LogWarning(
				"Email is not configured (Email:From or Email:Smtp:Host is empty); skipping a message to {RecipientCount} recipient(s).",
				message.To.Count);
			return;
		}

		// Validates everything first: nothing is sent, and no connection is opened, for an unsafe message.
		var mime = BuildMessage(message);

		var smtp = settings.Smtp;
		var port = smtp.Port ?? DefaultPort;
		var security = ConnectionSecurity(smtp);

		using var client = new SmtpClient();
		try
		{
			await client.ConnectAsync(smtp.Host, port, security, ct);
			if (!string.IsNullOrEmpty(smtp.Username))
				await client.AuthenticateAsync(smtp.Username, smtp.Password ?? string.Empty, ct);
			await client.SendAsync(mime, ct);
			await client.DisconnectAsync(true, ct);
		}
		catch (SmtpCommandException ex)
		{
			// SEC L6: the server's reply text can echo addresses; callers get the status code to log instead.
			throw new EmailDeliveryException((int)ex.StatusCode, ex);
		}

		logger.LogInformation("Email sent to {RecipientCount} recipient(s).", message.To.Count);
	}

	/// <summary>The TLS mode for the configured server; throws, before any connection, for an unsafe one.</summary>
	internal static SecureSocketOptions ConnectionSecurity(SmtpOptions smtp)
	{
		var port = smtp.Port ?? DefaultPort;
		var security = (smtp.UseStartTls ?? true)
			? SecureSocketOptions.StartTls
			: port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.None;

		// Never send credentials in clear text: with no TLS, authentication is only allowed to this machine.
		if (security == SecureSocketOptions.None && !string.IsNullOrEmpty(smtp.Username) && !IsLoopback(smtp.Host!))
			throw new InvalidOperationException(
				"Email:Smtp has a Username but no TLS (UseStartTls is false and the port is not 465); refusing to send credentials in clear text.");

		// SEC L3: no TLS to another machine exposes every message (names, scores, the signed PDF) on the wire;
		// it must be chosen explicitly.
		if (security == SecureSocketOptions.None && smtp.AllowPlaintext != true && !IsLoopback(smtp.Host!))
			throw new InvalidOperationException(
				"Email:Smtp has no TLS (UseStartTls is false and the port is not 465) to a remote host; refusing to send " +
				"in plain text unless Email:Smtp:AllowPlaintext is true.");

		return security;
	}

	/// <summary>
	/// Builds the MIME message, rejecting what could inject a header: CR or LF in the subject or in any
	/// address or display name, and any address MailKit's parser does not accept. A bad recipient fails the
	/// whole message; it is never dropped silently.
	/// </summary>
	public MimeMessage BuildMessage(EmailMessage message)
	{
		var from = options.Value.From!.Trim();
		if (HasLineBreak(from) || !MailboxAddress.TryParse(Strict, from, out var sender))
			throw new InvalidOperationException("Email:From is not a valid email address.");

		if (message.Subject is null || HasLineBreak(message.Subject))
			throw new ArgumentException("The email subject must be a single line.", nameof(message));

		if (message.To is null || message.To.Count == 0)
			throw new ArgumentException("An email needs at least one recipient.", nameof(message));

		var mime = new MimeMessage();
		mime.From.Add(sender);
		foreach (var address in message.To)
			mime.To.Add(ParseRecipient(address, "To"));
		foreach (var address in message.Cc ?? [])
			mime.Cc.Add(ParseRecipient(address, "Cc"));
		mime.Subject = message.Subject;

		var body = new BodyBuilder { HtmlBody = message.HtmlBody };
		foreach (var attachment in message.Attachments ?? [])
		{
			if (HasLineBreak(attachment.FileName) || !ContentType.TryParse(attachment.ContentType, out var type))
				throw new ArgumentException("An email attachment has an invalid file name or content type.", nameof(message));
			body.Attachments.Add(attachment.FileName, attachment.Content, type);
		}

		mime.Body = body.ToMessageBody();
		return mime;
	}

	private static MailboxAddress ParseRecipient(string? address, string field)
	{
		if (string.IsNullOrWhiteSpace(address) || HasLineBreak(address) || !MailboxAddress.TryParse(Strict, address.Trim(), out var mailbox))
			throw new ArgumentException($"A {field} recipient is not a valid email address.", "message");
		return mailbox;
	}

	// A bare "name" with no @domain would be accepted by default and relayed as a local user; require a domain.
	private static readonly ParserOptions Strict = new() { AllowAddressesWithoutDomain = false };

	private static bool IsLoopback(string host) =>
		string.Equals(host.Trim(), "localhost", StringComparison.OrdinalIgnoreCase)
		|| (System.Net.IPAddress.TryParse(host.Trim(), out var ip) && System.Net.IPAddress.IsLoopback(ip));

	private static bool HasLineBreak(string value) => value.AsSpan().IndexOfAny('\r', '\n') >= 0;
}
