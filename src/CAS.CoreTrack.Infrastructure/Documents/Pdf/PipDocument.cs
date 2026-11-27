using System.Globalization;
using CAS.CoreTrack.Application.Features.Pips;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// The PIP PDF (ruling R14): ONE document, the PIP laid out like the old portal's "Ops Performance Improvement Plan -
/// Template v3" followed by one page-section per live check-in (CreatedAt order, as the detail hands them over) laid out
/// like "Ops PIP Weekly Check-In - Template v1". Filled from the STORED PIP only: each check-in note is printed under
/// the objective name copied when it was saved (BR-PIP-003), an empty note prints "N/A", and a signing time is the
/// stored one, never invented. Rich text goes through <see cref="RichTextPdf"/>, so a value its check refuses prints as
/// bounded plain text (Plan 04 SEC H1).
/// </summary>
public sealed class PipDocument(PipDocumentModel model) : IDocument, IDisposable
{
	private const float FontSize = 10;
	private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

	private readonly PipDetailDto _pip = model.Pip;
	private readonly List<Image> _images = [];

	public void Dispose()
	{
		foreach (var image in _images) image.Dispose();
		_images.Clear();
	}

	public DocumentMetadata GetMetadata() => new() { Title = "Performance Improvement Plan" };

	/// <summary>
	/// SEC H1 (Plan 05): the declared image pixels ONE PIP document decodes, shared by every issue, issue detail and
	/// check-in note: twice one field's budget (6 x 2000 x 4000), about 46 full-HD screenshots. Past it an image prints
	/// <see cref="RichTextPdf.ImageFailed"/>, so 20 issues x 2 fields x 6 images plus the check-ins cannot decode
	/// hundreds of full-size images.
	/// </summary>
	internal const long DocumentPixelBudget = 96_000_000;

	public void Compose(IDocumentContainer container)
	{
		// A fresh budget per composition, so a document composed again starts with the whole budget.
		var budget = new RichTextPdf.ImageBudget(DocumentPixelBudget);
		container.Page(page =>
		{
			page.Size(PageSizes.A4);
			page.Margin(40);
			page.DefaultTextStyle(x => x.FontSize(FontSize));
			page.Content().Column(column =>
			{
				column.Spacing(10);
				column.Item().AlignCenter().Text("PERFORMANCE IMPROVEMENT PLAN").Bold().FontSize(16);
				column.Item().Text(Intro).Italic();
				column.Item().Element(Participants);
				column.Item().Element(Review);
				column.Item().Element(Responsibilities);
				column.Item().Element(c => Issues(c, budget));
				column.Item().Element(c => Signatures(c, "Employee’s Signature:", SignatureOf(_pip.Signatures, "Employee"), EmployeeName(),
					"Supervisor’s Signature:", SignatureOf(_pip.Signatures, "Supervisor"), SupervisorName()));

				foreach (var checkIn in _pip.CheckIns)
				{
					column.Item().PageBreak();
					column.Item().Element(c => CheckIn(c, checkIn, budget));
				}
			});
		});
	}

	private static void Row(TableDescriptor table, string label, string value)
	{
		table.Cell().PaddingVertical(2).Text(label).Bold();
		table.Cell().PaddingVertical(2).Text(value);
	}

	// ---- PIP ----

