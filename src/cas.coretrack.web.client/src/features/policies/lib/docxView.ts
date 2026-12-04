/**
 * How a stamped policy document is shown in the browser (ruling R7: the server sends .docx bytes; `docx-preview`
 * turns them into DOM). docx-preview 0.4.1 never runs script from the document, but it does three things a hostile
 * .docx could abuse, so the viewer contains them:
 *
 * 1. It writes CSS built from document values without escaping (a colour like `000;} body{…}` breaks out) → the
 *    document renders inside a sandboxed iframe (no `allow-scripts`), so its CSS reaches only that frame, under a
 *    Content-Security-Policy that blocks every network fetch (`default-src 'none'`; images and fonts only as
 *    `data:` URLs produced from the package itself).
 * 2. `altChunk` parts (embedded HTML) render into an unsandboxed `<iframe srcdoc>` → `renderAltChunks: false`.
 * 3. Hyperlinks keep the document's target verbatim (`javascript:` included) → `safeHref` keeps only http(s),
 *    mailto and in-document anchors, and external links open in a new tab without an opener.
 *
 * Embedded fonts are ignored (`ignoreFonts`); images become `data:` URLs (`useBase64URL`), so nothing needs revoking.
 */
import type { Options } from "docx-preview";

/** The docx-preview options the viewer passes. Exported so the choice is visible in one place. */
export const DOCX_RENDER_OPTIONS: Partial<Options> = {
  className: "docx",
  inWrapper: true,
  breakPages: true,
  ignoreWidth: false,
  ignoreHeight: false,
  ignoreFonts: true,
  ignoreLastRenderedPageBreak: true,
  renderHeaders: true,
  renderFooters: true,
  renderFootnotes: true,
  renderEndnotes: true,
  renderComments: false,
  renderChanges: false,
  renderAltChunks: false,
  useBase64URL: true,
  experimental: false,
  trimXmlDeclaration: true,
  debug: false,
};

/** The frame's sandbox: no scripts; links may open a new tab outside the sandbox. */
export const DOCX_FRAME_SANDBOX = "allow-same-origin allow-popups allow-popups-to-escape-sandbox";

/** Blocks every fetch from the frame; only the package's own images (data: URLs) and inline styles load. */
export const DOCX_FRAME_CSP = "default-src 'none'; img-src data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'";

/**
 * The frame's document: the CSP first, then the root each render replaces with fresh style and body containers
 * (a render that finishes late writes into containers no longer attached). Static: no document value is ever put
 * into this string.
 */
export const DOCX_FRAME_SRCDOC = [
  "<!doctype html><html><head>",
  `<meta http-equiv="Content-Security-Policy" content="${DOCX_FRAME_CSP}">`,
  '<meta name="referrer" content="no-referrer">',
  // A page wider than the frame (phones, the 900 px layout) must stay scrollable to its left edge: the library centres
  // pages with align-items:center, which pushes the overflow out of reach; auto margins centre without that.
  "<style>html,body{margin:0;padding:0}.docx-wrapper{padding:16px!important;align-items:flex-start!important}",
  ".docx-wrapper>section.docx{margin-left:auto!important;margin-right:auto!important}</style>",
  "</head><body><div data-docx-root></div></body></html>",
].join("");

/**
 * The href a rendered hyperlink may keep: http(s) and mailto links, and in-document anchors. Anything else
 * (`javascript:`, `data:`, `file:`, relative paths) is dropped.
 *
 * @example
 * safeHref("https://onecoredevit.com/policy") // → "https://onecoredevit.com/policy"
 * safeHref("mailto:hr@example.com")            // → "mailto:hr@example.com"
 * safeHref("#_Toc123")                         // → "#_Toc123"
 * safeHref("javascript:alert(1)")              // → null
 * safeHref(" JaVaScRiPt:alert(1)")             // → null
 * safeHref("file:///C:/x")                     // → null
 * safeHref("")                                 // → null
 */
export function safeHref(raw: string | null | undefined): string | null {
  const href = raw?.trim() ?? "";
  if (!href) return null;
  if (href.startsWith("#")) return href;
  return /^(https?:\/\/|mailto:)/i.test(href) ? href : null;
}

/**
 * Applies `safeHref` to every link under `root`: unsafe ones lose their href (the text stays), external ones open
 * in a new tab with no opener or referrer.
 */
export function neutralizeLinks(root: ParentNode): void {
  root.querySelectorAll("a").forEach((link) => {
    const href = safeHref(link.getAttribute("href"));
    if (href === null) {
      link.removeAttribute("href");
      return;
    }
    link.setAttribute("href", href);
    if (href.startsWith("#")) {
      link.removeAttribute("target");
      return;
    }
    link.setAttribute("target", "_blank");
    link.setAttribute("rel", "noopener noreferrer");
  });
}
