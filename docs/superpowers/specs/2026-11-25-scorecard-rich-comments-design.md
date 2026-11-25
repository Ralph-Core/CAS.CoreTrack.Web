# Scorecard: rich Supervisor Comments (screenshots and Excel tables)

Date: 2026-11-25 · Branch: `ct/02-scorecard` · Decided with Ralph in conversation.

## Intent

Supervisors back up their comments with evidence: **screenshots** from other systems and **metrics
pasted from Excel**. Today Supervisor Comments is a plain textarea, so that evidence cannot be shown.
The field becomes a rich-text editor where a supervisor can format text, paste Excel ranges as real
tables and paste screenshots inline. The employee sees the same content when signing, and the signed
PDF (the copy that is emailed and kept) shows **everything exactly as on screen** (Ralph).

New in CoreTrack: the old portal's Supervisor Comments is plain text in the form and the PDF
(`ScorecardForm.jsx:386`, `ScorecardDocumentHelper.cs:455`).

## Goals

- Supervisor Comments on the entry form and the edit form: bold, italic, underline, ordered and
  bullet lists, links, **tables** (pasted from Excel or inserted), **images** (pasted, dropped or
  picked; screenshots).
- Record page and employee acknowledgement page show the comments as entered.
- The scorecard PDF renders text formatting, lists, tables and images in place.
- The server cleans every saved comment to an allow-list and enforces size limits.
- Comments saved before this change (plain text, including migrated rows) still display correctly.

## Non-goals

- Agent Comments / Commitments stay plain text (only Supervisor Comments was asked for).
- No separate attachments, no file storage for images (approach C rejected, B not chosen).
- No change to emails: no email body includes the comments today.
- No change to the old portal.

## Anti-goals (failure even if it "works")

- Any stored or rendered HTML that can run script, load a remote resource or carry styles that break
  the page (XSS, tracking pixels). Security notes require a server sanitiser before the first module
  stores rich text (`docs/SECURITY-NOTES.md`, "Rich text is not sanitised on the server yet").
- A PDF that silently drops a screenshot or a table.
- A signed scorecard whose comments change after signing (BR-SCR-005, the frozen snapshot).
- A legacy plain-text comment that is shown as raw HTML or loses its line breaks.

## Constraints

- **D4** (build design): one editor component, `RichTextField` (react-quill-new, Quill 2.0.3),
  stored as **sanitised HTML; the server sanitises on save**.
- Clean architecture: `Application` holds the interface and the rules, `Infrastructure` holds the
  third-party implementations; no `try`/`catch` in controllers; `ApiResponse<T>`.
- **No schema change**: `scr.Scorecards.SupervisorComments` is already `NVARCHAR(MAX)`.
- Frozen after the employee signs (BR-SIG-002, BR-SCR-005): unchanged, because the comment is a
  column of the record and images live inside it.
- Pages stay at or under 100 lines; shared components are extended backward-compatibly (Coaching,
  PIP and others will reuse `RichTextField` with its current minimal toolbar).
- The scorecard list never loads comments (`ScorecardListItemDto` has none), so larger comments only
  cost the detail, edit and PDF paths.

## Approaches

| | Approach | Trade-off | Decision |
|---|---|---|---|
| **A** | **Images inside the comment** as `data:image/png|jpeg;base64` URLs, shrunk in the browser before insert | Self-contained record; freezing and PDF come free; no schema or script. Larger rows (a heavy comment is a few MB). | **Chosen (Ralph)** |
| B | Images uploaded through `IFileStore`, comment holds links | Small rows, but a link table (align script), orphan cleanup, authenticated image loading and file locking after signing: about twice the work for storage savings not needed at scorecard volumes. | Not chosen |
| C | Screenshots as separate attachments under the comment | Not "as on screen". | Rejected |

## Design

### 1. Limits (one place per side, same numbers)

Server constants in `ScorecardRules` (Application); client mirror in
`features/scorecards/lib/` (like `signatureLimits.ts`). **My calls**, adjustable:

