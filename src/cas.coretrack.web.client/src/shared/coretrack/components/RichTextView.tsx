import { useMemo } from "react";
import DOMPurify from "dompurify";
import { isEmptyRichText, isRichHtml } from "@shared/coretrack/lib/richText";
import { cn } from "@shared/lib/cn";

/*
 * The server's allow-list, MUST MATCH `src/CAS.CoreTrack.Infrastructure/Text/HtmlRichTextSanitizer.cs`. Stored
 * values were sanitised there on save; this is the second line, for anything that reached the database another
 * way (migrated rows, direct SQL) before it reaches dangerouslySetInnerHTML.
 */
const ALLOWED_TAGS = [
  "p", "br", "strong", "b", "em", "i", "u", "ol", "ul", "li", "a", "table", "thead", "tbody", "tr", "th", "td", "img",
];
const ALLOWED_ATTR = ["href", "src", "rel", "target"];
// First gate for href and src (DOMPurify strips whitespace before testing); the hook below then applies the
// server's per-element rule. Relative URLs, javascript:, other data: types and every other scheme fail.
const ALLOWED_URI_REGEXP = /^(?:https?:|mailto:|data:image\/(?:png|jpeg);base64,)/i;
const LINK_SCHEMES = /^(?:https?:|mailto:)/i;
const IMAGE_PREFIXES = ["data:image/png;base64,", "data:image/jpeg;base64,"];

// A private instance, so these hooks never touch another DOMPurify user.
const purify = DOMPurify(window);

// The server's OnFilterUrl and OnPostProcessNode: href only on a (http, https, mailto) with rel and target
// forced; src only on img, and only a PNG or JPEG data URL (case-sensitive, as the server reads them); an img
// left without a source is removed. DOMPurify's default DATA_URI_TAGS would otherwise let any data: URL on img.
purify.addHook("afterSanitizeAttributes", (node) => {
  const tag = node.nodeName.toLowerCase();
  if (tag === "a") {
    node.removeAttribute("src");
    const href = node.getAttribute("href");
    if (href !== null && !LINK_SCHEMES.test(href.trim())) node.removeAttribute("href");
    node.setAttribute("rel", "noopener noreferrer");
    node.setAttribute("target", "_blank");
  } else if (tag === "img") {
    node.removeAttribute("href");
    node.removeAttribute("rel");
    node.removeAttribute("target");
    const src = node.getAttribute("src");
    if (src === null || !IMAGE_PREFIXES.some((prefix) => src.startsWith(prefix))) node.remove();
  } else {
    for (const name of ALLOWED_ATTR) node.removeAttribute(name);
  }
});

/**
 * Sanitises stored rich text for display with the server's allow-list. No style, class, id, data- or aria-
 * attributes; the content of script, style, template, iframe, object, embed, svg, math and noscript is
 * dropped with the element (the server's R2 list; the rest are DOMPurify's own FORBID_CONTENTS).
 *
 * @example
 * sanitizeRichText('<p onclick="x">a<img src=x onerror=alert(1)></p>') // → "<p>a</p>"
 * sanitizeRichText('<a href="javascript:alert(1)">x</a>')            // → '<a rel="noopener noreferrer" target="_blank">x</a>'
 */
function sanitizeRichText(html: string): string {
  return purify.sanitize(html, {
    ALLOWED_TAGS,
    ALLOWED_ATTR,
    ALLOWED_URI_REGEXP,
    ALLOW_DATA_ATTR: false,
    ALLOW_ARIA_ATTR: false,
    ADD_FORBID_CONTENTS: ["object", "embed"],
  });
}

// Tailwind's preflight resets lists and tables; this puts back what the editor shows. A wide table scrolls
// sideways inside the block (the page never does); images never overflow it.
const RICH_CLASSES = [
  "[&_p:empty]:h-5 [&_ol]:list-decimal [&_ol]:pl-6 [&_ul]:list-disc [&_ul]:pl-6",
  "[&_a]:text-primary [&_a]:underline [&_a]:underline-offset-2",
  "[&_table]:my-2 [&_table]:block [&_table]:max-w-full [&_table]:overflow-x-auto [&_table]:border-collapse",
  "[&_td]:border [&_td]:border-foreground/25 [&_td]:px-1.5 [&_td]:py-0.5 [&_td]:align-top",
  "[&_th]:border [&_th]:border-foreground/25 [&_th]:px-1.5 [&_th]:py-0.5 [&_th]:text-left [&_th]:align-top [&_th]:font-semibold",
  "[&_img]:inline-block [&_img]:h-auto [&_img]:max-w-full",
].join(" ");

export interface RichTextViewProps {
  /** The stored value: editor HTML, or legacy plain text (see `isRichHtml`). */
  value: string | null | undefined;
  /** The block's look, e.g. the record page's grey comment box. */
  className?: string;
}

/**
 * Read-only rich text, e.g. Supervisor Comments on a record page. HTML is sanitised with DOMPurify (the
 * server's allow-list) before it is set; legacy plain text is shown as text with its line breaks; an empty
 * value shows "—".
 *
 * @example
 * <RichTextView value={record.supervisorComments} className="rounded-lg bg-muted px-4 py-3" />
 */
export function RichTextView({ value, className }: RichTextViewProps) {
  const html = useMemo(() => {
    if (!value || !isRichHtml(value)) return null;
    const clean = sanitizeRichText(value);
    return isEmptyRichText(clean) ? "" : clean;
  }, [value]);

  const base = cn("min-w-0 text-sm break-words", className);
  if (html === null) {
    return <div className={cn(base, "whitespace-pre-line")}>{value?.trim() ? value : "—"}</div>;
  }
  if (html === "") return <div className={base}>—</div>;
  return <div className={cn(base, RICH_CLASSES)} dangerouslySetInnerHTML={{ __html: html }} />;
}
