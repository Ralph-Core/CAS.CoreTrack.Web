using CAS.CoreTrack.Application.Common.Documents;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// Placeholder until Plan 02 Task 4b adds the QuestPDF renderer (D3). Registered so the container
/// validates at startup; every call fails clearly. Task 4b replaces the registration.
/// </summary>
public sealed class NotConfiguredPdfRenderer : IPdfRenderer
{
	public Task<byte[]> RenderAsync<TModel>(string templateName, TModel model, CancellationToken ct = default) =>
		throw new NotImplementedException(
			$"No PDF renderer is configured yet (Plan 02 Task 4b); cannot render '{templateName}'.");
}

/// <summary>
/// Placeholder until Plan 02 Task 4b adds the SMTP sender (Email:* configuration, D9). Registered so
/// the container validates at startup; every call fails clearly. Task 4b replaces the registration.
/// </summary>
public sealed class NotConfiguredEmailSender : IEmailSender
{
	public Task SendAsync(EmailMessage message, CancellationToken ct = default) =>
		throw new NotImplementedException("No email sender is configured yet (Plan 02 Task 4b).");
}
