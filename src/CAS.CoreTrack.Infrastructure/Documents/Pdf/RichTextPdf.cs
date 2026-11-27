using System.Net;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using CAS.CoreTrack.Application.Common.Images;
using CAS.CoreTrack.Application.Common.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using IElement = AngleSharp.Dom.IElement;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// Draws a stored rich-text comment (BR-SCR-007, spec §5) into a PDF: p, strong/b, em/i, u, ol/ul &gt; li, table,
/// img and a (its text); anything else prints its text. A value that is not HTML by the legacy rule prints as plain
/// text, exactly as before rich text existed.
/// </summary>
/// <remarks>
/// <para>
/// R12: HTML is parsed only when it also passes <see cref="RichText.PreCheck"/> (the editor's grammar and the size,
/// depth and tag caps). Every comment saved since Task 4 passed it; migrated and legacy rows never did. A value that
/// fails it never reaches the parser and is never printed as stored (Plan 04 SEC H1, R21): it prints as
/// <see cref="Fallback"/>, its words without tags, each whitespace run as one space, at most
/// <see cref="FallbackMaxLength"/> characters. A value the service accepted can be far longer than its visible text
/// (a run of no-break spaces counts as one character but is stored as <c>&amp;nbsp;</c> each), and QuestPDF lays out
/// a long unbreakable run in quadratic time: <c>&lt;p&gt;a</c> + 1.6 M no-break spaces printed as stored took over 9
/// minutes. For the same reason the HTML path keeps at most <see cref="MaxWhitespaceRun"/> characters of a whitespace
/// run (<see cref="Collapse"/>). Legacy plain text that passes the check still prints as stored.
/// </para>
/// <para>
/// The work is in two phases. <see cref="Convert(string, Size, Func{byte[], IDisposable})"/> parses the HTML,
/// validates each image (data URL, at most 1 MB, declared size, a trial decode) and sizes it; anything it throws
/// makes the comment print as its text. Drawing the converted
/// blocks then cannot fail: every image box is at most one page high and is placed with an exact height, so it moves
/// to the next page whole instead of being squeezed or split, and QuestPDF never meets an item larger than a page.
/// </para>
/// </remarks>
internal static class RichTextPdf
{
	/// <summary>The line drawn where an image cannot be shown.</summary>
	internal const string ImageFailed = "[image could not be shown]";

	/// <summary>A browser shows one CSS pixel as 0.75 pt (96 dpi), so an image keeps its on-screen size.</summary>
	private const float PointsPerPixel = 0.75f;

	private const float ListIndent = 12;
	private const float MarkerWidth = 20;
	private const float MarkerGap = 4;
	private const float CellPadding = 3;
	private const float CellBorder = 0.5f;

	/// <summary>Narrower table columns than this print the table as text lines instead (no unplaceable cell).</summary>
	private const float MinColumnWidth = 30;

	/// <summary>Kept free under the tallest image for a table cell's padding and borders on a fresh page.</summary>
	private const float PageReserve = 24;

	/// <summary>The content area of an A4 page with the documents' 40 pt margin.</summary>
	internal static readonly Size A4Content = new(PageSizes.A4.Width - 80, PageSizes.A4.Height - 80);

	// R12: the sanitiser guard's caps (10,000,000 characters, depth 100, 5,000 tags) and the Scorecard values for the
	// rest. PreCheck reads only the first three; only null versus non-null of its answer matters here.
	private static readonly RichTextLimits Limits = new(
		MaxTextLength: 4000, MaxImages: 6, MaxImageBytes: 1_048_576, MaxImageWidth: 2000, MaxImageHeight: 4000,
		MaxTables: 10, MaxCells: 600, MaxTotalLength: 10_000_000, MaxNestingDepth: 100, MaxTags: 5000);

	private static readonly RichTextMessages Refused = new("x", "x", "x", "x", "x", "x", "x", "x");

	/// <summary>
	/// SEC H1 (Plan 04): the most characters <see cref="Fallback"/> prints, the visible-text limit of every rich field
	/// (<see cref="RichTextLimits.MaxTextLength"/>, BR-SCR-007); a longer text ends with <see cref="FallbackCut"/>.
	/// </summary>
	internal const int FallbackMaxLength = 4000;

	/// <summary>Ends a fallback text cut at <see cref="FallbackMaxLength"/> (ASCII, so every font has it).</summary>
	internal const string FallbackCut = " [...]";

