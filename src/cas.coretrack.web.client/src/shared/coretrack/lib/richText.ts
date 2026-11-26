/**
 * Helpers for RichTextField's HTML. MUST MATCH `src/CAS.CoreTrack.Application/Common/Text/RichText.cs`
 * (`IsHtml`, `PlainTextToHtml`, `RichTextLimits`) and the server's measuring in
 * `src/CAS.CoreTrack.Infrastructure/Text/HtmlRichTextSanitizer.cs`. The server checks every saved value
 * again. `analyzeRichText` and `isEmptyRichText` use `DOMParser` (browser only); the rest is pure.
 */

/**
 * The limits for one rich-text field, the same numbers as the server's `RichTextLimits` for the module
 * (e.g. `ScorecardRules.SupervisorCommentLimits`). The editor needs them only when images are on.
 */
export interface RichTextLimits {
  /** Visible characters (see `analyzeRichText`). */
  maxTextLength: number;
  maxImages: number;
  /** Decoded bytes of one image. */
  maxImageBytes: number;
  maxImageWidth: number;
  maxImageHeight: number;
  maxTables: number;
  /** td and th cells across all tables. */
  maxCells: number;
  /** Characters of the whole HTML string. */
  maxTotalLength: number;
}

/** Opt-in editor features; both off by default (today's minimal toolbar). */
export interface RichTextFeatures {
  /** Quill's table module, Excel paste and an "Insert table" button (3 x 3). */
  tables?: boolean;
  /** Pasted, dropped or picked PNG/JPEG images, shrunk before insert. Needs `limits`. */
  images?: boolean;
}

/**
 * What RichTextField's `ref` exposes, e.g. to react-hook-form's `field.ref`, which calls `focus()` on the
 * first invalid field after a failed submit.
 */
export interface RichTextFieldHandle {
  /** Focuses the editable area. Does nothing while the editor chunk is still loading. */
  focus: () => void;
}

/**
 * What the editor says when it refuses an image. A module passes its server's wording through
 * RichTextField's `imageMessages`; otherwise `defaultImageMessages(limits)` applies.
 */
export interface RichTextImageMessages {
  tooManyImages: string;
  badImage: string;
  imageTooLarge: string;
}

const formatCount = (n: number) => n.toLocaleString("en-US");

/**
 * Neutral image messages built from `limits`, for a field whose module supplies none.
 *
 * @example
 * defaultImageMessages(limits).tooManyImages // → "This field can hold at most 6 images."
 * defaultImageMessages(limits).imageTooLarge // → "Each image must be at most 1 MB and 2,000 × 4,000 pixels."
 */
export function defaultImageMessages(limits: RichTextLimits): RichTextImageMessages {
  const mb = Number((limits.maxImageBytes / 1_048_576).toFixed(1));
  return {
    tooManyImages: `This field can hold at most ${formatCount(limits.maxImages)} ${limits.maxImages === 1 ? "image" : "images"}.`,
    badImage: "Images must be PNG or JPEG.",
    imageTooLarge:
      `Each image must be at most ${formatCount(mb)} MB and ` +
      `${formatCount(limits.maxImageWidth)} × ${formatCount(limits.maxImageHeight)} pixels.`,
  };
}

// .NET's whitespace (char.IsWhiteSpace, and Regex \s): JS's \s differs at U+0085 and U+FEFF.
const WS = "\\t-\\r \\u0085\\u00a0\\u1680\\u2000-\\u200a\\u2028\\u2029\\u202f\\u205f\\u3000";
const WHITESPACE_RUN = new RegExp(`[${WS}]+`, "g");
// RichText.LegacyHtml: `^\s*<(p|ol|ul|table|img)\b`, ignore case. .NET's \b is Unicode-aware, so the
// boundary is "no .NET word character next" ([\p{L}\p{Mn}\p{Nd}\p{Pc}]).
const LEGACY_HTML = new RegExp(`^[${WS}]*<(?:p|ol|ul|table|img)(?![\\p{L}\\p{Mn}\\p{Nd}\\p{Pc}])`, "iu");

/**
 * The legacy rule, the same on every layer: a value is HTML only when, after leading whitespace, it
 * starts with `<p`, `<ol`, `<ul`, `<table` or `<img` (any case). Anything else is plain text.
 *
 * @example
 * isRichHtml("<p>a</p>")                 // → true
 * isRichHtml("  <TABLE>")                // → true
 * isRichHtml("<b>urgent</b> see below")  // → false
 * isRichHtml("Score < 80")               // → false
 * isRichHtml(null)                       // → false
 */
export function isRichHtml(value: string | null | undefined): boolean {
  return typeof value === "string" && value.length > 0 && LEGACY_HTML.test(value);
}

