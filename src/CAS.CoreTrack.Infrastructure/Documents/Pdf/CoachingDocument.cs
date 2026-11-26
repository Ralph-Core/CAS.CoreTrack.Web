using System.Globalization;
using CAS.CoreTrack.Application.Features.Coaching;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// The coaching log PDF, laid out like the old portal's "OPS F002 2025 OPS Follow Through Coaching Template": the
/// employee block, the ticked checklists, Concern / Issue / Incident with Supervisor Notes, both signatures and the
/// employee's response on a page of its own. Filled from the STORED log only (BR-CCH-004, BR-CCH-005): ticks are
/// printed as recorded, retired items included, and the coaching date is the server save date (BR-CCH-003).
/// Rich text goes through <see cref="RichTextPdf"/>. The coached employee (an Agent) writes the response and the
/// commitment, so its render bounds matter here (Plan 04 SEC H1): a value the PDF's check refuses prints as bounded
/// plain text (at most <see cref="RichTextPdf.FallbackMaxLength"/> characters, whitespace runs collapsed), never as the
/// stored string, and the HTML path keeps at most <see cref="RichTextPdf.MaxWhitespaceRun"/> characters of a whitespace
/// run. Checklist "Others" text is plain text of at most 4,000 characters.
/// </summary>
public sealed class CoachingDocument(CoachingDocumentModel model) : IDocument, IDisposable
{
	private const float FontSize = 10;
	private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

	private readonly CoachingDetailDto _log = model.Log;
	private readonly List<Image> _images = [];

	public void Dispose()
	{
		foreach (var image in _images) image.Dispose();
		_images.Clear();
	}

	public DocumentMetadata GetMetadata() => new() { Title = "OPS Employee Coaching Form" };

	public void Compose(IDocumentContainer container) =>
		container.Page(page =>
		{
			page.Size(PageSizes.A4);
			page.Margin(40);
			page.DefaultTextStyle(x => x.FontSize(FontSize));
			page.Content().Column(column =>
			{
				column.Spacing(10);
				column.Item().AlignCenter().Text("OPS EMPLOYEE COACHING FORM").Bold().FontSize(16);
				column.Item().Element(EmployeeInformation);
				column.Item().Element(Checklists);
				column.Item().Element(Concerns);
				if (HasMigratedPlan) column.Item().Element(MigratedPlan);
				column.Item().Element(Notes);
				column.Item().Element(Attachments);
				column.Item().Element(Signatures);
				column.Item().PageBreak();
				column.Item().Element(Response);
			});
		});

	// ---- Employee ----

	private void EmployeeInformation(IContainer container) =>
		container.Table(table =>
		{
			table.ColumnsDefinition(c => { c.ConstantColumn(150); c.RelativeColumn(); });
			Row(table, "Employee Name:", EmployeeName());
			Row(table, "Position:", _log.EmployeePosition ?? "");
			Row(table, "Department/Campaign:", _log.DepartmentName ?? "");
			Row(table, "Supervisor:", _log.SupervisorName ?? "");
			Row(table, "Coaching Date:", CoachingDate(_log.CoachingDate));
		});

	private static void Row(TableDescriptor table, string label, string value)
	{
		table.Cell().PaddingVertical(2).Text(label).Bold();
		table.Cell().PaddingVertical(2).Text(value);
	}

	// ---- Checklists: what the log ticked, as recorded ----

