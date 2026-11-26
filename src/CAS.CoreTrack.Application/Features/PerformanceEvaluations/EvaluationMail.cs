using System.Net;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// Renders the evaluation PDF and composes and sends its two emails, as the Ops Portal's
/// <c>PerformanceEvaluationHelper</c> did (:32-108), in the shape of <c>ScorecardMail</c>. Internal and not in DI:
/// it takes a detail the CALLER has already loaded through the record scope, so no endpoint can reach it with a
/// route id. Recipients come from HRIS (<c>app.OperationEmployeeView.CompanyEmail</c>) at send time, never from a
/// request. The PDF itself is the <see cref="EvaluationDocumentService.PdfTemplate"/> document of
/// <see cref="IPdfRenderer"/> (Task 4c, QuestPDF).
/// </summary>
internal sealed class EvaluationMail(
	EvaluationReader reader,
	IEmployeeDirectory directory,
	IPdfRenderer pdfRenderer,
	IEmailSender emailSender,
	IEmailTemplate emailTemplate,
	IEmailLinks emailLinks)
{
	private const string Preheader = "Hi ";
	private const string Heading = "PERFORMANCE EVALUATION ACKNOWLEDGEMENT";

	/// <summary>The PDF of the stored evaluation (BR-PEV-008, BR-PEV-010); the renderer's model is the detail.</summary>
	public Task<byte[]> RenderPdfAsync(EvaluationDetailDto detail, CancellationToken ct) =>
		pdfRenderer.RenderAsync(EvaluationDocumentService.PdfTemplate, detail, ct);

	/// <summary>
	/// "Please acknowledge" (PerformanceEvaluationHelper.cs:32-71): To the employee, Cc the requesting user when HRIS
	/// has their email; refused when the employee has none (:44-45). The CoreTrack link comes from configuration and
	/// is left out when not configured.
	/// </summary>
	public async Task SendToSignAsync(EvaluationDetailDto detail, CancellationToken ct)
	{
		var requesterId = await directory.CurrentEmployeeIdAsync(ct);
		var people = await reader.PeopleAsync(requesterId is { } r ? [detail.EmployeeId, r] : [detail.EmployeeId], ct);
		var employee = people.GetValueOrDefault(detail.EmployeeId);

		if (string.IsNullOrWhiteSpace(employee?.CompanyEmail))
			throw new ConflictException(
				$"Cannot send the performance evaluation for acknowledgement: employee (ID {detail.EmployeeId}) has no company email on record.");

		var requesterEmail = requesterId is { } id ? people.GetValueOrDefault(id)?.CompanyEmail : null;
		var link = emailLinks.AppUrl is { } url
			? "<p style=\"margin: 0;\"> Please review and acknowledge the performance evaluation by logging in to CoreTrack using the link below: </p>" +
			  "<br/>" +
			  $"<p style=\"margin: 0;\">👉 CoreTrack: <a href=\"{Encode(url)}\">CORETRACK</a></p>"
			: "<p style=\"margin: 0;\"> Please review and acknowledge the performance evaluation by logging in to CoreTrack. </p>";
		var body =
			$"<p style=\"margin: 0;\" >Hi {Encode(employee.FirstName)},</p>" +
			"<br/>" +
			link +
			"<br/><br/>" +
			"<p style=\"margin: 0;\">After logging in, please go to Performance Evaluation Records in CoreTrack to access and acknowledge the evaluation.</p>" +
			"<br/> " +
			"<p style=\"margin: 0;\">Thank you.</p>";

		await emailSender.SendAsync(new EmailMessage(
			To: [employee.CompanyEmail],
			Subject: Subject(employee.FullName),
			HtmlBody: emailTemplate.Render(Preheader, Heading, body),
			Cc: string.IsNullOrWhiteSpace(requesterEmail) ? [] : [requesterEmail]), ct);
	}

	/// <summary>
	/// BR-PEV-007, ruling P2: the signed evaluation To the evaluator, Cc the employee (PerformanceEvaluationHelper.cs:76-108),
	/// the PDF of the stored evaluation attached (the old helper attached the generated file, :104).
	/// </summary>
	public async Task SendSignedAsync(EvaluationDetailDto detail, CancellationToken ct)
	{
		var people = await reader.PeopleAsync([detail.EmployeeId, detail.EvaluatorId], ct);
		var employee = people.GetValueOrDefault(detail.EmployeeId);
		var evaluator = people.GetValueOrDefault(detail.EvaluatorId);

		if (string.IsNullOrWhiteSpace(evaluator?.CompanyEmail))
			throw new ConflictException(
				$"Cannot send the signed performance evaluation: the evaluator (ID {detail.EvaluatorId}) has no company email on record.");

		var employeeName = employee?.FullName ?? detail.EmployeeName ?? string.Empty;
		var body =
			$"<p style=\"margin: 0;\" >Hi {Encode(evaluator.FirstName)},</p>" +
			"<br/>" +
			$"<p style=\"margin: 0;\"> This is to inform you that {Encode(employeeName)} has acknowledged the performance evaluation.</p>" +
			"<br/>" +
			"<br/> <br/>" +
			"<p style=\"margin: 0;\">Thank you.</p>";

		var pdf = await RenderPdfAsync(detail, ct);
		// Old attachment name (:104): "{LastName} {FirstName} - {MMddyyyy}{EvaluationId}.pdf".
		var fileName = $"{detail.EmployeeLastName} {detail.EmployeeFirstName} - {detail.EvaluationDate:MMddyyyy}{detail.Id}.pdf";

		await emailSender.SendAsync(new EmailMessage(
			To: [evaluator.CompanyEmail],
			Subject: Subject(employeeName),
			HtmlBody: emailTemplate.Render(Preheader, Heading, body),
			Cc: string.IsNullOrWhiteSpace(employee?.CompanyEmail) ? [] : [employee.CompanyEmail],
			Attachments: [new EmailAttachment(fileName, EvaluationPdfFile.ContentType, pdf)]), ct);
	}

	/// <summary>Ruling P2: the old "Scorecard Acknowledgement" subject (:66, :101) was a copy-paste from the Scorecard.</summary>
	private static string Subject(string employeeName) => $"Performance Evaluation Acknowledgement | {employeeName}";

	private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
