/**
 * Pure helpers for RichTextField's HTML. No DOM.
 */

/**
 * Quill 2.0.3's `getSemanticHTML` writes EVERY space as `&nbsp;`, which stops long text from
 * wrapping wherever the HTML is shown later (detail pages, PDFs). This turns each run of
 * `&nbsp;` back into ordinary spaces, keeping a run's extra spaces visible: n entities become
 * n − 1 entities plus one breakable space. Text a user typed as "&nbsp;" is escaped by Quill as
 * `&amp;nbsp;` and is left alone.
 *
 * @example
 * cleanEditorHtml("<p>The&nbsp;agent&nbsp;was&nbsp;late</p>") // → "<p>The agent was late</p>"
 * cleanEditorHtml("<p>a&nbsp;&nbsp;b</p>")                     // → "<p>a&nbsp; b</p>"
 * cleanEditorHtml("<p>&amp;nbsp;</p>")                         // → "<p>&amp;nbsp;</p>"
 */
export function cleanEditorHtml(html: string): string {
  return html.replace(/(?:&nbsp;)+/g, (run) => `${"&nbsp;".repeat(run.length / 6 - 1)} `);
}
