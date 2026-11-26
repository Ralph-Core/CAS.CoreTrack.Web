using System.Globalization;
using CAS.CoreTrack.Application.Features.PerformanceEvaluations;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// The performance evaluation PDF, laid out like the old portal's "Performance Evaluation Template v2.docx"
/// (PerformanceEvaluationHelper.GeneratePhysicalDocument): employee information, Summary Report, the SFR3 cards,
/// the assessment with each section's weighted contribution, the Developmental Action Plan, the evaluation
/// summary and both signatures. Filled from the STORED evaluation only (BR-PEV-008, BR-PEV-010): the scores,
/// weights and label are the saved ones, and the SFR3 cards appear as the frozen flags say; this class never
/// decides which cards apply and never recomputes a score.
/// </summary>
public sealed class EvaluationDocument(EvaluationDetailDto evaluation) : IDocument, IDisposable
{
	private const float FontSize = 10;
	private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

	private readonly List<Image> _images = [];

	public void Dispose()
	{
		foreach (var image in _images) image.Dispose();
		_images.Clear();
	}

	public DocumentMetadata GetMetadata() => new() { Title = "Performance Evaluation Report" };

	/// <summary>The SFR3 section exists only when a frozen card flag says so (BR-PEV-010).</summary>
	internal bool HasSfr3Section => SummaryReportPdf.HasSfr3Section(evaluation.SummaryReport);

	public void Compose(IDocumentContainer container) =>
		container.Page(page =>
		{
			page.Size(PageSizes.A4);
			page.Margin(40);
			page.DefaultTextStyle(x => x.FontSize(FontSize));
			page.Content().Column(column =>
			{
				column.Spacing(10);
				column.Item().AlignCenter().Text("PERFORMANCE EVALUATION REPORT").Bold().FontSize(16);
				column.Item().Element(EmployeeInformation);
				column.Item().Element(c => SummaryReportPdf.Summary(c, evaluation.SummaryReport, Period()));
				if (HasSfr3Section) column.Item().Element(c => SummaryReportPdf.Sfr3Report(c, evaluation.SummaryReport, Period()));
				column.Item().Element(Assessment);
				column.Item().Element(ActionPlan);
				column.Item().Element(EvaluationSummary);
				column.Item().Element(Signatures);
			});
		});

	private void EmployeeInformation(IContainer container) =>
		container.Column(column =>
		{
			column.Item().Text("Employee Information").Bold().FontSize(12);
			column.Item().Table(table =>
			{
				table.ColumnsDefinition(c => { c.ConstantColumn(150); c.RelativeColumn(); });
				Row(table, "Employee Name:", EmployeeName());
				Row(table, "Employee ID:", evaluation.EmployeeId.ToString(Culture));
				Row(table, "Position:", evaluation.EmployeePosition ?? "");
				Row(table, "Department/Campaign:", evaluation.DepartmentName ?? "");
				Row(table, "Evaluation Date:", Date(evaluation.EvaluationDate));
				Row(table, "Evaluation Period:", Period());
			});
		});

	private static void Row(TableDescriptor table, string label, string value)
	{
		table.Cell().PaddingVertical(2).Text(label).Bold();
		table.Cell().PaddingVertical(2).Text(value);
	}

	// ---- Performance Assessment: criterion grades, remarks and section ratings ----