	/// <summary>
	/// SEC H1 (Plan 04): the most characters of one whitespace run the HTML path keeps. The sanitiser counts a
	/// whitespace run as one visible character, so a field within its 4,000-character limit can hold about a million
	/// no-break spaces that still pass the check above; a browser shows them all, the PDF this many.
	/// </summary>
	internal const int MaxWhitespaceRun = 16;

	/// <summary>
	/// Every image is decoded and held until the PDF is written. Saved comments carry at most 6 images of at most
	/// 2000 x 4000; an unchecked row could carry hundreds, so images past this many declared pixels print as
	/// <see cref="ImageFailed"/> instead of being decoded.
	/// </summary>
	private const long PixelBudget = 6L * 2000 * 4000;

	/// <summary>
	/// Draws <paramref name="stored"/> into <paramref name="container"/> on an A4 page with 40 pt margins.
	/// <paramref name="documentBudget"/>, when given, is shared by every field of one document (SEC H1, Plan 05): an
	/// image is shown only while it fits both this field's budget and the document's. Without it a field has only its
	/// own budget, as before.
	/// </summary>
	public static void Compose(IContainer container, string? stored, string emptyText = "N/A", ImageBudget? documentBudget = null) =>
		Compose(container, stored, emptyText, A4Content, documentBudget);

	/// <summary>
	/// Draws <paramref name="stored"/>. <paramref name="content"/> is the page's content area: images are sized to its
	/// width and to one page's height. Never throws for any stored value.
	/// </summary>
	internal static void Compose(IContainer container, string? stored, string emptyText, Size content,
		ImageBudget? documentBudget = null)
	{
		if (string.IsNullOrWhiteSpace(stored))
		{
			container.Text(emptyText);
			return;
		}

		if (!RendersAsHtml(stored))
		{
			// Legacy plain text inside the caps prints as stored; whatever the check refuses prints bounded (SEC H1).
			container.Text(PrintsAsStored(stored) ? stored : Fallback(stored));
			return;
		}

		List<Block> blocks;
		try
		{
			blocks = Convert(stored, content, documentBudget);
		}
		catch (Exception)
		{
			// Spec §5: a conversion failure still produces a PDF, with the comment's words (bounded, SEC H1).
			container.Text(Fallback(stored));
			return;
		}

		container.Column(column => Draw(column, blocks));
	}

	/// <summary>R12: HTML by the legacy rule AND inside the editor's grammar and caps; only then is it parsed.</summary>
	internal static bool RendersAsHtml(string? stored) =>
		!string.IsNullOrWhiteSpace(stored) && RichText.IsHtml(stored) && RichText.PreCheck(stored, Limits, Refused) is null;

	/// <summary>Legacy plain text (not HTML by the legacy rule) inside the same caps: printed exactly as stored.</summary>
	internal static bool PrintsAsStored(string? stored) =>
		!string.IsNullOrWhiteSpace(stored) && !RichText.IsHtml(stored) && RichText.PreCheck(stored, Limits, Refused) is null;

	/// <summary>
	/// SEC H1 (Plan 04, R21): what a value the check refuses prints as, never the stored string. HTML by the legacy rule
	/// gives its words (<see cref="TextOf"/>), plain text itself; then every whitespace run (no-break and other Unicode
	/// spaces included) is one space, blank lines are dropped, and the text is cut after
	/// <see cref="FallbackMaxLength"/> characters, ending with <see cref="FallbackCut"/>. Linear in the stored length.
	/// </summary>
	internal static string Fallback(string stored)
	{
		var text = RichText.IsHtml(stored) ? TextOf(stored) : stored;
		var sb = new StringBuilder(Math.Min(text.Length, FallbackMaxLength + 1));
		var space = false;
		foreach (var c in text)
		{
			if (sb.Length > FallbackMaxLength) break;

			if (c is '\n' or '\r')
			{
				// A line break ends the line: no trailing space and no blank line.
				if (sb.Length > 0 && sb[^1] == ' ') sb.Length--;
				if (sb.Length > 0 && sb[^1] != '\n') sb.Append('\n');
				space = false;
			}
			else if (char.IsWhiteSpace(c))
			{
				space = true;
			}
			else
			{
				if (space && sb.Length > 0 && sb[^1] != '\n') sb.Append(' ');
				sb.Append(c);
				space = false;
			}
		}

		if (sb.Length > 0 && sb[^1] == '\n') sb.Length--;
		if (sb.Length <= FallbackMaxLength) return sb.ToString();

		// Never split a surrogate pair at the cut.
		var cut = char.IsHighSurrogate(sb[FallbackMaxLength - 1]) ? FallbackMaxLength - 1 : FallbackMaxLength;
		return sb.ToString(0, cut).TrimEnd() + FallbackCut;
	}