| Limit | Value | Why |
|---|---|---|
| Visible text (all text nodes, trimmed) | ≤ 4,000 characters | Keeps SEC L5's existing cap meaning: it applied to text. |
| Images per comment | ≤ 6 | Enough evidence; bounds PDF size. |
| One image, decoded bytes | ≤ 1 MB | After browser shrinking a screenshot is ~100–600 KB. 6 × 1 MB is ~8.2 M base64 characters, inside the total below. |
| One image, pixels (from the header, never decoded) | ≤ 2,000 wide × 4,000 tall | Allows long scrolling screenshots; guards against decompression bombs (same idea as `SignatureImage`, SEC H1). |
| Tables | ≤ 10 tables, ≤ 600 cells in total | An Excel metrics range fits; bounds the PDF layout cost. |
| Whole stored HTML | ≤ 10,000,000 characters (the sanitised string's length) | Below Kestrel's 30 MB default request body with the signature in the same request; the emailed PDF stays well under common 25 MB mail limits. |
| Required | at least some text, an image or a table | A comment that is only a screenshot is valid. |

Order of checks on the server (my call): sanitise → required → visible text → image count → each
image (type, bytes, pixels) → table and cell counts → total length. The limits apply on **every**
save, including an edit of a migrated comment, as the 4,000 cap from SEC L5 already does today.

Messages follow the repo validator style (`ScorecardMessages`), e.g. "Supervisor comments can hold at
most 6 images."

### 2. Editor (client)

`RichTextField` / `RichTextEditor` gain an **opt-in** prop, e.g. `features?: { tables?: boolean;
images?: boolean }`, default off, so every existing use keeps today's toolbar.

With both on (Scorecard Supervisor Comments only):
- Formats add `table` (Quill 2's built-in `modules/table`) and `image`. Toolbar adds an image button
  and an "insert table" button. Paste is the main path: Excel puts an HTML table on the clipboard and
  Quill's clipboard turns it into table blots when the table module is registered.
  **Merged cells are not supported (Ralph: they are rare in the metrics sheets):** a merged Excel
  cell pastes as separate cells with its text in the first one. No table plugin.
- **Images:** Quill's `uploader` handler (paste of a file, drop, or the image button) runs each file
  through a pure helper that: accepts PNG or JPEG input (other types refused with a message), scales
  down to at most 1,600 px wide (keeps aspect ratio, height capped at 4,000), re-encodes as PNG, and
  if the PNG is over 1 MB re-encodes as JPEG at quality 0.85; still too big → refused with a
  message. Then inserts the data URL. Images inside pasted HTML whose `src` is not a data URL (remote
  pictures from web pages) are dropped by a clipboard matcher.
- The counter and limits from §1 are checked client-side before insert (clear inline message) and
  again on submit through the yup schema.
- `normalise` changes: the value is empty only when there is no text **and** no image **and** no
  table (today an image-only comment would read as empty).
- Editing area: a larger `minHeight` for this field (e.g. 12rem); tables scroll horizontally on
  phones; images `max-width: 100%`.
- `ScorecardEntryPage` swaps the textarea for `RichTextField` through `Controller`, keeping the
  field's label, required asterisk and error placement.

### 3. Server cleaning and validation

- `Application/Common/Text/IRichTextSanitizer` with `string Sanitize(string input)`; implementation
  in `Infrastructure` using **Ganss.Xss `HtmlSanitizer`** (pin an exact version at least two weeks
  old). Allow-list:
  - elements: `p`, `br`, `strong`, `b`, `em`, `i`, `u`, `ol`, `ul`, `li`, `a`, `table`, `thead`,
    `tbody`, `tr`, `th`, `td`, `img`;
  - attributes: `a[href]` (`http`, `https`, `mailto` only; `rel="noopener noreferrer"` and
    `target="_blank"` forced), `img[src]` (only
    `data:image/png;base64,` and `data:image/jpeg;base64,`), plus whatever Quill 2 needs for lists
    (`li[data-list]`) if its semantic HTML still emits it (builder verifies);
  - no `style`, `class`, `id`, event handlers, comments, or any other element (their text is kept,
    the tag removed).
- **One legacy rule everywhere (server input, edit form load, display, PDF), my call:** a value is
  HTML only if, trimmed, it starts with `<p`, `<ol`, `<ul`, `<table` or `<img`. Anything else is
  plain text: HTML-escaped, each line becomes a `<p>`. So `<b>urgent</b> see below` is plain text in
  every layer, and every value stored from now on starts with an allowed block tag. Each side has one
  helper for the rule (`RichText.IsHtml` / `toEditorHtml`) with the same test cases.
- **Editing a legacy comment:** the edit form converts the stored plain text to `<p>` paragraphs with
  the same helper before handing it to Quill, so line breaks survive.
- `ScorecardService.CreateAsync` and `UpdateAsync` sanitise `SupervisorComments` first, then validate
  the **sanitised** value against §1 and store it. Validation of images reads only the header: PNG
  via the existing `SignatureImage.TryReadPngSize` (moved or shared, not duplicated), JPEG via a new
  SOF-marker reader next to it, both in `Application/Common` (Infrastructure's PDF code calls them,
  as it already does for signatures). The existing required/length rules in `ScorecardValidators` move to
  rules that understand HTML (visible-text length, image and table counts).

### 4. Display (client)

- A shared read-only `RichTextView` (`shared/coretrack/components/`), used by
  `ScorecardRecordShell`'s Supervisor Comments block (record page and acknowledgement page).
- **Legacy rule (same on client and PDF):** a value is HTML only if, trimmed, it starts with `<p`,
  `<ol`, `<ul`, `<table` or `<img`; anything else is plain text shown with its line breaks
  (`whitespace-pre-line`).
- HTML is rendered **through DOMPurify with the same allow-list** before `dangerouslySetInnerHTML`
  (new client dependency, pinned): defence in depth, because rows stored before this change were
  never sanitised by the server.
- Styling: tables bordered with a bold header row, horizontally scrollable on phones; images
  `max-width: 100%`, `height: auto`; dark mode readable.

### 5. PDF (Infrastructure)

- `Documents/Pdf/RichTextPdf` converts the sanitised subset to QuestPDF, parsing with AngleSharp (a
  dependency of HtmlSanitizer). The Supervisor Comments block in `ScorecardDocument.Comments` calls it
  instead of `Text(...)`; Agent Comments stay as they are.
- Mapping: `p` → paragraph; `strong|b`, `em|i`, `u` → span styles; `ol|ul > li` → numbered or
  bulleted rows with indent; `table` → QuestPDF `Table` with relative columns (as many as the widest
  row), borders, `th` bold, short rows padded with empty cells; `img` → `Image(bytes).FitArea()` after the same header-size check as
  §3: the whole screenshot is always shown, scaled to the page width and, if taller than the space
  left, to one page's height (QuestPDF cannot split an image across pages, and dropping it would
  break an anti-goal). Only data that fails the header check (which the server already refuses)
  draws a short "[image could not be shown]" line; nothing throws. `a` → its text; anything
  unexpected → its text.
- Legacy plain text (rule in §4) renders exactly as today.
- On any conversion failure the block falls back to the comment's plain text and logs a warning (no
  content), so a PDF is always produced.