	private void Assessment(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(6);
			column.Item().Text("PERFORMANCE ASSESSMENT").Bold().FontSize(12);
			foreach (var section in evaluation.Sections)
				column.Item().Element(c => SectionTable(c, section));
		});

	private static void SectionTable(IContainer container, EvaluationSectionResultDto section) =>
		container.Column(column =>
		{
			column.Item().Text($"{section.Title} ({section.Percentage.ToString("0.##", Culture)}%)").Bold();
			if (!string.IsNullOrWhiteSpace(section.Description))
				column.Item().Text(section.Description).Italic();
			column.Item().Table(table =>
			{
				table.ColumnsDefinition(c => { c.RelativeColumn(4); c.RelativeColumn(4); c.RelativeColumn(1); });
				table.Header(h =>
				{
					SummaryReportPdf.HeaderCell(h.Cell(), "Criterion");
					SummaryReportPdf.HeaderCell(h.Cell(), "Remarks");
					SummaryReportPdf.HeaderCell(h.Cell(), "Grade");
				});
				foreach (var item in section.Items)
				{
					Cell(table.Cell()).Text(item.CriterionName);
					Cell(table.Cell()).Text(string.IsNullOrWhiteSpace(item.Comment) ? "" : item.Comment);
					SummaryReportPdf.BodyCell(table.Cell(), Grade(item.Score));
				}
			});
			// BR-PEV-002: the weighted contribution (average x weight / 100), as saved, printed to 3 dp; the unrounded
			// contributions add up to the overall; the printed ones may miss it by a rounding step (see SectionRating).
			column.Item().AlignRight().PaddingTop(2).Text($"Section Rating: {SectionRating(section.Rating)}").Bold();
		});

	private static IContainer Cell(IContainer cell) =>
		cell.Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3);

	// ---- Developmental Action Plan ----

	private void ActionPlan(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("DEVELOPMENTAL ACTION PLAN").Bold().FontSize(12);
			column.Item().Text("Strengths").Bold();
			column.Item().Element(c => RichTextPdf.Compose(c, evaluation.Strengths));
			column.Item().PaddingTop(4).Text("Areas for Improvement").Bold();
			column.Item().Element(c => RichTextPdf.Compose(c, evaluation.AreasForImprovement));
			column.Item().PaddingTop(4).Text("Additional Remarks").Bold();
			column.Item().Element(c => RichTextPdf.Compose(c, evaluation.AdditionalRemarks));
		});

	// ---- Evaluation Summary ----

	private void EvaluationSummary(IContainer container) =>
		container.ShowEntire().Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("EVALUATION SUMMARY").Bold().FontSize(12);
			column.Item().Table(table =>
			{
				table.ColumnsDefinition(c => { c.ConstantColumn(150); c.RelativeColumn(); });
				// The overall is stored to 3 dp (BR-PEV-003); shown in full so a boundary score reads as its band.
				Row(table, "Overall Score:", Overall(evaluation.OverallScore));
				Row(table, "Rating:", evaluation.RatingLabel ?? "");
			});
		});

	// ---- Signatures ----

	private void Signatures(IContainer container)
	{
		var supervisor = SignatureOf("supervisor");
		var employee = SignatureOf("employee");
		var supervisorName = evaluation.EvaluatorName ?? supervisor?.SignerName ?? "";

		container.ShowEntire().Row(row =>
		{
			row.RelativeItem().Element(c => SignatureBlock(c, "Supervisor’s Signature:", supervisor, supervisorName));
			row.ConstantItem(20);
			row.RelativeItem().Element(c => SignatureBlock(c, "Employee’s Signature:", employee, EmployeeName()));
		});
	}

	private EvaluationSignatureDto? SignatureOf(string role) =>
		evaluation.Signatures.FirstOrDefault(s => string.Equals(s.Role, role, StringComparison.OrdinalIgnoreCase));

	private void SignatureBlock(IContainer container, string label, EvaluationSignatureDto? signature, string name) =>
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
			column.Item().Text(signature is null ? "" : signature.SignedAt.ToString("MMMM dd, yyyy h:mm tt", Culture));
		});

	// Formats pinned by tests. BR-PEV-002/003: ratings and the overall print to 3 dp, the overall's own precision, so the
	// column reads against the stored overall (2.4 + 1.596 = 3.996, never "2.40 + 1.60 = 4.00" beside 3.996). Each rating
	// is rounded on its own, so when a contribution has more than 3 decimals the printed column can miss the printed
	// overall (rounded once, BR-PEV-003) by a thousandth or so; the overall is never recomputed from the printed figures.
	internal static string SectionRating(decimal rating) => rating.ToString("0.000", Culture);
	internal static string Overall(decimal? overall) => overall?.ToString("0.000", Culture) ?? "-";
	internal static string Grade(decimal score) => score.ToString("0.00", Culture);

	private string EmployeeName() => $"{evaluation.EmployeeFirstName} {evaluation.EmployeeLastName}".Trim();

	private string Period() => $"{Date(evaluation.PeriodStartDate)} - {Date(evaluation.PeriodEndDate)}";

	private static string Date(DateOnly date) => date.ToString("MMMM dd, yyyy", Culture);
}
