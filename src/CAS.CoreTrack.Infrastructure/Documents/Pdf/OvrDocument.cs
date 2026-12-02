using System.Globalization;
using CAS.CoreTrack.Application.Features.Ovr;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// The OVR PDF, laid out like the old portal's "Ops Violation Report - Template v2" placeholders
/// (OvrViolationReportService.cs: header, violations, offense levels, offense items grouped by level, sanctions, the
/// five write-ups, the Supervisor and Employee signatures). Filled from the report AS SAVED: every violation, item,
/// level and sanction prints the name copied onto the report (BR-OVR-005), "Others" text in brackets (BR-OVR-002), and
/// a signing time is the stored one, never invented. Rich text goes through <see cref="RichTextPdf"/> (Plan 04 SEC H1).
/// </summary>
public sealed class OvrDocument(OvrDocumentModel model) : IDocument, IDisposable
{
	private const float FontSize = 10;
	private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

	private readonly OvrDetailDto _ovr = model.Report;
	private readonly List<Image> _images = [];

	public void Dispose()
	{
		foreach (var image in _images) image.Dispose();
		_images.Clear();
	}

	public DocumentMetadata GetMetadata() => new() { Title = "Ops Violation Report" };

	/// <summary>
	/// SEC H1: the declared image pixels ONE OVR document decodes, shared by its five write-ups: as PIP's document budget
	/// (twice one field's 6 x 2000 x 4000). Past it an image prints <see cref="RichTextPdf.ImageFailed"/>.
	/// </summary>
	internal const long DocumentPixelBudget = 96_000_000;

	public void Compose(IDocumentContainer container)
	{
		var budget = new RichTextPdf.ImageBudget(DocumentPixelBudget);
		container.Page(page =>
		{
			page.Size(PageSizes.A4);
			page.Margin(40);
			page.DefaultTextStyle(x => x.FontSize(FontSize));
			page.Content().Column(column =>
			{
				column.Spacing(10);
				column.Item().AlignCenter().Text("OPS VIOLATION REPORT").Bold().FontSize(16);
				column.Item().Element(Header);
				column.Item().Element(Ticks);
				foreach (var (label, value) in WriteUps(_ovr))
				{
					column.Item().Column(c =>
					{
						c.Spacing(2);
						c.Item().Text(label).Bold();
						c.Item().Element(x => RichTextPdf.Compose(x, value, documentBudget: budget));
					});
				}
				column.Item().Element(Signatures);
			});
		});
	}

	private static void Row(TableDescriptor table, string label, string value)
	{
		table.Cell().PaddingVertical(2).Text(label).Bold();
		table.Cell().PaddingVertical(2).Text(value);
	}

	private void Header(IContainer container) =>
		container.Table(table =>
		{
			table.ColumnsDefinition(c => { c.ConstantColumn(150); c.RelativeColumn(); });
			Row(table, "Reference:", Reference(_ovr.Id));
			Row(table, "Report Date:", Date(_ovr.CreatedAt));
			Row(table, "Employee Name:", _ovr.EmployeeName ?? "");
			Row(table, "Position:", _ovr.PositionTitle ?? "");
			Row(table, "Department:", _ovr.DepartmentName ?? "");
			Row(table, "Team Lead(s):", TeamLeads(_ovr));
			Row(table, "Supervisor:", _ovr.SupervisorName ?? "");
		});

	private void Ticks(IContainer container) =>
		container.Table(table =>
		{
			table.ColumnsDefinition(c => { c.ConstantColumn(150); c.RelativeColumn(); });
			Row(table, "Violation(s):", Violations(_ovr));
			Row(table, "Offense Level(s):", OffenseLevels(_ovr));
			table.Cell().PaddingVertical(2).Text("Policy Violation(s):").Bold();
			table.Cell().PaddingVertical(2).Column(c =>
			{
				foreach (var (level, items) in OffenseItemGroups(_ovr))
					c.Item().Text(text =>
					{
						text.Span(level + ": ").Bold();
						text.Span(items);
					});
			});
			Row(table, "Sanction(s):", Sanctions(_ovr));
		});

	private void Signatures(IContainer container) =>
		container.ShowEntire().Row(row =>
		{
			row.RelativeItem().Element(c => SignatureBlock(c, "Supervisor’s Signature:", SignatureOf(_ovr, OvrSigning.Supervisor)));
			row.ConstantItem(20);
			row.RelativeItem().Element(c => SignatureBlock(c, "Employee’s Signature:", SignatureOf(_ovr, OvrSigning.Employee)));
		});

	private void SignatureBlock(IContainer container, string label, OvrSignatureDto? signature) =>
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
			column.Item().BorderTop(0.5f).PaddingTop(2).Text(signature?.SignerName ?? "");
			column.Item().Text("Date: " + SignedDate(signature));
		});

	// ---- texts and formats pinned by tests ----

	internal static string Reference(int id) => $"OVR-{id.ToString(Culture)}";

	internal static string Date(DateTime date) => date.ToString("MMMM dd, yyyy", Culture);

	internal static string SignedDate(OvrSignatureDto? signature) =>
		signature is null ? "" : signature.SignedAt.ToString("MMMM dd, yyyy h:mm tt", Culture);

	/// <summary>BR-OVR-002: a name, with the "Others" text in brackets when there is one.</summary>
	internal static string Named(string? name, string? specifics) =>
		string.IsNullOrWhiteSpace(specifics) ? name ?? "" : $"{name} ({specifics})";

	internal static string TeamLeads(OvrDetailDto ovr) => string.Join(", ", ovr.TeamLeads.Select(t => t.Name ?? ""));

	internal static string Violations(OvrDetailDto ovr) =>
		string.Join(", ", ovr.Violations.Select(v => Named(v.ViolationName, v.Specifics)).Where(s => s.Length > 0));

	internal static string OffenseLevels(OvrDetailDto ovr) =>
		string.Join(", ", ovr.OffenseLevels.Select(l => l.OffenseLevelName ?? "").Where(s => s.Length > 0));

	/// <summary>The old template's "{SelectedOffenseItems}": one line per level, "Level: item, item".</summary>
	internal static IReadOnlyList<(string Level, string Items)> OffenseItemGroups(OvrDetailDto ovr) =>
		ovr.OffenseItems.GroupBy(i => (i.OffenseLevelId, i.OffenseLevelName))
			.Select(g => (g.Key.OffenseLevelName ?? "", string.Join(", ", g.Select(i => Named(i.OffenseName, i.Specifics)))))
			.ToList();

	internal static string Sanctions(OvrDetailDto ovr) =>
		string.Join(", ", ovr.Sanctions.Select(s => s.SanctionName ?? "").Where(s => s.Length > 0));

	/// <summary>The five write-ups in the old template's order, with the form's labels.</summary>
	internal static IReadOnlyList<(string Label, string? Value)> WriteUps(OvrDetailDto ovr) =>
	[
		("Summary of Discussion", ovr.DiscussionSummary),
		("Summary of Violation", ovr.ViolationSummary),
		("Employee Comments and Commitments", ovr.EmployeeCommentsCommitments),
		("Supervisor Comments and Commitments", ovr.SupervisorCommentsCommitments),
		("Note, Follow-up review plan date(s), etc.", ovr.AdditionalNotes),
	];

	private static OvrSignatureDto? SignatureOf(OvrDetailDto ovr, string role) =>
		ovr.Signatures.FirstOrDefault(s => string.Equals(s.Role, role, StringComparison.OrdinalIgnoreCase));
}