	/// <summary>
	/// The box an image of <paramref name="pixelWidth"/> x <paramref name="pixelHeight"/> pixels is drawn in: its
	/// on-screen size (never enlarged), narrowed to <paramref name="maxWidth"/>, then shortened to
	/// <paramref name="maxHeight"/>, keeping the aspect ratio.
	/// </summary>
	internal static (float Width, float Height) ImageBox(int pixelWidth, int pixelHeight, float maxWidth, float maxHeight)
	{
		var width = pixelWidth * PointsPerPixel;
		var height = pixelHeight * PointsPerPixel;
		if (width > maxWidth)
		{
			height *= maxWidth / width;
			width = maxWidth;
		}

		if (height > maxHeight)
		{
			width *= maxHeight / height;
			height = maxHeight;
		}

		return (width, height);
	}

	/// <summary>
	/// The words of <paramref name="html"/> without parsing it: tags removed (paragraph, line, item and row ends become
	/// line breaks, cell ends a space), entities decoded, blank lines dropped. The fallback when conversion fails.
	/// </summary>
	internal static string TextOf(string html)
	{
		var sb = new StringBuilder(html.Length);
		var i = 0;
		while (i < html.Length)
		{
			var lt = html.IndexOf('<', i);
			if (lt < 0)
			{
				sb.Append(html, i, html.Length - i);
				break;
			}

			sb.Append(html, i, lt - i);
			var gt = html.IndexOf('>', lt + 1);
			if (gt < 0) break;

			var tag = html.AsSpan(lt + 1, gt - lt - 1);
			if (tag.StartsWith("/p") || tag.StartsWith("br") || tag.StartsWith("/li") || tag.StartsWith("/tr")) sb.Append('\n');
			else if (tag.StartsWith("/td") || tag.StartsWith("/th")) sb.Append(' ');
			i = gt + 1;
		}

		var lines = WebUtility.HtmlDecode(sb.ToString())
			.Split('\n')
			.Select(line => line.Trim())
			.Where(line => line.Length > 0);
		return string.Join('\n', lines);
	}

	// ---- phase 1: HTML to blocks (may throw; the caller falls back to text) ----

	internal abstract record Block;

	internal sealed record Paragraph(IReadOnlyList<Run> Runs) : Block;

	/// <summary>
	/// <see cref="Bytes"/> is null when the image cannot be shown; <see cref="DrawImage"/> draws such a picture as the
	/// <see cref="ImageFailed"/> line.
	/// </summary>
	internal sealed record Picture(byte[]? Bytes, float Width, float Height) : Block
	{
		public bool CannotBeShown => Bytes is null;
	}

	internal sealed record ListBlock(bool Ordered, IReadOnlyList<IReadOnlyList<Block>> Items) : Block;

	internal sealed record TableBlock(int Columns, IReadOnlyList<IReadOnlyList<Cell>> Rows) : Block;

	internal sealed record Cell(IReadOnlyList<Block> Content);

	internal sealed record Run(string Text, Style Style);

	internal readonly record struct Style(bool Bold, bool Italic, bool Underline);

	/// <summary>
	/// SEC H1 (Plan 05): declared pixels several fields of ONE document may decode together. The per-field budget bounds
	/// a single field; a document with many rich fields (a PIP: 20 issues of two fields plus six notes per check-in)
	/// passes one of these to every <see cref="Compose(IContainer, string?, string, ImageBudget?)"/> call, so the whole
	/// document decodes at most this many pixels; an image past it prints <see cref="ImageFailed"/>. Create one per
	/// document render: it is used up as fields are composed.
	/// </summary>
	internal sealed class ImageBudget(long pixels)
	{
		public long Remaining { get; private set; } = pixels;

		internal void Take(long pixels) => Remaining -= pixels;
	}

	/// <summary>
	/// One conversion's settings and running pixel budget (this field's), plus the document's shared budget when the
	/// caller gave one. <see cref="Decode"/> is the trial decoder.
	/// </summary>
	private sealed class Context(float maxHeight, Func<byte[], IDisposable> decode, ImageBudget? document)
	{
		public float MaxHeight { get; } = maxHeight;
		public Func<byte[], IDisposable> Decode { get; } = decode;
		public long Pixels { get; set; } = PixelBudget;
		public ImageBudget? Document { get; } = document;

