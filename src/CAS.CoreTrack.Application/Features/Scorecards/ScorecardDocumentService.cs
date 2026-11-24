using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// The scorecard PDF and <c>POST /{id}/email</c>. Both load the record through <see cref="IRecordScope"/>
/// first (404 out of scope) and render or send the STORED record (BR-SCR-005); the composition is in
/// <see cref="ScorecardMail"/>.
/// </summary>
public sealed class ScorecardDocumentService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IEmployeeDirectory directory,
	IPdfRenderer pdfRenderer,
	IEmailSender emailSender,
	IEmailTemplate emailTemplate,
	IEmailLinks emailLinks,
	ILogger<ScorecardDocumentService> logger) : IScorecardDocumentService
{
	/// <summary>The template name the <see cref="IPdfRenderer"/> knows; its model is <see cref="ScorecardDetailDto"/>.</summary>
	public const string PdfTemplate = "scorecard";

	/// <summary>What the caller sees when the PDF or the send fails (SEC L6): never the mail server's text.</summary>
	public const string EmailFailedMessage = "The email could not be sent. Try again later or contact the administrator.";

	private readonly ScorecardReader _reader = new(unitOfWork, executor);
	private readonly ScorecardMail _mail = new(unitOfWork, executor, directory, pdfRenderer, emailSender, emailTemplate, emailLinks);

	public async Task<ScorecardPdfFile> GetPdfAsync(int id, CancellationToken ct = default)
	{
		var detail = await ScopedDetailAsync(id, ct);

		// Old download name: "{LastName} {FirstName} - Scorecard.pdf" (ScorecardService.cs:157).
		return new ScorecardPdfFile(await _mail.RenderPdfAsync(detail, ct),
			$"{detail.EmployeeLastName} {detail.EmployeeFirstName} - Scorecard.pdf");
	}

	public async Task<ApiResponse> SendEmailAsync(int id, CancellationToken ct = default)
	{
		// Ruling 2: scope first; out of scope is 404, as for every other action.
		var detail = await ScopedDetailAsync(id, ct);

		// FR Minor 6: "signed by the employee" (Completed, or a live employee signature), not Status alone: a
		// migrated Pending row the employee already signed must re-send the signed PDF, not ask them to sign.
		var signed = detail.IsSignedByEmployee;
		try
		{
			// Ruling 2: a signed scorecard re-sends the signed email; failures surface to the caller.
			if (signed) await _mail.SendSignedAsync(detail, ct);
			else await _mail.SendToSignAsync(detail, ct);
		}
		catch (Exception ex) when (ex is not ConflictException and not OperationCanceledException)
		{
			// SEC L6: a mail server's text can carry addresses. The caller gets a generic 409 (no inner exception,
			// so the middleware's warning logs only this message); the log gets the type and the SMTP status.
			// A ConflictException is our own refusal (no company email) and keeps its message.
			logger.LogError(
				"The scorecard email failed for scorecard {ScorecardId} ({ExceptionType}, SMTP status {SmtpStatusCode}).",
				id, ex.GetType().Name, (ex as EmailDeliveryException)?.SmtpStatusCode);
			throw new ConflictException(EmailFailedMessage);
		}

		return ApiResponses.Ok(signed
			? "The signed scorecard was emailed."
			: "Scorecard sent to the employee for acknowledgement.");
	}

	private async Task<ScorecardDetailDto> ScopedDetailAsync(int id, CancellationToken ct)
	{
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(ScorecardReader.Policy, ScorecardReader.Ref(id), header, ct);
		return await _reader.DetailAsync(header, ct);
	}
}
