using System.Net;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// Renders the scorecard PDF and composes and sends its two emails, as the Ops Portal's
/// <c>ScorecardDocumentHelper</c> did (Task 4 addendum rulings 1 to 3). Internal and not in DI: it takes a
/// detail the CALLER has already loaded through the record scope, so no endpoint can reach it with a
/// route id. Recipients come from HRIS (<c>app.OperationEmployeeView.CompanyEmail</c>) at send time,
/// never from a request.
/// </summary>
internal sealed class ScorecardMail(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IEmployeeDirectory directory,
	IPdfRenderer pdfRenderer,
	IEmailSender emailSender,
	IEmailTemplate emailTemplate,
	IEmailLinks emailLinks)
{
	// ScorecardDocumentHelper.cs:53-54 and :92-93.
	private const string Preheader = "Hi ";
	private const string Heading = "SCORECARD ACKNOWLEDGEMENT";

	private readonly ScorecardReader _reader = new(unitOfWork, executor);

	/// <summary>The PDF of the stored record (BR-SCR-005); the renderer's model is the detail.</summary>
	public Task<byte[]> RenderPdfAsync(ScorecardDetailDto detail, CancellationToken ct) =>
		pdfRenderer.RenderAsync(ScorecardDocumentService.PdfTemplate, detail, ct);

	/// <summary>
	/// "Please acknowledge" (ScorecardDocumentHelper.cs:32-81): To the employee, Cc the requesting user
	/// when HRIS has their email; refused when the employee has none (:50-51). The CoreTrack link comes from
	/// configuration (<see cref="IEmailLinks"/>) and is left out when not configured. Wording: open question (q).
	/// </summary>
	public async Task SendToSignAsync(ScorecardDetailDto detail, CancellationToken ct)
	{
		var requesterId = await directory.CurrentEmployeeIdAsync(ct);
		var people = await _reader.PeopleAsync(requesterId is { } r ? [detail.EmployeeId, r] : [detail.EmployeeId], ct);
		var employee = people.GetValueOrDefault(detail.EmployeeId);

		if (string.IsNullOrWhiteSpace(employee?.CompanyEmail))
			throw new ConflictException(
				$"Cannot send scorecard acknowledgement: employee (ID {detail.EmployeeId}) has no company email on record.");

		var requesterEmail = requesterId is { } id ? people.GetValueOrDefault(id)?.CompanyEmail : null;
		var link = emailLinks.AppUrl is { } url
			? "<p style=\"margin: 0;\"> Please review and acknowledge the scorecard by logging in to CoreTrack using the link below: </p>" +
			  "<br/>" +
			  $"<p style=\"margin: 0;\">👉 CoreTrack: <a href=\"{Encode(url)}\">CORETRACK</a></p>"
			: "<p style=\"margin: 0;\"> Please review and acknowledge the scorecard by logging in to CoreTrack. </p>";
		var body =
			$"<p style=\"margin: 0;\" >Hi {Encode(employee.FirstName)},</p>" +
			"<br/>" +
			link +
			"<br/><br/>" +
			"<p style=\"margin: 0;\">After logging in, please go to Scorecard Records in CoreTrack to access and acknowledge the scorecard.</p>" +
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
	public async Task SendSignedAsync(ScorecardDetailDto detail, CancellationToken ct)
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

		var pdf = await RenderPdfAsync(detail, ct);
		// Old attachment name (:109): "{LastName} {FirstName} - {MMddyyyy}{ScorecardId}.pdf".
		var fileName = $"{detail.EmployeeLastName} {detail.EmployeeFirstName} - {detail.EvaluationDate:MMddyyyy}{detail.Id}.pdf";

		await emailSender.SendAsync(new EmailMessage(
			To: [evaluator.CompanyEmail],
			Subject: Subject(employeeName),
			HtmlBody: emailTemplate.Render(Preheader, Heading, body),
			Cc: string.IsNullOrWhiteSpace(employee?.CompanyEmail) ? [] : [employee.CompanyEmail],
			Attachments: [new EmailAttachment(fileName, ScorecardPdfFile.ContentType, pdf)]), ct);
	}

	// ScorecardDocumentHelper.cs:77 / :107.
	private static string Subject(string employeeName) => $"Scorecard Acknowledgement | {employeeName}";

	/// <summary>HRIS names and the configured URL go into HTML: encode them (the old helper did not).</summary>
	private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