		/// <summary>The image fits this field's budget and, when there is one, the document's.</summary>
		public bool Fits(long pixels) => pixels <= Pixels && (Document is null || pixels <= Document.Remaining);

		public void Take(long pixels)
		{
			Pixels -= pixels;
			Document?.Take(pixels);
		}
	}

	private static List<Block> Convert(string html, Size content, ImageBudget? documentBudget) =>
		Convert(html, content, bytes => QuestPDF.Infrastructure.Image.FromBinaryData(bytes), documentBudget);

	/// <summary>
	/// The blocks <paramref name="html"/> is drawn from. <paramref name="decode"/> is the trial image decoder; tests pass
	/// one that records whether it ran. <paramref name="documentBudget"/> is the document's shared budget, if any.
	/// </summary>
	internal static List<Block> Convert(string html, Size content, Func<byte[], IDisposable> decode,
		ImageBudget? documentBudget = null)
	{
		var parser = new HtmlParser();
		using var document = parser.ParseDocument("<!doctype html><html><body>" + html);
		var context = new Context(Math.Max(1, content.Height - PageReserve), decode, documentBudget);
		var blocks = new List<Block>();
		BlockFlow(document.Body!.ChildNodes, content.Width, context, blocks);
		return blocks;
	}

	/// <summary>Block content (the top level): p, ol, ul, table, img; anything else is gathered as inline content.</summary>
	private static void BlockFlow(INodeList nodes, float width, Context context, List<Block> output)
	{
		var pending = new List<INode>();
		foreach (var node in nodes)
		{
			var name = (node as IElement)?.LocalName;
			if (name is "p" or "ol" or "ul" or "table")
			{
				Flush();
				if (name == "p") InlineFlow(node.ChildNodes, default, width, context, output);
				else if (name == "table") output.Add(Table((IElement)node, width, context));
				else output.Add(List((IElement)node, width, context));
			}
			else if (node is IText text && string.IsNullOrWhiteSpace(text.Data) && pending.Count == 0)
			{
				// Whitespace between blocks is formatting, not content.
			}
			else
			{
				pending.Add(node);
			}
		}

		Flush();

		void Flush()
		{
			if (pending.Count == 0) return;
			InlineFlow(pending, default, width, context, output);
			pending.Clear();
		}
	}

	private static ListBlock List(IElement list, float width, Context context)
	{
		var itemWidth = Math.Max(1, width - ListIndent - MarkerWidth - MarkerGap);
		var items = new List<IReadOnlyList<Block>>();
		foreach (var li in list.Children)
		{
			var blocks = new List<Block>();
			InlineFlow(li.ChildNodes, default, itemWidth, context, blocks);
			items.Add(blocks);
		}

		return new ListBlock(list.LocalName == "ol", items);
	}

	private static Block Table(IElement table, float width, Context context)
	{
		// The grammar allows table > thead|tbody > tr > td|th and no table inside a cell.
		var rows = table.Children.SelectMany(section => section.Children).Where(e => e.LocalName == "tr").ToList();
		var columns = Math.Max(1, rows.Count == 0 ? 1 : rows.Max(r => r.Children.Length));
		var columnWidth = width / columns;

		if (columnWidth < MinColumnWidth)
		{
			// Too many columns to place a readable cell: each row prints as one line, cells separated by " | ", and the
			// row's images follow its line in document order, checked and budgeted like any other image (spec
			// anti-goal: a screenshot never vanishes from the PDF).
			var lineWidth = Math.Max(1, width - 2 * CellPadding - 2 * CellBorder);
			var lines = new List<IReadOnlyList<Cell>>();
			foreach (var row in rows)
			{
				var cells = row.Children.Select(c => Collapse(c.TextContent).Trim());
				var content = new List<Block> { new Paragraph([new Run(string.Join(" | ", cells), default)]) };
				foreach (var img in row.QuerySelectorAll("img")) content.Add(Image(img.GetAttribute("src"), lineWidth, context));
				lines.Add([new Cell(content)]);
			}

			return new TableBlock(1, lines);
		}

		var cellWidth = Math.Max(1, columnWidth - 2 * CellPadding - 2 * CellBorder);
		var result = new List<IReadOnlyList<Cell>>();
		foreach (var row in rows)
		{
			var cells = new List<Cell>();
			foreach (var cell in row.Children)
			{
				var blocks = new List<Block>();
				InlineFlow(cell.ChildNodes, new Style(Bold: cell.LocalName == "th", false, false), cellWidth, context, blocks);
				cells.Add(new Cell(blocks));
			}

			// Short rows are padded with empty cells so every row has the table's width.
			while (cells.Count < columns) cells.Add(new Cell([]));
			result.Add(cells);
		}

		return new TableBlock(columns, result);
	}