	private void Participants(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("PARTICIPANTS").Bold().FontSize(12);
			column.Item().Element(EmployeeBlock);
		});

	/// <summary>The employee / L1 / L2 block both templates open with.</summary>
	private void EmployeeBlock(IContainer container) =>
		container.Table(table =>
		{
			table.ColumnsDefinition(c => { c.ConstantColumn(170); c.RelativeColumn(); });
			Row(table, "Employee Name:", EmployeeName());
			Row(table, "Employee Number:", _pip.EmployeeId.ToString(Culture));
			Row(table, "Department/Campaign:", _pip.DepartmentName ?? "");
			Row(table, "Position:", _pip.PositionTitle ?? "");
			Row(table, "L1 Manager/Supervisor:", _pip.L1ManagerName ?? "");
			Row(table, "Position:", _pip.L1PositionTitle ?? "");
			Row(table, "L2 Manager/Supervisor:", _pip.L2ManagerName ?? "");
			Row(table, "Position:", _pip.L2PositionTitle ?? "");
		});

	private void Review(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("PERFORMANCE REVIEW").Bold().FontSize(12);
			column.Item().Text($"PIP Period: {Date(_pip.PeriodStart)} to {Date(_pip.PeriodEnd)}");
			column.Item().Text($"Performance Length: {ReviewLength(_pip.ReviewLength)} Weeks");
			column.Item().Text($"PIP Performance will be reviewed weekly beginning {Date(_pip.DurationStart)} and ending in {Date(_pip.DurationEnd)}");
			column.Item().Text("Review will be documented in a PIP Review Report completed by the Supervisor");
			column.Item().Text($"30th Day review will be conducted on: {Date(_pip.FirstMonthEndReview)}");
			column.Item().Text($"60th Day review will be conducted on (if applicable): {Date(_pip.SecondMonthEndReview)}");
		});

	private static void Responsibilities(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("PIP RESPONSIBILITIES").Bold().FontSize(12);
			foreach (var (role, lines) in ResponsibilityLines)
			{
				column.Item().Text(role).Bold();
				foreach (var line in lines) column.Item().PaddingLeft(10).Text("• " + line);
			}
		});

	private void Issues(IContainer container, RichTextPdf.ImageBudget budget) =>
		container.Column(column =>
		{
			column.Spacing(6);
			column.Item().Text("PERFORMANCE ISSUES BEING ADDRESSED").Bold().FontSize(12);
			column.Item().Text(IssuesIntro).Italic();
			foreach (var (issue, number) in _pip.Issues.Select((i, n) => (i, n + 1)))
			{
				column.Item().Column(c =>
				{
					c.Spacing(2);
					c.Item().Text(IssueLabel(number)).Bold();
					c.Item().Element(x => RichTextPdf.Compose(x, issue.Issue, documentBudget: budget));
					if (!string.IsNullOrWhiteSpace(issue.IssueDetails))
						c.Item().Element(x => RichTextPdf.Compose(x, issue.IssueDetails, documentBudget: budget));
				});
			}
		});

	// ---- Check-ins ----

	private void CheckIn(IContainer container, PipCheckInDto checkIn, RichTextPdf.ImageBudget budget) =>
		container.Column(column =>
		{
			column.Spacing(8);
			column.Item().AlignCenter().Text("PERFORMANCE IMPROVEMENT PLAN WEEKLY CHECK-IN").Bold().FontSize(14);
			column.Item().Element(EmployeeBlock);
			column.Item().Table(table =>
			{
				table.ColumnsDefinition(c => { c.ConstantColumn(170); c.RelativeColumn(); });
				Row(table, "Check-In Date:", Date(checkIn.CheckInDate));
				Row(table, "Evaluation Period:", EvaluationPeriod(checkIn));
			});
			column.Item().Text("PIP REVIEW OBJECTIVES").Bold().FontSize(12);
			foreach (var note in checkIn.Notes)
			{
				column.Item().Column(c =>
				{
					c.Spacing(2);
					c.Item().Text(note.ObjectiveName ?? "").Bold();
					c.Item().Element(x => RichTextPdf.Compose(x, note.Notes, EmptyNote, budget));
				});
			}
			column.Item().Text(ActionPlanNote).FontSize(8).Italic();
			column.Item().Text(text =>
			{
				text.Span("Weekly Check-Out Coaching/Meeting: ").Bold();
				text.Span(Date(checkIn.WeeklyCheckoutDate));
			});
			column.Item().Element(c => Signatures(c, "Employee’s Signature:", SignatureOf(checkIn.Signatures, "Employee"), EmployeeName(),
				"Supervisor’s Signature:", SignatureOf(checkIn.Signatures, "Manager"), checkIn.ManagerName ?? ""));
			column.Item().Text(CoachingLogNote).FontSize(8).Italic();
		});

	// ---- Signatures ----

	private void Signatures(IContainer container, string leftLabel, PipSignatureDto? left, string leftName,
		string rightLabel, PipSignatureDto? right, string rightName) =>
		container.ShowEntire().Row(row =>
		{
			row.RelativeItem().Element(c => SignatureBlock(c, leftLabel, left, leftName));
			row.ConstantItem(20);
			row.RelativeItem().Element(c => SignatureBlock(c, rightLabel, right, rightName));
		});

	private static PipSignatureDto? SignatureOf(IReadOnlyList<PipSignatureDto> signatures, string role) =>
		signatures.FirstOrDefault(s => string.Equals(s.Role, role, StringComparison.OrdinalIgnoreCase));

	private void SignatureBlock(IContainer container, string label, PipSignatureDto? signature, string name) =>
		container.Column(column =>
		{
			column.Item().Text(label).Bold();
			// A missing, empty or undecodable image is a blank line (never an error); SignatureImage caps it first.
			var image = SignatureImage.Decode(signature?.Signature);
			if (image is not null) _images.Add(image);
			column.Item().Height(50).Width(150).AlignBottom().Element(c =>
			{
				if (image is not null) c.Image(image).FitArea();
			});
			column.Item().BorderTop(0.5f).PaddingTop(2).Text(name);
			column.Item().Text("Date: " + SignedDate(signature));
		});

	// Texts and formats pinned by tests.
	internal const string EmptyNote = "N/A";
	internal const string Intro =
		"This Performance Improvement Plan (PIP) form for the cited performance period addresses unsatisfactory performance of " +
		"principal accountabilities. The Performance Improvement Plan (PIP) that follows is designed to guide and assist the " +
		"subject employee in bringing performance to a level that at least meets the performance expectations of the subject " +
		"position. Employees are advised that failure to meet performance expectations may result in disciplinary actions " +
		"which may include termination.";
	internal const string IssuesIntro =
		"In this section, note the current performance issues to be addressed under the plan for performance improvement.";
	internal const string ActionPlanNote =
		"In this section of the PIP, the supervisor/Manager establishes an action plan aimed at correcting the rep’s performance. " +
		"The action plan should follow the S.M.A.R.T. guidelines.";
	internal const string CoachingLogNote = "Note: Ops Coaching Log will be used to outline specific details of the weekly check-in.";

	internal static readonly IReadOnlyList<(string Role, string[] Lines)> ResponsibilityLines =
	[
		("Employee",
		[
			"Meet the performance expectations outlined in this document",
			"Report immediately to the reporting officer any circumstances that may impact on the employee’s ability to meet the expectations.",
		]),
		("Supervisor",
		[
			"Conduct periodic review meetings for the duration of the plan.",
			"Document progress in a PIP Review Report.",
			"Provide honest, constructive, timely feedback and reasonable support on an ongoing basis.",
			"Identify and provide any additional and reasonable resources, training, and assistance the employee requires to achieve satisfactory performance.",
		]),
		("Manager",
		[
			"Ensure that the process identified in this document is adhered to in accordance with the signed PIP Document, related coaching logs and discussions.",
			"The supervisor is free from bias, objective, and has no personal interest in the matter being decided; and",
			"That the employee is advised of the possible outcome of this PIP.",
			"Address any issues that arise from this process.",
		]),
	];

	/// <summary>"Performance Issue N", numbered contiguously over the stored issues (old PipIssuesHtml).</summary>
	internal static string IssueLabel(int number) => $"Performance Issue {number.ToString(Culture)}";

	internal static string Date(DateOnly? date) => date?.ToString("MMMM dd, yyyy", Culture) ?? "";

	/// <summary>BR-PIP-001: the stored weeks with up to two decimals, no trailing zeros (old "0.##").</summary>
	internal static string ReviewLength(decimal? weeks) => weeks?.ToString("0.##", Culture) ?? "";

	internal static string EvaluationPeriod(PipCheckInDto checkIn) =>
		$"{Date(checkIn.EvaluationStart)} - {Date(checkIn.EvaluationEnd)}";

	internal static string SignedDate(PipSignatureDto? signature) =>
		signature is null ? "" : signature.SignedAt.ToString("MMMM dd, yyyy h:mm tt", Culture);

	private string EmployeeName() =>
		string.IsNullOrWhiteSpace(_pip.EmployeeFirstName) && string.IsNullOrWhiteSpace(_pip.EmployeeLastName)
			? _pip.EmployeeName ?? ""
			: $"{_pip.EmployeeFirstName} {_pip.EmployeeLastName}".Trim();

	private string SupervisorName() => _pip.SupervisorName ?? SignatureOf(_pip.Signatures, "Supervisor")?.SignerName ?? "";
}
