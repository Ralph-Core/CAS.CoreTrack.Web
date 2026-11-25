using System.Globalization;
using System.Text.RegularExpressions;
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
public sealed partial class ScorecardDocument(ScorecardDetailDto scorecard) : IDocument, IDisposable
{
	private const float FontSize = 10;
	private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
	private static readonly string Header = "#F0F0F0";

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
	internal bool HasSfr3Section => scorecard.SummaryReport.ShowSfr3Metrics || scorecard.SummaryReport.ShowSfr3Aggregates;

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
				column.Item().Element(EvaluationSummary);
				if (HasSfr3Section) column.Item().Element(Sfr3Report);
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

	// ---- Evaluation Summary Report ----

	private void EvaluationSummary(IContainer container) =>
		container.Column(column =>
		{
			var summary = scorecard.SummaryReport;
			column.Spacing(6);
			column.Item().Text("EVALUATION SUMMARY REPORT").Bold().FontSize(12);
			column.Item().Row(row =>
			{
				row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten1).Padding(6).Column(c =>
				{
					c.Item().AlignCenter().Text("Absences").Bold();
					c.Item().AlignCenter().Text(summary.AbsenceCount.ToString(Culture));
				});
				row.ConstantItem(10);
				row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten1).Padding(6).Column(c =>
				{
					c.Item().AlignCenter().Text("Lates").Bold();
					c.Item().AlignCenter().Text(summary.LateCount.ToString(Culture));
				});
			});