	/// <summary>
	/// Inline content (a paragraph, list item or cell): text runs with their style, br as a line break. An image ends
	/// the text before it and becomes its own block. An empty flow is one blank line, as the editor's <c>&lt;p&gt;&lt;br&gt;&lt;/p&gt;</c>.
	/// </summary>
	private static void InlineFlow(IEnumerable<INode> nodes, Style style, float width, Context context, List<Block> output)
	{
		var runs = new List<Run>();
		var emitted = false;
		foreach (var node in nodes) Walk(node, style);
		if (runs.Count > 0 || !emitted) EndText(final: true);

		void Walk(INode node, Style current)
		{
			switch (node)
			{
				case IText text:
					Append(Collapse(text.Data), current);
					return;
				case IElement element:
					switch (element.LocalName)
					{
						case "br":
							Append("\n", current);
							return;
						case "img":
							EndText(final: false);
							output.Add(Image(element.GetAttribute("src"), width, context));
							emitted = true;
							return;
						case "strong" or "b":
							current = current with { Bold = true };
							break;
						case "em" or "i":
							current = current with { Italic = true };
							break;
						case "u":
							current = current with { Underline = true };
							break;
					}

					// a, span and anything unexpected: their text.
					foreach (var child in element.ChildNodes) Walk(child, current);
					return;
			}
		}

		void Append(string text, Style current)
		{
			if (text.Length == 0) return;
			if (runs.Count > 0 && runs[^1].Style == current) runs[^1] = runs[^1] with { Text = runs[^1].Text + text };
			else runs.Add(new Run(text, current));
		}

		void EndText(bool final)
		{
			// Space at the start and end of a line is not shown; a final br (the editor's empty line) adds no line.
			if (runs.Count > 0) runs[0] = runs[0] with { Text = runs[0].Text.TrimStart(' ') };
			if (runs.Count > 0) runs[^1] = runs[^1] with { Text = runs[^1].Text.TrimEnd(' ') };
			if (final && runs.Count > 0 && runs[^1].Text.EndsWith('\n')) runs[^1] = runs[^1] with { Text = runs[^1].Text[..^1] };
			runs.RemoveAll(r => r.Text.Length == 0);

			if (runs.Count > 0) output.Add(new Paragraph([.. runs]));
			else if (final && !emitted) output.Add(new Paragraph([]));
			if (runs.Count > 0) emitted = true;
			runs.Clear();
		}
	}

	/// <summary>
	/// An image block: a PNG or JPEG data URL of at most 1 MB whose header declares at most 2000 x 4000 (SEC H1: both
	/// checked before any decoder runs), within the pixel budget, and that decodes. Anything else is
	/// <see cref="ImageFailed"/>.
	/// </summary>
	private static Picture Image(string? src, float width, Context context)
	{
		var failed = new Picture(null, 0, 0);

		// The base64 length first, so an oversized payload is not even base64-decoded; then the decoded length
		// (padding lets a payload just over the limit through the first check).
		if (src is null || src.Length > MaxDataUrlLength(src)) return failed;
		if (!ImageHeaders.TryParseDataUrl(src, out var mime, out var bytes) || bytes.Length == 0) return failed;
		if (bytes.Length > Limits.MaxImageBytes) return failed;

		int pixelWidth, pixelHeight;
		var sized = mime == ImageHeaders.PngMime
			? ImageHeaders.TryReadPngSize(bytes, out pixelWidth, out pixelHeight)
			: ImageHeaders.TryReadJpegSize(bytes, out pixelWidth, out pixelHeight);
		if (!sized || pixelWidth > Limits.MaxImageWidth || pixelHeight > Limits.MaxImageHeight) return failed;

		var pixels = (long)pixelWidth * pixelHeight;
		if (!context.Fits(pixels)) return failed;

		try
		{
			// A trial decode, so a bad file is found here and not while the PDF is laid out.
			using var _ = context.Decode(bytes);
		}
		catch (Exception)
		{
			return failed;
		}

		context.Take(pixels);
		var (boxWidth, boxHeight) = ImageBox(pixelWidth, pixelHeight, width, context.MaxHeight);
		return new Picture(bytes, boxWidth, boxHeight);
	}