const ESCAPES: Record<string, string> = { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" };

/**
 * Plain text as editor HTML, like the server's `RichText.PlainTextToHtml`: `& < > " '` escaped, each
 * line a paragraph, an empty line `<p><br></p>`.
 *
 * @example
 * plainTextToHtml("Score < 80 & late\nnext") // → "<p>Score &lt; 80 &amp; late</p><p>next</p>"
 * plainTextToHtml("a\r\n\r\nb")              // → "<p>a</p><p><br></p><p>b</p>"
 */
export function plainTextToHtml(text: string): string {
  return text
    .split(/\r\n|\n|\r/)
    .map((line) => `<p>${line.length === 0 ? "<br>" : line.replace(/[&<>"']/g, (c) => ESCAPES[c])}</p>`)
    .join("");
}

/** True when `text` holds nothing but whitespace (the server's definition of whitespace). */
export function isBlankText(text: string): boolean {
  return text.replace(WHITESPACE_RUN, "").length === 0;
}

/** What the server measures on a saved value. */
export interface RichTextAnalysis {
  /** Visible characters: the text with each whitespace run counted as one space, trimmed. */
  textLength: number;
  /** img elements with a src. */
  images: number;
  tables: number;
  /** td and th elements. */
  cells: number;
  /** Characters of the HTML string. */
  totalLength: number;
}

/**
 * Measures HTML as the server does: the body's `textContent` (blocks joined with no separator), with
 * whitespace runs collapsed to one space and trimmed, plus image, table and cell counts.
 *
 * @example
 * analyzeRichText("<p>a  b</p><p>c</p>") // → { textLength: 4, images: 0, tables: 0, cells: 0, totalLength: 19 }
 */
export function analyzeRichText(html: string): RichTextAnalysis {
  const body = new DOMParser().parseFromString(html, "text/html").body;
  const text = (body.textContent ?? "").replace(WHITESPACE_RUN, " ");
  const trimmed = text.replace(/^ | $/g, "");
  return {
    textLength: trimmed.length,
    images: body.querySelectorAll("img[src]").length,
    tables: body.querySelectorAll("table").length,
    cells: body.querySelectorAll("td, th").length,
    totalLength: html.length,
  };
}

/**
 * True when there is no visible text, no image and no table, like the server's `RichText.IsEmpty`:
 * a value that is only a screenshot or only a table is filled.
 *
 * @example
 * isEmptyRichText("<p><br></p>")                       // → true
 * isEmptyRichText("<table><tbody><tr><td><br></td></tr></tbody></table>") // → false
 */
export function isEmptyRichText(html: string): boolean {
  const { textLength, images, tables } = analyzeRichText(html);
  return textLength === 0 && images === 0 && tables === 0;
}

/**
 * One field's messages for `richTextProblem`, the module's server wording (`RichTextMessages` on the
 * server). `required: null` makes the field optional: an empty value is no problem.
 */
export interface RichTextProblemMessages {
  required: string | null;
  textTooLong: string;
  tooManyImages: string;
  tooManyTables: string;
  tooLarge: string;
}

/**
 * The first problem with a rich-text value in the server's order (`RichText.Check`): required, visible
 * text, image count, tables and cells, total length; null when there is none. Plain text is measured as
 * the paragraphs the server turns it into. Each image's type and size is the editor's check (it refuses
 * them on insert), and "formatting that cannot be saved" comes only from the server's 400.
 *
 * @example
 * richTextProblem("", limits, { required: "Strengths are required.", … })        // → "Strengths are required."
 * richTextProblem("", limits, { required: null, … })                              // → null
 * richTextProblem("<p>Keeps calm on calls</p>", limits, messages)                 // → null
 */
export function richTextProblem(
  value: string | null | undefined,
  limits: RichTextLimits,
  messages: RichTextProblemMessages,
): string | null {
  const html = value && isRichHtml(value) ? value : plainTextToHtml(value ?? "");
  // A value that is only a table or only a screenshot is filled.
  if (isEmptyRichText(html)) return messages.required;
  const measured = analyzeRichText(html);
  if (measured.textLength > limits.maxTextLength) return messages.textTooLong;
  if (measured.images > limits.maxImages) return messages.tooManyImages;
  if (measured.tables > limits.maxTables || measured.cells > limits.maxCells) return messages.tooManyTables;
  if (measured.totalLength > limits.maxTotalLength) return messages.tooLarge;
  return null;
}

// Quill 2.0.3's getSemanticHTML hard-codes this opening tag for every table. The server's grammar
// refuses any style attribute, so it goes. Typed text cannot produce it: Quill escapes "<".
const QUILL_TABLE_TAG = '<table style="border: 1px solid #000;">';

/**
 * Tidies Quill 2.0.3's `getSemanticHTML` output:
 * - it writes EVERY space as `&nbsp;`, which stops long text from wrapping wherever the HTML is shown
 *   later (detail pages, PDFs). Each run of `&nbsp;` turns back into ordinary spaces, keeping a run's
 *   extra spaces visible: n entities become n − 1 entities plus one breakable space. Text a user typed
 *   as "&nbsp;" is escaped by Quill as `&amp;nbsp;` and is left alone;
 * - it gives every table `style="border: 1px solid #000;"`, which is removed.
 *
 * @example
 * cleanEditorHtml("<p>The&nbsp;agent&nbsp;was&nbsp;late</p>") // → "<p>The agent was late</p>"
 * cleanEditorHtml("<p>a&nbsp;&nbsp;b</p>")                     // → "<p>a&nbsp; b</p>"
 * cleanEditorHtml("<p>&amp;nbsp;</p>")                         // → "<p>&amp;nbsp;</p>"
 * cleanEditorHtml('<table style="border: 1px solid #000;"><tbody>…') // → "<table><tbody>…"
 */
export function cleanEditorHtml(html: string): string {
  return html
    .replaceAll(QUILL_TABLE_TAG, "<table>")
    .replace(/(?:&nbsp;)+/g, (run) => `${"&nbsp;".repeat(run.length / 6 - 1)} `);
}
