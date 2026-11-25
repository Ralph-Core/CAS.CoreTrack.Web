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
/// depth and tag caps). Every comment saved since Task 4 passed it; migrated and legacy rows never did, and any of
/// them that fails it prints as the stored string, tags and all, so no unchecked markup reaches the parser.
/// </para>
/// <para>
/// The work is in two phases. <see cref="Convert"/> parses the HTML, validates each image (data URL, declared size,
/// a trial decode) and sizes it; anything it throws makes the comment print as its text. Drawing the converted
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
	/// Every image is decoded and held until the PDF is written. Saved comments carry at most 6 images of at most
	/// 2000 x 4000; an unchecked row could carry hundreds, so images past this many declared pixels print as
	/// <see cref="ImageFailed"/> instead of being decoded.
	/// </summary>
	private const long PixelBudget = 6L * 2000 * 4000;

	/// <summary>Draws <paramref name="stored"/> into <paramref name="container"/> on an A4 page with 40 pt margins.</summary>
	public static void Compose(IContainer container, string? stored, string emptyText = "N/A") =>
		Compose(container, stored, emptyText, A4Content);

	/// <summary>
	/// Draws <paramref name="stored"/>. <paramref name="content"/> is the page's content area: images are sized to its
	/// width and to one page's height. Never throws for any stored value.
	/// </summary>
	internal static void Compose(IContainer container, string? stored, string emptyText, Size content)
	{
		if (string.IsNullOrWhiteSpace(stored))
		{
			container.Text(emptyText);
			return;
		}

		if (!RendersAsHtml(stored))
		{
			container.Text(stored);
			return;
		}

		List<Block> blocks;
		try
		{
			blocks = Convert(stored, content);
		}
		catch (Exception)
		{
			// Spec §5: a conversion failure still produces a PDF, with the comment's words.
			container.Text(TextOf(stored));
			return;
		}

		container.Column(column => Draw(column, blocks));
	}

	/// <summary>R12: HTML by the legacy rule AND inside the editor's grammar and caps; only then is it parsed.</summary>
	internal static bool RendersAsHtml(string? stored) =>
		!string.IsNullOrWhiteSpace(stored) && RichText.IsHtml(stored) && RichText.PreCheck(stored, Limits, Refused) is null;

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

	private abstract record Block;

	private sealed record Paragraph(IReadOnlyList<Run> Runs) : Block;

	/// <summary><see cref="Bytes"/> is null when the image cannot be shown.</summary>
	private sealed record Picture(byte[]? Bytes, float Width, float Height) : Block;

	private sealed record ListBlock(bool Ordered, IReadOnlyList<IReadOnlyList<Block>> Items) : Block;

	private sealed record TableBlock(int Columns, IReadOnlyList<IReadOnlyList<Cell>> Rows) : Block;

	private sealed record Cell(IReadOnlyList<Block> Content);

	private sealed record Run(string Text, Style Style);

	private readonly record struct Style(bool Bold, bool Italic, bool Underline);

	private sealed class Budget
	{
		public long Pixels = PixelBudget;
	}

	private static List<Block> Convert(string html, Size content)
	{
		var parser = new HtmlParser();
		using var document = parser.ParseDocument("<!doctype html><html><body>" + html);
		var maxHeight = Math.Max(1, content.Height - PageReserve);
		var budget = new Budget();
		var blocks = new List<Block>();
		BlockFlow(document.Body!.ChildNodes, content.Width, maxHeight, budget, blocks);
		return blocks;
	}

	/// <summary>Block content (the top level): p, ol, ul, table, img; anything else is gathered as inline content.</summary>
	private static void BlockFlow(INodeList nodes, float width, float maxHeight, Budget budget, List<Block> output)
	{
		var pending = new List<INode>();
		foreach (var node in nodes)
		{
			var name = (node as IElement)?.LocalName;
			if (name is "p" or "ol" or "ul" or "table")
			{
				Flush();
				if (name == "p") InlineFlow(node.ChildNodes, default, width, maxHeight, budget, output);
				else if (name == "table") output.Add(Table((IElement)node, width, maxHeight, budget));
				else output.Add(List((IElement)node, width, maxHeight, budget));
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
			InlineFlow(pending, default, width, maxHeight, budget, output);
			pending.Clear();
		}
	}

	private static ListBlock List(IElement list, float width, float maxHeight, Budget budget)
	{
		var itemWidth = Math.Max(1, width - ListIndent - MarkerWidth - MarkerGap);
		var items = new List<IReadOnlyList<Block>>();
		foreach (var li in list.Children)
		{
			var blocks = new List<Block>();
			InlineFlow(li.ChildNodes, default, itemWidth, maxHeight, budget, blocks);
			items.Add(blocks);
		}

		return new ListBlock(list.LocalName == "ol", items);
	}

	private static Block Table(IElement table, float width, float maxHeight, Budget budget)
	{
		// The grammar allows table > thead|tbody > tr > td|th and no table inside a cell.
		var rows = table.Children.SelectMany(section => section.Children).Where(e => e.LocalName == "tr").ToList();
		var columns = Math.Max(1, rows.Count == 0 ? 1 : rows.Max(r => r.Children.Length));
		var columnWidth = width / columns;

		if (columnWidth < MinColumnWidth)
		{
			// Too many columns to place a readable cell: each row prints as one line, cells separated by " | ".
			var lines = new List<Block>();
			foreach (var row in rows)
			{
				var cells = row.Children.Select(c => Collapse(c.TextContent).Trim());
				lines.Add(new Paragraph([new Run(string.Join(" | ", cells), default)]));
			}

			return new TableBlock(1, lines.Select(l => (IReadOnlyList<Cell>)[new Cell([l])]).ToList());
		}

		var cellWidth = Math.Max(1, columnWidth - 2 * CellPadding - 2 * CellBorder);
		var result = new List<IReadOnlyList<Cell>>();
		foreach (var row in rows)
		{
			var cells = new List<Cell>();
			foreach (var cell in row.Children)
			{
				var blocks = new List<Block>();
				InlineFlow(cell.ChildNodes, new Style(Bold: cell.LocalName == "th", false, false), cellWidth, maxHeight, budget, blocks);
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
	private static void InlineFlow(IEnumerable<INode> nodes, Style style, float width, float maxHeight, Budget budget, List<Block> output)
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
							output.Add(Image(element.GetAttribute("src"), width, maxHeight, budget));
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
	/// An image block: a PNG or JPEG data URL whose header declares at most 2000 x 4000 (SEC H1: checked before any
	/// decoder runs), within the pixel budget, and that decodes. Anything else is <see cref="ImageFailed"/>.
	/// </summary>
	private static Picture Image(string? src, float width, float maxHeight, Budget budget)
	{
		var failed = new Picture(null, 0, 0);
		if (!ImageHeaders.TryParseDataUrl(src, out var mime, out var bytes) || bytes.Length == 0) return failed;

		int pixelWidth, pixelHeight;
		var sized = mime == ImageHeaders.PngMime
			? ImageHeaders.TryReadPngSize(bytes, out pixelWidth, out pixelHeight)
			: ImageHeaders.TryReadJpegSize(bytes, out pixelWidth, out pixelHeight);
		if (!sized || pixelWidth > Limits.MaxImageWidth || pixelHeight > Limits.MaxImageHeight) return failed;

		var pixels = (long)pixelWidth * pixelHeight;
		if (pixels > budget.Pixels) return failed;

		try
		{
			// A trial decode, so a bad file is found here and not while the PDF is laid out.
			using var _ = QuestPDF.Infrastructure.Image.FromBinaryData(bytes);
		}
		catch (Exception)
		{
			return failed;
		}

		budget.Pixels -= pixels;
		var (boxWidth, boxHeight) = ImageBox(pixelWidth, pixelHeight, width, maxHeight);
		return new Picture(bytes, boxWidth, boxHeight);
	}

	/// <summary>HTML whitespace (space, tab, CR, LF, FF) runs become one space; a no-break space stays.</summary>
	private static string Collapse(string text)
	{
		var sb = new StringBuilder(text.Length);
		var space = false;
		foreach (var c in text)
		{
			if (c is ' ' or '\t' or '\r' or '\n' or '\f')
			{
				if (!space) sb.Append(' ');
				space = true;
			}
			else
			{
				sb.Append(c);
				space = false;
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