	/// <summary>
	/// The longest data URL that can hold <see cref="RichTextLimits.MaxImageBytes"/>: its prefix plus the padded base64
	/// length of that many bytes. Any other src is answered by TryParseDataUrl's prefix check.
	/// </summary>
	private static int MaxDataUrlLength(string src)
	{
		// "data:" + MIME type + ";base64,", the two forms TryParseDataUrl accepts.
		var mime = src.StartsWith("data:" + ImageHeaders.JpegMime, StringComparison.Ordinal) ? ImageHeaders.JpegMime : ImageHeaders.PngMime;
		var prefix = "data:".Length + mime.Length + ";base64,".Length;
		return prefix + (Limits.MaxImageBytes + 2) / 3 * 4;
	}

	/// <summary>
	/// HTML whitespace (space, tab, CR, LF, FF) runs become one space; a no-break space (or another Unicode space)
	/// stays. SEC H1 (Plan 04): at most <see cref="MaxWhitespaceRun"/> whitespace characters in a row are kept.
	/// </summary>
	internal static string Collapse(string text)
	{
		var sb = new StringBuilder(text.Length);
		var space = false; // the previous character was HTML whitespace
		var run = 0;       // whitespace characters appended in a row
		foreach (var c in text)
		{
			if (c is ' ' or '\t' or '\r' or '\n' or '\f')
			{
				if (!space && run < MaxWhitespaceRun)
				{
					sb.Append(' ');
					run++;
				}
				space = true;
			}
			else if (char.IsWhiteSpace(c))
			{
				if (run < MaxWhitespaceRun)
				{
					sb.Append(c);
					run++;
				}
				space = false;
			}
			else
			{
				sb.Append(c);
				space = false;
				run = 0;
			}
		}

		return sb.ToString();
	}

	// ---- phase 2: blocks to QuestPDF (cannot fail) ----

	private static void Draw(ColumnDescriptor column, IReadOnlyList<Block> blocks)
	{
		column.Spacing(4);
		foreach (var block in blocks)
		{
			var item = column.Item();
			switch (block)
			{
				case Paragraph paragraph:
					DrawText(item, paragraph);
					break;
				case Picture picture:
					DrawImage(item, picture);
					break;
				case ListBlock list:
					DrawList(item, list);
					break;
				case TableBlock table:
					DrawTable(item, table);
					break;
			}
		}
	}

	private static void DrawText(IContainer container, Paragraph paragraph)
	{
		if (paragraph.Runs.Count == 0)
		{
			container.Text(" "); // a blank line keeps its height
			return;
		}

		container.Text(text =>
		{
			foreach (var run in paragraph.Runs)
			{
				var span = text.Span(run.Text);
				if (run.Style.Bold) span.Bold();
				if (run.Style.Italic) span.Italic();
				if (run.Style.Underline) span.Underline();
			}
		});
	}

	private static void DrawImage(IContainer container, Picture picture)
	{
		if (picture.Bytes is null)
		{
			container.Text(ImageFailed).Italic().FontColor(Colors.Grey.Medium);
			return;
		}

		// An exact height: a box taller than the space left moves to the next page whole (never squeezed into the
		// rest of this one). MaxWidth, not Width, so a narrower real column shrinks the image instead of failing.
		container.MaxWidth(picture.Width).Height(picture.Height).Image(picture.Bytes).FitArea();
	}

	private static void DrawList(IContainer container, ListBlock list) =>
		container.PaddingLeft(ListIndent).Column(column =>
		{
			column.Spacing(2);
			for (var i = 0; i < list.Items.Count; i++)
			{
				var marker = list.Ordered ? $"{i + 1}." : "•";
				var content = list.Items[i];
				column.Item().Row(row =>
				{
					row.Spacing(MarkerGap);
					row.ConstantItem(MarkerWidth).Text(marker);
					row.RelativeItem().Column(c => Draw(c, content));
				});
			}
		});

	private static void DrawTable(IContainer container, TableBlock table) =>
		container.Table(descriptor =>
		{
			descriptor.ColumnsDefinition(c =>
			{
				for (var i = 0; i < table.Columns; i++) c.RelativeColumn();
			});

			foreach (var row in table.Rows)
				foreach (var cell in row)
					descriptor.Cell().Border(CellBorder).BorderColor(Colors.Grey.Lighten1).Padding(CellPadding)
						.Column(c => Draw(c, cell.Content));
		});
}