			column.Item().Text("Attendance List").Bold();
			column.Item().Text($"{Period()} attendance and absence records.").Italic();
			column.Item().Table(table =>
			{
				table.ColumnsDefinition(c =>
				{
					c.RelativeColumn(2);
					c.RelativeColumn(3);
					c.RelativeColumn(3);
					c.RelativeColumn(2);
					c.RelativeColumn(2);
					c.RelativeColumn(2);
				});
				table.Header(h =>
				{
					foreach (var title in new[] { "Shift Date", "Shift Start", "Shift End", "Late", "Undertime", "Tag" })
						HeaderCell(h.Cell(), title);
				});
				foreach (var a in summary.Attendance)
				{
					BodyCell(table.Cell(), a.ShiftDate.ToString("MM/dd/yyyy", Culture));
					BodyCell(table.Cell(), a.ShiftStart?.ToString("MM/dd/yyyy hh:mm tt", Culture) ?? "");
					BodyCell(table.Cell(), a.ShiftEnd?.ToString("MM/dd/yyyy hh:mm tt", Culture) ?? "");
					BodyCell(table.Cell(), a.Late?.ToString() ?? "-");
					BodyCell(table.Cell(), a.Undertime?.ToString() ?? "-");
					BodyCell(table.Cell(), string.IsNullOrEmpty(a.AttendanceRemarks) ? "-" : a.AttendanceRemarks);
				}
			});
		});

	// ---- SFR3 Metrics Report ----

	private void Sfr3Report(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("SFR3 METRICS REPORT").Bold().FontSize(12);
			var summary = scorecard.SummaryReport;

			if (summary.ShowSfr3Metrics)
			{
				column.Item().Text("SFR3 Performance Metrics").Bold();
				column.Item().Text($"Performance metrics over the evaluation period {Period()}").Italic();
				if (summary.Sfr3Metrics.Count == 0)
					column.Item().Text("No available report — SFR3 performance metrics have not been recorded for this evaluation period yet.")
						.Italic().FontColor(Colors.Grey.Medium);
				else
					column.Item().Element(c => MetricsTable(c, summary.Sfr3Metrics));
			}

			if (summary.ShowSfr3Aggregates)
			{
				column.Item().PaddingTop(6).Text("SFR3 Scorecard Aggregate").Bold();
				column.Item().Text($"Scorecard aggregate over the evaluation period {Period()}").Italic();
				if (summary.Sfr3Aggregates.Count == 0)
					column.Item().Text("No available report — the SFR3 scorecard aggregate has not been recorded for this evaluation period yet.")
						.Italic().FontColor(Colors.Grey.Medium);
				else
					column.Item().Element(c => AggregateTable(c, summary.Sfr3Aggregates));
			}
		});

	private static void MetricsTable(IContainer container, IReadOnlyList<ScorecardScoreDto> rows)
	{
		// Same column rules as the old helper: PPH/Points/Hours when the notes carry them, the three win
		// rates when they carry those, always Start of Period, Score and Notes.
		var sample = rows.FirstOrDefault(r => !string.IsNullOrEmpty(r.Notes))?.Notes ?? "";
		var pph = PphRegex().IsMatch(sample) || PointsRegex().IsMatch(sample);
		var winRate = TotalWinRegex().IsMatch(sample) || FairSignRegex().IsMatch(sample);

		var titles = new List<string> { "Start of Period", "Score" };
		if (pph) titles.AddRange(["PPH", "Points", "Hours"]);
		if (winRate) titles.AddRange(["Total Win Rate", "Fair Sign Rate", "Move In Success"]);
		titles.Add("Notes");

		container.Table(table =>
		{
			table.ColumnsDefinition(c =>
			{
				foreach (var title in titles)
					if (title == "Notes") c.RelativeColumn(3); else c.RelativeColumn();
			});
			table.Header(h =>
			{
				foreach (var title in titles) HeaderCell(h.Cell(), title);
			});
			foreach (var row in rows)
			{
				var notes = row.Notes ?? "";
				var fill = TierColor(notes);
				BodyCell(table.Cell(), row.PeriodStartDate.ToString("MM/dd/yyyy", Culture), fill);
				BodyCell(table.Cell(), row.PerformanceScore?.ToString("0.00", Culture) ?? "-", fill);
				if (pph)
				{
					BodyCell(table.Cell(), Capture(PphRegex(), notes), fill);
					BodyCell(table.Cell(), Capture(PointsRegex(), notes), fill);
					BodyCell(table.Cell(), Capture(HoursRegex(), notes), fill);
				}
				if (winRate)
				{
					BodyCell(table.Cell(), Capture(TotalWinValueRegex(), notes), fill);
					BodyCell(table.Cell(), Capture(FairSignValueRegex(), notes), fill);
					BodyCell(table.Cell(), Capture(MoveInRegex(), notes), fill);
				}
				table.Cell().Background(fill ?? Colors.White).Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).Text(notes);
			}
		});
	}

	private static void AggregateTable(IContainer container, IReadOnlyList<ScorecardScoreDto> rows) =>
		container.Table(table =>
		{
			table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
			table.Header(h =>
			{
				foreach (var title in new[] { "Month", "Performance Score", "Scorecard Cadence", "Color" })
					HeaderCell(h.Cell(), title);
			});
			foreach (var row in rows)
			{
				var fill = AggregateColor(row.Color);
				BodyCell(table.Cell(), row.PeriodStartDate.ToString("MMM yyyy", Culture), fill);
				BodyCell(table.Cell(), row.PerformanceScore?.ToString("0.00", Culture) ?? "-", fill);
				BodyCell(table.Cell(), string.IsNullOrWhiteSpace(row.Cadence) ? "-" : row.Cadence, fill);
				BodyCell(table.Cell(), string.IsNullOrWhiteSpace(row.Color) ? "-" : row.Color, fill);
			}
		});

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

	private string Period() => $"{Date(scorecard.PeriodStartDate)} - {Date(scorecard.PeriodEndDate)}";

	private static string Date(DateOnly date) => date.ToString("MMMM dd, yyyy", Culture);

	private static void HeaderCell(IContainer cell, string text) =>
		cell.Background(Header).Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).AlignCenter().Text(text).Bold();

	private static void BodyCell(IContainer cell, string text, string? fill = null) =>
		cell.Background(fill ?? Colors.White).Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).AlignCenter().Text(text);

	private static string Capture(Regex regex, string notes)
	{
		var match = regex.Match(notes);
		return match.Success ? match.Groups[1].Value : "-";
	}

	// Row tint from "Tier: Green" style notes (old GetTierColorFromNotes); null = no tint. FR Minor 2: the
	// "tier" prefix is required, as in the client (sfr3.ts metricTone), so "entered" is not red.
	internal static string? TierColor(string notes) =>
		TierRegex().Match(notes) is { Success: true } m ? Tint(m.Groups[1].Value) : null;

	private static string? AggregateColor(string? color) =>
		string.IsNullOrWhiteSpace(color) ? null : Tint(color.Trim());

	private static string? Tint(string name) => name.ToLowerInvariant() switch
	{
		"green" => "#F0FDF4",
		"yellow" => "#FFFBEB",
		"red" => "#FEF2F2",
		"grey" or "gray" => "#F3F4F6",
		_ => null,
	};

	[GeneratedRegex(@"PPH:\s*([0-9.]+)", RegexOptions.IgnoreCase)] private static partial Regex PphRegex();
	[GeneratedRegex(@"Points:\s*([0-9.]+)", RegexOptions.IgnoreCase)] private static partial Regex PointsRegex();
	[GeneratedRegex(@"Hours:\s*([0-9.]+)", RegexOptions.IgnoreCase)] private static partial Regex HoursRegex();
	[GeneratedRegex(@"Total Win Rate", RegexOptions.IgnoreCase)] private static partial Regex TotalWinRegex();
	[GeneratedRegex(@"Fair Sign Rate", RegexOptions.IgnoreCase)] private static partial Regex FairSignRegex();
	[GeneratedRegex(@"Total Win Rate\s*=\s*([0-9.]+%?)", RegexOptions.IgnoreCase)] private static partial Regex TotalWinValueRegex();
	[GeneratedRegex(@"Fair Sign Rate\s*=\s*([0-9.]+%?)", RegexOptions.IgnoreCase)] private static partial Regex FairSignValueRegex();
	[GeneratedRegex(@"Move In Success\s*=\s*([0-9.]+%?)", RegexOptions.IgnoreCase)] private static partial Regex MoveInRegex();
	[GeneratedRegex(@"tier[:\-\s]*\s*(red|green|yellow)", RegexOptions.IgnoreCase)] private static partial Regex TierRegex();
}
