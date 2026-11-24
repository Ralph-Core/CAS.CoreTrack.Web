using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;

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
	IEmailLinks emailLinks) : IScorecardDocumentService
{
	/// <summary>The template name the <see cref="IPdfRenderer"/> knows; its model is <see cref="ScorecardDetailDto"/>.</summary>
	public const string PdfTemplate = "scorecard";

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
		if (detail.IsSignedByEmployee)
		{
			// Ruling 2: a signed scorecard re-sends the signed email; failures surface to the caller.
			await _mail.SendSignedAsync(detail, ct);
			return ApiResponses.Ok("The signed scorecard was emailed.");
		}

		await _mail.SendToSignAsync(detail, ct);
		return ApiResponses.Ok("Scorecard sent to the employee for acknowledgement.");
	}

	private async Task<ScorecardDetailDto> ScopedDetailAsync(int id, CancellationToken ct)
	{
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(ScorecardReader.Policy, ScorecardReader.Ref(id), header, ct);
		return await _reader.DetailAsync(header, ct);
	}
}
