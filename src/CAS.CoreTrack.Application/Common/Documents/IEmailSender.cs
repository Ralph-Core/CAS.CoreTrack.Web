namespace CAS.CoreTrack.Application.Common.Documents;

public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>A message to send. Recipients are resolved server-side, never taken from a request body.</summary>
public sealed record EmailMessage(
	IReadOnlyList<string> To,
	string Subject,
	string HtmlBody,
	IReadOnlyList<string>? Cc = null,
	IReadOnlyList<EmailAttachment>? Attachments = null);

/// <summary>
/// Sends email (design §6.7). Interface only; Plan 02 adds a direct SMTP sender, Plan 12 the queue.
/// Sender settings come from the empty <c>Email:*</c> keys in appsettings.json, filled per environment;
/// credentials stay server-side and out of committed files.
/// </summary>
public interface IEmailSender
{
	Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>
/// The mail server refused a command (SEC L6). Carries the SMTP status code so a caller can log it
/// without the server's text, which can echo recipient addresses. The message never includes that text;
/// the server's own exception is the inner exception and must not be logged.
/// </summary>
public sealed class EmailDeliveryException(int smtpStatusCode, Exception? innerException = null)
	: Exception($"The mail server refused the message (SMTP status {smtpStatusCode}).", innerException)
{
	public int SmtpStatusCode { get; } = smtpStatusCode;
}