	private void Checklists(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(6);
			column.Item().Text("COACHING CHECKLIST").Bold().FontSize(12);
			var any = false;
			foreach (var category in _log.Checklist)
			{
				var lines = TickedLines(category);
				if (lines.Count == 0) continue;
				any = true;
				column.Item().Column(c =>
				{
					c.Item().Text(category.Name.ToUpperInvariant()).Bold();
					foreach (var line in lines) c.Item().PaddingLeft(10).Text(line);
				});
			}
			if (!any) column.Item().Text(NoTicks).Italic();
		});

	/// <summary>
	/// BR-CCH-005: one line per ticked item, retired ones included, as recorded. BR-CCH-002: an "Others" item prints its
	/// text. Unticked items are not printed, so a later change in the settings cannot change a signed log.
	/// </summary>
	internal static IReadOnlyList<string> TickedLines(CoachingChecklistCategoryDto category) =>
		category.Items.Where(i => i.IsTicked).Select(Line).ToList();

	internal static string Line(CoachingChecklistItemDto item) =>
		item.RequiresExplanation
			? $"[X] {item.Name}: {item.Specifics?.Trim()}".TrimEnd()
			: $"[X] {item.Name}";

	// ---- Concern / Issue / Incident, Supervisor Notes ----

	private void Concerns(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("CONCERN / ISSUE / INCIDENT").Bold().FontSize(12);
			column.Item().Text("Describe performance concerns or issues (be specific and include dates and examples).").Italic();
			column.Item().Element(c => RichTextPdf.Compose(c, _log.PerfConcerns));
		});

	/// <summary>Ruling R6: migrated Start / Stop / Continue Doing print only when a log has text in them.</summary>
	internal bool HasMigratedPlan => MigratedPlanHeadings.Count > 0;

	internal IReadOnlyList<string> MigratedPlanHeadings =>
		new[] { (StartHeading, _log.StartDoing), (StopHeading, _log.StopDoing), (ContinueHeading, _log.ContinueDoing) }
			.Where(p => !string.IsNullOrWhiteSpace(p.Item2)).Select(p => p.Item1).ToList();

	private void MigratedPlan(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			Plan(column, StartHeading, _log.StartDoing);
			Plan(column, StopHeading, _log.StopDoing);
			Plan(column, ContinueHeading, _log.ContinueDoing);
		});

	private static void Plan(ColumnDescriptor column, string heading, string? text)
	{
		if (string.IsNullOrWhiteSpace(text)) return;
		column.Item().Text(heading).Bold();
		column.Item().Element(c => RichTextPdf.Compose(c, text));
	}

	private void Notes(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(4);
			column.Item().Text("Note follow-up review plan date(s), etc.").Italic();
			column.Item().Text("Supervisor Notes:").Bold();
			column.Item().Element(c => RichTextPdf.Compose(c, _log.SupervisorNotes));
		});

	// ---- Supporting documents: names only; each downloads on its own route ----

	private void Attachments(IContainer container)
	{
		var names = AttachmentNames;
		if (names.Count == 0) return;
		container.Column(column =>
		{
			column.Spacing(2);
			column.Item().Text("Supporting Documents:").Bold();
			foreach (var name in names) column.Item().PaddingLeft(10).Text(name);
		});
	}

	/// <summary>Live attachments by original name, then a migrated log's display-only old name (ruling R4).</summary>
	internal IReadOnlyList<string> AttachmentNames =>
		_log.Attachments.Select(a => a.FileName)
			.Concat(string.IsNullOrWhiteSpace(_log.MigratedAttachmentFileName) ? [] : [_log.MigratedAttachmentFileName!])
			.ToList();

	// ---- Signatures ----

	private void Signatures(IContainer container)
	{
		var supervisor = SignatureOf("supervisor");
		var employee = SignatureOf("employee");
		var supervisorName = _log.SupervisorName ?? supervisor?.SignerName ?? "";

		container.ShowEntire().Column(column =>
		{
			column.Spacing(6);
			column.Item().Row(row =>
			{
				row.RelativeItem().Element(c => SignatureBlock(c, "Employee’s Signature:", employee, EmployeeName()));
				row.ConstantItem(20);
				row.RelativeItem().Element(c => SignatureBlock(c, "Supervisor’s Signature:", supervisor, supervisorName));
			});
			column.Item().Text(SignatureNote).FontSize(8).Italic();
		});
	}

	private CoachingSignatureDto? SignatureOf(string role) =>
		_log.Signatures.FirstOrDefault(s => string.Equals(s.Role, role, StringComparison.OrdinalIgnoreCase));

	private void SignatureBlock(IContainer container, string label, CoachingSignatureDto? signature, string name) =>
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

	// ---- Employee Response (the reverse side of the old form) ----

	private void Response(IContainer container) =>
		container.Column(column =>
		{
			column.Spacing(6);
			column.Item().Text("EMPLOYEE RESPONSE").Bold().FontSize(12);
			column.Item().Element(c => RichTextPdf.Compose(c, _log.EmployeeResponse, ResponsePending));
			column.Item().PaddingTop(4).Text("Employee Commitment").Bold();
			column.Item().Element(c => RichTextPdf.Compose(c, _log.EmployeeCommitment, ResponsePending));
			column.Item().PaddingTop(10).Element(c => SignatureBlock(c, "Employee’s Signature:", SignatureOf("employee"), EmployeeName()));
		});

	// Texts and formats pinned by tests.
	internal const string StartHeading = "START DOING:";
	internal const string StopHeading = "STOP DOING:";
	internal const string ContinueHeading = "CONTINUE DOING:";
	internal const string NoTicks = "No checklist items were ticked.";
	internal const string ResponsePending = "Awaiting the employee's response.";
	internal const string SignatureNote =
		"Note: Employee’s signature indicates that this information has been discussed with the employee. " +
		"It also acknowledges receipt of a copy of the coaching record.";

	internal static string CoachingDate(DateTime date) => date.ToString("MMMM dd, yyyy", Culture);

	internal static string SignedDate(CoachingSignatureDto? signature) =>
		signature is null ? "" : signature.SignedAt.ToString("MMMM dd, yyyy h:mm tt", Culture);

	private string EmployeeName() =>
		string.IsNullOrWhiteSpace(_log.EmployeeFirstName) && string.IsNullOrWhiteSpace(_log.EmployeeLastName)
			? _log.EmployeeName ?? ""
			: $"{_log.EmployeeFirstName} {_log.EmployeeLastName}".Trim();
}
