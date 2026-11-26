using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// The evaluation PDF and <c>POST /{id}/email</c>. Both load the evaluation through <see cref="IRecordScope"/>
/// under <see cref="Common.Access.ScopePolicies.PerformanceEvaluation"/> first (404 out of scope) and render or
/// send the STORED evaluation; the composition is in <see cref="EvaluationMail"/>.
/// </summary>
public sealed class EvaluationDocumentService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IEmployeeDirectory directory,
	IPdfRenderer pdfRenderer,
	IEmailSender emailSender,
	IEmailTemplate emailTemplate,
	IEmailLinks emailLinks,
	ILogger<EvaluationDocumentService> logger) : IEvaluationDocumentService
{
	/// <summary>
	/// The template name the <see cref="IPdfRenderer"/> knows; its model is <see cref="EvaluationDetailDto"/>.
	/// The QuestPDF document behind it is Task 4c; until it is registered the renderer refuses the name.
	/// </summary>
	public const string PdfTemplate = "performance-evaluation";

	/// <summary>What the caller sees when the PDF or the send fails (SEC L6): never the mail server's text.</summary>
	public const string EmailFailedMessage = "The email could not be sent. Try again later or contact the administrator.";

	private readonly EvaluationReader _reader = new(unitOfWork, executor);

	private EvaluationMail Mail => new(_reader, directory, pdfRenderer, emailSender, emailTemplate, emailLinks);

	public async Task<EvaluationPdfFile> GetPdfAsync(int id, CancellationToken ct = default)
	{
		var header = await _reader.HeaderAsync(id, ct);
		// S7: a read, so HR's view-only reach (SFR3 evaluations) may download.
		await scope.EnsureCanViewAsync(EvaluationReader.Policy, EvaluationReader.Ref(id), header, ct);
		var detail = await _reader.DetailAsync(header, ct);

		// Old download name: "{LastName} {FirstName} - Performance Evaluation.pdf" (PerformanceEvaluationService.cs:337).
		return new EvaluationPdfFile(await Mail.RenderPdfAsync(detail, ct),
			$"{detail.EmployeeLastName} {detail.EmployeeFirstName} - Performance Evaluation.pdf");
	}

	public async Task<ApiResponse> SendEmailAsync(int id, CancellationToken ct = default)
	{
		var header = await _reader.HeaderAsync(id, ct);
		// BR-PEV-011: sending is a write. Out of scope 404; seen only through HR's view-only reach 409 "Your access
		// is view-only."; the employee themselves 409. Who-only, like a supervisor signature: the evaluation's
		// status does not matter here (a signed one re-sends the signed email).
		await scope.EnsureCanSignAsync(EvaluationReader.Policy, EvaluationReader.Ref(id), header, SignerRole.Supervisor, ct);
		var detail = await _reader.DetailAsync(header, ct);

		// As Scorecard (FR Minor 6): "signed by the employee", not Status alone.
		var signed = detail.IsSignedByEmployee;
		try
		{
			if (signed) await Mail.SendSignedAsync(detail, ct);
			else await Mail.SendToSignAsync(detail, ct);
		}
		catch (Exception ex) when (ex is not ConflictException and not OperationCanceledException)
		{
			// SEC L6: the type and the SMTP status only; the caller gets a generic 409.
			logger.LogError(
				"The performance evaluation email failed for evaluation {EvaluationId} ({ExceptionType}, SMTP status {SmtpStatusCode}).",
				id, ex.GetType().Name, (ex as EmailDeliveryException)?.SmtpStatusCode);
			throw new ConflictException(EmailFailedMessage);
		}

		return ApiResponses.Ok(signed
			? "The signed performance evaluation was emailed."
			: "Performance evaluation sent to the employee for acknowledgement.");
	}
}