### 6. Unchanged

Agent Comments; emails; list/table endpoints; the frozen snapshot rules; migration 06 (it copies old
plain text, which the legacy rule displays).

## Tests

- Sanitiser: script, `onerror`, `style`, `iframe`, `svg`, remote and `javascript:` sources are
  removed; allowed tags survive; `data:image/gif` and SVG data URLs are removed; plain text becomes
  escaped paragraphs.
- Validation: each §1 limit at and over the boundary; image-only comment accepted; empty editor HTML
  refused; JPEG/PNG header readers (including a 40000×40000 header refused without decoding).
- Service: create and edit store the sanitised value; edit after signing still 409.
- PDF: a comment with formatting, a list, a table with uneven rows and two images (one taller than a
  page) renders and
  starts with `%PDF`; a bad image does not throw; legacy plain text unchanged; one sample PDF written
  to the scratch directory for an eyeball check.
- Client: `npm run build`, `npm run lint`; browser check of paste from Excel, paste of a screenshot,
  the limits' messages, the record page on desktop and phone width.

## Documentation

- `docs/BUSINESS-RULES.md`: a new Scorecard rule (rich Supervisor Comments with tables and images,
  limits), marked new in CoreTrack.
- `docs/SECURITY-NOTES.md`: the "not sanitised on the server yet" line resolved, with the allow-list.
- `docs/modules/scorecard.md`: gotchas (limits, legacy rule, PDF fallback).
- Release note: production IIS `maxAllowedContentLength` (default about 30 MB) must stay above the
  10 MB comment cap plus the signature.

## Dependencies (my call)

- Server: `HtmlSanitizer` (Ganss.Xss) in Infrastructure; client: `dompurify`. The builder pins each
  to the newest stable release that is at least two weeks old on the day it is added, exact version,
  and records it in the commit message. AngleSharp comes with HtmlSanitizer; no other package.

## Left to the builder

- Exact compression thresholds and quality within the §1 limits.
- Check the built-in table module with a real Excel paste before building on it. If plain grids
  (no merges) come out badly, stop and report back. Merged cells are expected to flatten.
- Toolbar icons and labels (accessible names as in `RichTextEditor`'s `BUTTON_LABELS`).
- File and type names.
