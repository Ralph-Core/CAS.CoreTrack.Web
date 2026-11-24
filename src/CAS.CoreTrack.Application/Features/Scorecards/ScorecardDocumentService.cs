using System.Net;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// The scorecard PDF and its two emails, as the Ops Portal's <c>ScorecardDocumentHelper</c> sent them
/// (Task 4 addendum rulings 1 to 3). The PDF renders the STORED record (BR-SCR-005). Recipients come
/// from HRIS (<c>app.OperationEmployeeView.CompanyEmail</c>) when the email is sent, never from a request.
/// </summary>
public sealed class ScorecardDocumentService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IEmployeeDirectory directory,
	ISummaryReportBuilder summaryReport,
	IPdfRenderer pdfRenderer,
	IEmailSender emailSender,
	IEmailTemplate emailTemplate) : IScorecardDocumentService
{
	/// <summary>The template name the <see cref="IPdfRenderer"/> knows; its model is <see cref="ScorecardDetailDto"/>.</summary>
	public const string PdfTemplate = "scorecard";

	// ScorecardDocumentHelper.cs:53-54 and :92-93.
	private const string Preheader = "Hi ";
	private const string Heading = "SCORECARD ACKNOWLEDGEMENT";

	private readonly ScorecardReader _reader = new(unitOfWork, executor, summaryReport);

	public async Task<ScorecardPdfFile> GetPdfAsync(int id, CancellationToken ct = default)
	{
		var detail = await ScopedDetailAsync(id, ct);

		// Old download name: "{LastName} {FirstName} - Scorecard.pdf" (ScorecardService.cs:157).
		return new ScorecardPdfFile(await RenderAsync(detail, ct), $"{detail.EmployeeLastName} {detail.EmployeeFirstName} - Scorecard.pdf");
	}

	public async Task<ApiResponse> SendEmailAsync(int id, CancellationToken ct = default)
	{
		// Ruling 2: scope first; out of scope is 404, as for every other action.
		var detail = await ScopedDetailAsync(id, ct);

		if (detail.Status == RecordStatus.Completed)
		{
			// Ruling 2: a Completed scorecard re-sends the signed email; failures surface to the caller.
			await SendSignedAsync(detail, ct);
			return ApiResponses.Ok("The signed scorecard was emailed.");
		}

		await SendToSignAsync(detail, ct);
		return ApiResponses.Ok("Scorecard sent to the employee for acknowledgement.");
	}

	public async Task SendSignedAsync(int id, CancellationToken ct = default)
	{
		// No scope check: called right after the employee signed (IScorecardService.AcknowledgeAsync).
		var header = await _reader.HeaderAsync(id, ct) ?? throw ScorecardReader.Ref(id).NotFound();
		await SendSignedAsync(await _reader.DetailAsync(header, ct), ct);
	}

	// ---- the two emails --------------------------------------------------------------------

	/// <summary>
	/// "Please acknowledge" (ScorecardDocumentHelper.cs:32-81): To the employee, Cc the requesting
	/// user when HRIS has their email; refused when the employee has none (:50-51).
	/// </summary>
	private async Task SendToSignAsync(ScorecardDetailDto detail, CancellationToken ct)
	{
		var requesterId = await directory.CurrentEmployeeIdAsync(ct);
		var people = await _reader.PeopleAsync(requesterId is { } r ? [detail.EmployeeId, r] : [detail.EmployeeId], ct);
		var employee = people.GetValueOrDefault(detail.EmployeeId);

		if (string.IsNullOrWhiteSpace(employee?.CompanyEmail))
			throw new ConflictException(
				$"Cannot send scorecard acknowledgement: employee (ID {detail.EmployeeId}) has no company email on record.");

		var requesterEmail = requesterId is { } id ? people.GetValueOrDefault(id)?.CompanyEmail : null;
		var body =
			$"<p style=\"margin: 0;\" >Hi {Encode(employee.FirstName)},</p>" +
			"<br/>" +
			"<p style=\"margin: 0;\"> Please review and acknowledge the scorecard by kindly logging in to the Core Agile System using the link below: </p>" +
			"<br/>" +
			"<p style=\"margin: 0;\">👉 Core Agile System Login: <a href=\"https://system.onecoredevit.com/cas/app/auth\">CORE AGILE SYSTEM</a></p>" +
			"<br/><br/>" +
			"<p style=\"margin: 0;\">After logging in, please go to the OPS Portal to access and acknowledge the scorecard.</p>" +
			"<br/> " +
			"<p style=\"margin: 0;\">Thank you.</p>";

		await emailSender.SendAsync(new EmailMessage(
			To: [employee.CompanyEmail],
			Subject: Subject(employee.FullName),
			HtmlBody: emailTemplate.Render(Preheader, Heading, body),
			Cc: string.IsNullOrWhiteSpace(requesterEmail) ? [] : [requesterEmail]), ct);
	}

	/// <summary>
	/// The signed scorecard (ScorecardDocumentHelper.cs:82-116, BR-SCR-004): To the evaluator, Cc the
	/// employee, the PDF of the stored record attached.
	/// </summary>
	private async Task SendSignedAsync(ScorecardDetailDto detail, CancellationToken ct)
	{
		var people = await _reader.PeopleAsync([detail.EmployeeId, detail.EvaluatorId], ct);
		var employee = people.GetValueOrDefault(detail.EmployeeId);
		var evaluator = people.GetValueOrDefault(detail.EvaluatorId);

		// The old helper had no guard here and failed inside the sender; say why instead.
		if (string.IsNullOrWhiteSpace(evaluator?.CompanyEmail))
			throw new ConflictException(
				$"Cannot send the signed scorecard: the evaluator (ID {detail.EvaluatorId}) has no company email on record.");

		var employeeName = employee?.FullName ?? detail.EmployeeName ?? string.Empty;
		var body =
			$"<p style=\"margin: 0;\" >Hi {Encode(evaluator.FirstName)},</p>" +
			"<br/>" +
			$"<p style=\"margin: 0;\"> This is to inform you that {Encode(employeeName)} has completed the acknowledgement.</p>" +
			"<br/>" +
			"<br/> <br/>" +
			"<p style=\"margin: 0;\">Thank you.</p>";

		var pdf = await RenderAsync(detail, ct);
		// Old attachment name (:109): "{LastName} {FirstName} - {MMddyyyy}{ScorecardId}.pdf".
		var fileName = $"{detail.EmployeeLastName} {detail.EmployeeFirstName} - {detail.EvaluationDate:MMddyyyy}{detail.Id}.pdf";

		await emailSender.SendAsync(new EmailMessage(
			To: [evaluator.CompanyEmail],
			Subject: Subject(employeeName),
			HtmlBody: emailTemplate.Render(Preheader, Heading, body),
			Cc: string.IsNullOrWhiteSpace(employee?.CompanyEmail) ? [] : [employee.CompanyEmail],
			Attachments: [new EmailAttachment(fileName, ScorecardPdfFile.ContentType, pdf)]), ct);
	}

	// ---- helpers ------------------------------------------------------------------------------

	private async Task<ScorecardDetailDto> ScopedDetailAsync(int id, CancellationToken ct)
	{
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(ScorecardReader.Policy, ScorecardReader.Ref(id), header, ct);
		return await _reader.DetailAsync(header, ct);
	}

	private Task<byte[]> RenderAsync(ScorecardDetailDto detail, CancellationToken ct) =>
		pdfRenderer.RenderAsync(PdfTemplate, detail, ct);

	// ScorecardDocumentHelper.cs:77 / :107.
	private static string Subject(string employeeName) => $"Scorecard Acknowledgement | {employeeName}";

	/// <summary>HRIS names go into HTML: encode them (the old helper did not).</summary>
	private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
