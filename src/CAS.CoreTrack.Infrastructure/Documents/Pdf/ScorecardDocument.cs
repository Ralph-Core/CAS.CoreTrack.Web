using System.Globalization;

using CAS.CoreTrack.Application.Features.Scorecards;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// The scorecard PDF, laid out like the old portal's "Scorecard Template v2.docx" (section order, labels,
/// table columns, date formats), filled from the STORED record (BR-SCR-005). The SFR3 cards appear only
/// as the record's frozen flags say (BR-SCR-003); this class never decides which cards apply.
/// </summary>
public sealed class ScorecardDocument(ScorecardDetailDto scorecard) : IDocument, IDisposable
{
	private const float FontSize = 10;
	private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

	private readonly List<Image> _images = [];

	public void Dispose()
	{
		foreach (var image in _images) image.Dispose();
		_images.Clear();
	}

	public DocumentMetadata GetMetadata() => new() { Title = "Scorecard Report" };

	/// <summary>
	/// FR Minor 4: the SFR3 METRICS REPORT section exists only when a frozen card flag says so; with neither
	/// card it is left out entirely, as in the old template (SFR3 departments only).
	/// </summary>
	internal bool HasSfr3Section => SummaryReportPdf.HasSfr3Section(scorecard.SummaryReport);

	public void Compose(IDocumentContainer container) =>
		container.Page(page =>
		{
			page.Size(PageSizes.A4);
			page.Margin(40);
			page.DefaultTextStyle(x => x.FontSize(FontSize));
			page.Content().Column(column =>
			{
				column.Spacing(10);
				column.Item().AlignCenter().Text("SCORECARD REPORT").Bold().FontSize(16);
				column.Item().Element(EmployeeInformation);
				column.Item().Element(c => SummaryReportPdf.Summary(c, scorecard.SummaryReport, Period()));
				if (HasSfr3Section) column.Item().Element(c => SummaryReportPdf.Sfr3Report(c, scorecard.SummaryReport, Period()));
				column.Item().Element(Comments);
				column.Item().Element(Signatures);
			});
		});

	// ---- Employee Information ----

	private void EmployeeInformation(IContainer container) =>
		container.Column(column =>
		{
			column.Item().Text("Employee Information").Bold().FontSize(12);
			column.Item().Table(table =>
			{
				table.ColumnsDefinition(c => { c.ConstantColumn(150); c.RelativeColumn(); });
				Row(table, "Employee Name:", $"{scorecard.EmployeeFirstName} {scorecard.EmployeeLastName}".Trim());
				Row(table, "Employee ID:", scorecard.EmployeeId.ToString(Culture));
				Row(table, "Position:", scorecard.EmployeePosition ?? "");
				Row(table, "Department/Campaign:", scorecard.DepartmentName ?? "");
				Row(table, "Evaluation Date:", Date(scorecard.EvaluationDate));
				Row(table, "Evaluation Period:", Period());
			});
		});

	private static void Row(TableDescriptor table, string label, string value)
	{
		table.Cell().PaddingVertical(2).Text(label).Bold();
		table.Cell().PaddingVertical(2).Text(value);
	}

	// ---- Comments and Commitments ----

	private void Comments(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("COMMENTS AND COMMITMENTS").Bold().FontSize(12);
			column.Item().Text("Supervisor Comments").Bold();
			// BR-SCR-007: rich text (lists, tables, images) as on screen; legacy plain text prints as before.
			column.Item().Element(c => RichTextPdf.Compose(c, scorecard.SupervisorComments));
			column.Item().PaddingTop(4).Text("Employee Comments and Commitments").Bold();
			column.Item().Text(string.IsNullOrWhiteSpace(scorecard.AgentComments) ? "N/A" : scorecard.AgentComments);
		});

	// ---- Signatures ----

	private void Signatures(IContainer container)
	{
		var supervisor = SignatureOf("supervisor");
		var employee = SignatureOf("employee");
		var supervisorName = scorecard.EvaluatorName ?? supervisor?.SignerName ?? "";
		var employeeName = $"{scorecard.EmployeeFirstName} {scorecard.EmployeeLastName}".Trim();

		container.ShowEntire().Row(row =>
		{
			row.RelativeItem().Element(c => SignatureBlock(c, "Supervisor’s Signature:", supervisor, supervisorName));
			row.ConstantItem(20);
			row.RelativeItem().Element(c => SignatureBlock(c, "Employee’s Signature:", employee, employeeName));
		});
	}

	private ScorecardSignatureDto? SignatureOf(string role) =>
		scorecard.Signatures.FirstOrDefault(s => string.Equals(s.Role, role, StringComparison.OrdinalIgnoreCase));

	private void SignatureBlock(IContainer container, string label, ScorecardSignatureDto? signature, string name) =>
		container.Column(column =>
		{
			column.Item().Text(label).Bold();
			// A missing, empty or undecodable image is a blank line (never an error).
			var image = SignatureImage.Decode(signature?.Signature);
			if (image is not null) _images.Add(image);
			column.Item().Height(50).Width(150).AlignBottom().Element(c =>
			{
				if (image is not null) c.Image(image).FitArea();
			});
			column.Item().BorderTop(0.5f).PaddingTop(2).Text(name);
			column.Item().Text(signature is null ? "" : signature.SignedAt.ToString("MMMM dd, yyyy h:mm tt", Culture));
		});

	// ---- helpers ----

	/// <summary>Kept for the tests that pin the tint rule (FR Minor 2).</summary>
	internal static string? TierColor(string notes) => SummaryReportPdf.TierColor(notes);

	private string Period() => $"{Date(scorecard.PeriodStartDate)} - {Date(scorecard.PeriodEndDate)}";

	private static string Date(DateOnly date) => date.ToString("MMMM dd, yyyy", Culture);

}
