# Scorecard Rich Supervisor Comments Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Supervisor Comments accepts formatted text, Excel tables and screenshots, and shows them as entered on the record pages and in the signed PDF.

**Architecture:** The editor (Quill 2 via the shared `RichTextField`) produces HTML with images as PNG/JPEG data URLs. The server sanitises it to an allow-list (Infrastructure, HtmlSanitizer), Application checks the limits on the sanitised result, and the cleaned HTML is stored in the existing `NVARCHAR(MAX)` column. The record pages render it through DOMPurify; the PDF converts the same allow-list to QuestPDF.

**Tech Stack:** .NET 9 (Application / Infrastructure / Web.Server), FluentValidation, Ganss.Xss HtmlSanitizer (+ AngleSharp), QuestPDF 2026.9.1, xUnit + SQLite; React 19 + TypeScript strict, react-quill-new 3.8.3 / Quill 2.0.3, DOMPurify.

**Spec:** `docs/superpowers/specs/2026-11-25-scorecard-rich-comments-design.md` (approved by Ralph 2026-11-25). Read it before Task 1.

## Global Constraints

- Limits (spec §1), the same numbers on both sides: visible text ≤ **4,000** characters; ≤ **6** images; each image ≤ **1,048,576** decoded bytes (1 MB), ≤ **2,000** px wide and ≤ **4,000** px tall (read from the header, never decoded); ≤ **10** tables and ≤ **600** cells in total; whole sanitised HTML ≤ **10,000,000** characters. A comment with only an image or only a table is valid.
- Server check order: sanitise → required → visible text → image count → each image (type, bytes, pixels) → table and cell counts → total length. Limits apply on every save, including edits of migrated comments.
- Allow-list: `p br strong b em i u ol ul li a table thead tbody tr th td img`; `a[href]` only `http`/`https`/`mailto`, with `rel="noopener noreferrer"` and `target="_blank"` forced; `img[src]` only `data:image/png;base64,` or `data:image/jpeg;base64,`; `li[data-list]` only if Quill's output needs it (Task 6 checks). No `style`, `class`, `id`, `colspan`, `rowspan`, event handlers or comments; text of a removed element is kept.
- Legacy rule (one helper per side, same cases): a value is HTML only if, trimmed, it starts with `<p`, `<ol`, `<ul`, `<table` or `<img` (case-insensitive). Otherwise it is plain text: HTML-escaped, each line becomes a `<p>`.
- Only **Supervisor Comments** changes. Agent Comments, emails, lists and the frozen-snapshot rules are untouched. No schema change and no SQL.
- Clean architecture: interfaces and rules in Application, third-party code in Infrastructure, no `try`/`catch` in controllers, `ApiResponse<T>`, validation errors as `ValidationException` (400) keyed `SupervisorComments`.
- `RichTextField` stays backward-compatible: the new features are opt-in and off by default (Coaching, PIP and other modules keep today's toolbar).
- Pages stay ≤ 100 lines (`ScorecardEntryPage.tsx` is 73 now).
- Dependencies: `HtmlSanitizer` (NuGet) in Infrastructure and `dompurify` (npm) in the client, each pinned to an **exact** version: the newest stable release at least two weeks old on the day it is added. Name both in the commit message.
- Never stage Ralph's uncommitted files: `references/**`, `src/cas.coretrack.web.client/src/shared/hooks/use-mobile.ts`, `.playwright-mcp/`. Stage explicit paths. Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Gates per task: `dotnet build CAS.CoreTrack.Web.sln -c Release` (0 warnings) and `dotnet test tests/CAS.CoreTrack.Application.Tests -c Release` when C# changed. Release avoids the Debug files a running API locks. For the client: `npm run build` and `npm run lint` in `src/cas.coretrack.web.client`. The client has no unit-test runner, so client checks are build, lint and the browser checks named in the tasks.
- CoreTrack has no scorecard **edit page** yet (only the API's `PUT`). The spec's "edit form converts legacy text on load" is therefore not built here. The server's legacy rule covers API edits.

## Review Focus

1. **Pasting from Excel while the editor is empty, then deleting all text but keeping the table.** Expected: the field counts as filled and submits. Covered in Task 6 (`isEmptyRichText` false for a table-only value) and Task 4 (`Table_only_comment_is_accepted`).
2. **A pasted screenshot over 1 MB even after shrinking** (a large, detailed full-HD capture). Expected: a clear inline message and nothing inserted, never a silently broken image. Covered in Task 6, browser step.
3. **HTML pasted from a web page with remote images, inline styles and scripts.** Expected: the text survives and everything else is removed, on the client *and* the server. Covered in Task 3 (`Web_page_paste_keeps_text_only`) and Task 6 (the clipboard matcher).
4. **A migrated plain-text comment containing `<` or `&`,** e.g. `Score < 80 & late`. Expected: shown literally on the page and in the PDF. Covered in Task 2 (`PlainTextToHtml_escapes`) and Task 5 (`Legacy_plain_text_with_angle_brackets_renders`).
5. **A screenshot taller than a PDF page.** Expected: the whole image appears, scaled to fit one page, and the PDF still renders. Covered in Task 5 (`Tall_image_is_scaled_onto_one_page`).

---

### Task 1: Shared image header readers

**Files:**
- Create: `src/CAS.CoreTrack.Application/Common/Images/ImageHeaders.cs`
- Modify: `src/CAS.CoreTrack.Application/Common/Records/SignatureImage.cs` (its PNG reading delegates to `ImageHeaders`; public API and behaviour unchanged)
- Test: `tests/CAS.CoreTrack.Application.Tests/Records/ImageHeadersTests.cs`

**Interfaces:**
- Produces (namespace `CAS.CoreTrack.Application.Common.Images`):
  - `public static class ImageHeaders`
  - `bool TryReadPngSize(ReadOnlySpan<byte> bytes, out int width, out int height)`: moved from `SignatureImage`; `SignatureImage.TryReadPngSize` stays as a forwarder so existing callers compile.
  - `bool TryReadJpegSize(ReadOnlySpan<byte> bytes, out int width, out int height)`: walks JPEG markers from `FF D8` to the first SOF marker (`C0`–`CF` except `C4`, `C8`, `CC`) and reads its height and width. Returns false on a missing SOI, truncation, or a marker length that runs past the end.
  - `bool TryParseDataUrl(string? value, out string mimeType, out byte[] bytes)`: accepts only `data:image/png;base64,` and `data:image/jpeg;base64,` (case-sensitive prefix) with valid base64 (`Convert.TryFromBase64String`). `mimeType` is `"image/png"` or `"image/jpeg"`.

- [ ] **Step 1: Write the failing tests** in `ImageHeadersTests.cs`:
  - `Png_size_is_read` (use `TestPngs.Header(640, 480)`): `(640, 480)`.
  - `Jpeg_baseline_size_is_read`: a hand-built minimal JPEG (`FF D8`, an `FF E0` APP0 segment, then `FF C0` with height 300 and width 1200): `(1200, 300)`.
  - `Jpeg_progressive_size_is_read`: the same with `FF C2`.
  - `Jpeg_bomb_header_is_read_without_decoding`: SOF0 with 40000 × 40000: `(40000, 40000)` returned. Rejecting it is Task 2's job.
  - `Truncated_or_foreign_bytes_are_refused`: `[]`, `FF D8` alone, PNG bytes given to the JPEG reader, a segment length past the end: all false.
  - `Data_url_png_and_jpeg_are_parsed`, and `Data_url_gif_svg_webp_and_bad_base64_are_refused`: `data:image/gif;base64,R0lG`, `data:image/svg+xml;base64,PHN2Zz4=`, `data:image/webp;base64,UklG`, and `data:image/png;base64,***` are all false.
- [ ] **Step 2: Run and see them fail.** `dotnet test tests/CAS.CoreTrack.Application.Tests -c Release --filter ImageHeadersTests`: compile error, `ImageHeaders` missing.
- [ ] **Step 3: Implement `ImageHeaders`** as specified; make `SignatureImage` call `ImageHeaders.TryReadPngSize`.
- [ ] **Step 4: Run** `--filter "ImageHeadersTests|SignatureImageTests"`: all pass, and the existing signature tests are unchanged.
- [ ] **Step 5: Commit** `feat(common): shared PNG/JPEG header and data-URL readers`.

### Task 2: Rich-text rules (Application)

**Files:**
- Create: `src/CAS.CoreTrack.Application/Common/Text/RichText.cs`
- Create: `src/CAS.CoreTrack.Application/Common/Text/IRichTextSanitizer.cs`
- Test: `tests/CAS.CoreTrack.Application.Tests/Text/RichTextTests.cs`

**Interfaces:**
- Consumes: `ImageHeaders.TryParseDataUrl`, `TryReadPngSize`, `TryReadJpegSize` (Task 1).
- Produces (namespace `CAS.CoreTrack.Application.Common.Text`):
  - `public interface IRichTextSanitizer { RichTextContent Sanitize(string? input); }`
  - `public sealed record RichTextContent(string Html, int TextLength, int TableCount, int CellCount, IReadOnlyList<string> ImageSources)`. `TextLength` is the visible text with whitespace runs collapsed, trimmed. `ImageSources` are the `src` values that survived sanitising.
  - `public sealed record RichTextLimits(int MaxTextLength, int MaxImages, int MaxImageBytes, int MaxImageWidth, int MaxImageHeight, int MaxTables, int MaxCells, int MaxTotalLength)`
  - `public sealed record RichTextMessages(string Required, string TextTooLong, string TooManyImages, string BadImage, string ImageTooLarge, string TooManyTables, string TooLarge)`: each module supplies its own wording.
  - `public static class RichText`:
    - `bool IsHtml(string? value)`: the legacy rule.
    - `string PlainTextToHtml(string text)`: escapes `& < > " '`, splits on `\r\n|\n|\r`, and wraps each line in `<p>…</p>`. An empty line becomes `<p><br></p>`.
    - `bool IsEmpty(RichTextContent content)`: true when `TextLength == 0 && ImageSources.Count == 0 && TableCount == 0`.
    - `string? Check(RichTextContent content, RichTextLimits limits, RichTextMessages messages)`: the first failing message in the Global Constraints order, or null.

- [ ] **Step 1: Write the failing tests** in `RichTextTests.cs`:
  - `IsHtml_follows_the_legacy_rule` (Theory): true for `"<p>a</p>"`, `"  <TABLE>"`, `"<img src=x>"`, `"<ol><li>a</li></ol>"`; false for `"<b>urgent</b> see below"`, `"Score < 80"`, `""`, `null`, `"plain"`.
  - `PlainTextToHtml_escapes`: `"Score < 80 & late\nnext"` gives `"<p>Score &lt; 80 &amp; late</p><p>next</p>"`.
  - `Check_passes_at_every_limit`: text 4000, 6 PNG images each exactly 2000 × 4000 and 1,048,576 bytes (`TestPngs.Header` padded), 10 tables, 600 cells, total length 10,000,000: null.
  - `Check_reports_the_first_failure_in_order` (Theory, one case per limit, each one over): text 4001 gives `TextTooLong`; 7 images gives `TooManyImages`; a GIF source gives `BadImage`; a PNG of 2001 × 10 gives `ImageTooLarge`; 4001 tall gives `ImageTooLarge`; 1,048,577 bytes gives `ImageTooLarge`; a JPEG header of 40000 × 40000 gives `ImageTooLarge`; 11 tables gives `TooManyTables`; 601 cells gives `TooManyTables`; total 10,000,001 gives `TooLarge`; an empty content gives `Required`. A content with both 4001 text and 7 images gives `TextTooLong` (order).
  - `Image_only_and_table_only_are_not_empty`.
- [ ] **Step 2: Run** `--filter RichTextTests`: fails to compile.
- [ ] **Step 3: Implement** `RichText`, the records and the interface.
- [ ] **Step 4: Run** `--filter RichTextTests`: pass.
- [ ] **Step 5: Commit** `feat(common): rich-text limits and legacy rule`.

### Task 3: HTML sanitiser (Infrastructure)

**Files:**
- Modify: `src/CAS.CoreTrack.Infrastructure/CAS.CoreTrack.Infrastructure.csproj` (add `HtmlSanitizer`, exact version per Global Constraints)
- Create: `src/CAS.CoreTrack.Infrastructure/Text/HtmlRichTextSanitizer.cs`
- Modify: `src/CAS.CoreTrack.Infrastructure/DependencyInjection.cs` (`services.AddSingleton<IRichTextSanitizer, HtmlRichTextSanitizer>();`)
- Modify: `docs/SECURITY-NOTES.md`: mark the "Rich text is not sanitised on the server yet" line resolved (2026-11-25), naming the class and the allow-list.
- Test: `tests/CAS.CoreTrack.Application.Tests/Text/HtmlRichTextSanitizerTests.cs`

**Interfaces:**
- Consumes: `IRichTextSanitizer`, `RichTextContent`, `RichText.IsHtml`, `RichText.PlainTextToHtml` (Task 2).
- Produces: `public sealed class HtmlRichTextSanitizer : IRichTextSanitizer`, thread-safe and registered as a singleton. When `!RichText.IsHtml(input)`, it sanitises `RichText.PlainTextToHtml(input)`; null gives an empty `Html`. It measures the result with AngleSharp (comes with HtmlSanitizer). `TextLength` collapses whitespace in `TextContent`. Each `td`/`th` counts as a cell. Only surviving `img[src]` values are listed.

- [ ] **Step 1: Write the failing tests** in `HtmlRichTextSanitizerTests.cs`:
  - `Script_handlers_styles_and_frames_are_removed` (Theory): `<p onclick=x>a</p>`, `<p style="color:red">a</p>`, `<p><script>alert(1)</script>a</p>`, `<iframe src=x></iframe><p>a</p>`, `<p><svg onload=x></svg>a</p>`, `<p class=x id=y>a</p>`. Each gives `Html == "<p>a</p>"`.
  - `Links_keep_safe_schemes_only`: `<p><a href="https://x.test">x</a></p>` gives an `a` with `href="https://x.test"`, `rel="noopener noreferrer"` and `target="_blank"`. `javascript:alert(1)` and `data:text/html,...` hrefs lose the `href`.
  - `Images_keep_png_and_jpeg_data_urls_only`: a PNG data URL and a JPEG data URL survive and appear in `ImageSources`. `https://x.test/a.png`, `data:image/gif;base64,R0lG` and `data:image/svg+xml;base64,PHN2Zz4=` are removed and not listed.
  - `Tables_survive_without_spans`: `<table><tbody><tr><td colspan=2 style=x>a</td></tr></tbody></table>` gives `<table><tbody><tr><td>a</td></tr></tbody></table>`, with `TableCount == 1` and `CellCount == 1`.
  - `Web_page_paste_keeps_text_only` (Review Focus 3): `<div style=x><span class=y>Hello</span><img src="https://t.test/p.gif"><p>World</p></div>`. The text `Hello` and `World` survives, with no `div`, `span`, `style` or `img`.
  - `Plain_text_is_escaped_into_paragraphs`: `"a < b\nc"` gives `"<p>a &lt; b</p><p>c</p>"`.
  - `Text_length_counts_visible_text`: `<p>ab</p><p> c </p>` gives `TextLength` 4 ("ab c").
- [ ] **Step 2: Run** `--filter HtmlRichTextSanitizerTests`: fails to compile.
- [ ] **Step 3: Add the package, implement the class, register it, and update `SECURITY-NOTES.md`.**
- [ ] **Step 4: Run** `--filter HtmlRichTextSanitizerTests`: pass. Release build of the solution: 0 warnings.
- [ ] **Step 5: Commit** `feat(infra): rich-text sanitiser (HtmlSanitizer <version>)`.

### Task 4: Scorecard saves sanitised Supervisor Comments

**Files:**
- Modify: `src/CAS.CoreTrack.Application/Features/Scorecards/ScorecardValidators.cs`:
  - add the messages and limits;
  - Create and Update keep the "required" rule on the raw value;
  - replace `MaximumLength(MaxCommentLength)` for **SupervisorComments** with `MaximumLength(ScorecardRules.MaxRawSupervisorCommentsLength)` (12,000,000) and message `SupervisorCommentsTooLarge`. That cap stops oversized input before it reaches the sanitiser.
  - `AgentComments` rules are untouched.
- Modify: `src/CAS.CoreTrack.Application/Features/Scorecards/ScorecardService.cs`: inject `IRichTextSanitizer`. `CreateAsync` and `UpdateAsync` call a private `string CleanSupervisorComments(string? raw)`, which:
  1. sanitises;
  2. runs `RichText.Check` with `ScorecardRules.SupervisorCommentLimits` and `ScorecardRules.SupervisorCommentMessages`;
  3. on a message, throws `new ValidationException(new Dictionary<string, string[]> { ["SupervisorComments"] = [message] })`;
  4. otherwise returns `content.Html`, which is what gets stored.

  In `UpdateAsync`, clean the comments only after `EnsureCanEditAsync`, so a 404 or 409 wins over a 400.
- Modify: `tests/CAS.CoreTrack.Application.Tests/Scorecard/ScorecardDb.cs`: register `services.AddSingleton<IRichTextSanitizer, HtmlRichTextSanitizer>();`.
- Modify: `docs/BUSINESS-RULES.md`: add **BR-SCR-007**: Supervisor Comments is rich text (formatting, tables, PNG/JPEG screenshots) with the Global Constraints limits, sanitised on save, shown as entered on the record pages and in the PDF. Mark it NEW in CoreTrack (the old portal used plain text, `ScorecardForm.jsx:386`, `ScorecardDocumentHelper.cs:455`). Source: Ralph 2026-11-25.
- Modify: `docs/modules/scorecard.md`:
  - **gotchas:** the limits, the legacy rule, and the PDF scaling of tall images;
  - **preconditions:** production IIS `maxAllowedContentLength` must stay above 12 MB.
- Test: `tests/CAS.CoreTrack.Application.Tests/Scorecard/ScorecardServiceTests.cs`, `ScorecardValidatorTests.cs`

**Interfaces:**
- Consumes: `IRichTextSanitizer`, `RichText`, `RichTextLimits`, `RichTextMessages` (Task 2); `HtmlRichTextSanitizer` (Task 3, tests only).
- Produces:
  - `ScorecardRules.SupervisorCommentLimits` (the Global Constraints values) and `ScorecardRules.SupervisorCommentMessages`.
  - New `ScorecardMessages` constants, worded like the existing ones:
    - `SupervisorCommentsTooLong` stays "Supervisor comments must be 4,000 characters or fewer." (it now counts visible text);
    - `SupervisorCommentsTooManyImages` = "Supervisor comments can hold at most 6 images.";
    - `SupervisorCommentsBadImage` = "Images in supervisor comments must be PNG or JPEG.";
    - `SupervisorCommentsImageTooLarge` = "Each image in supervisor comments must be at most 1 MB and 2,000 × 4,000 pixels.";
    - `SupervisorCommentsTooManyTables` = "Supervisor comments can hold at most 10 tables and 600 cells.";
    - `SupervisorCommentsTooLarge` = "Supervisor comments are too large. Remove some images or tables."
  - Task 7 copies these exact strings.

- [ ] **Step 1: Write the failing tests** in `ScorecardServiceTests.cs`, using `CreateAsync`, `NewScorecard` and `Edit`:
  - `BR_SCR_007_create_stores_the_sanitised_comment`: comments `<p onclick=x>Keep <script>x</script>it up</p>` are stored as `<p>Keep it up</p>` (read with `_db.Text`).
  - `BR_SCR_007_image_only_comment_is_accepted`: `<p><img src="{TestPngs.DataUrl}"></p>` creates successfully.
  - `Table_only_comment_is_accepted` (Review Focus 1).
  - `BR_SCR_007_seven_images_are_refused`: `ValidationException` whose `Errors["SupervisorComments"]` is `[ScorecardMessages.SupervisorCommentsTooManyImages]`, and nothing is stored.
  - `BR_SCR_007_comment_that_sanitises_to_nothing_is_required`: `<script>x</script>` gives `SupervisorCommentsRequired`.
  - `BR_SCR_007_legacy_plain_text_edit_is_stored_as_escaped_html`: an edit with `"Score < 80\nok"` stores `<p>Score &lt; 80</p><p>ok</p>`.
  - `BR_SIG_002_edit_after_signing_is_409_even_with_bad_comments`: sign, then edit with 7 images: `ConflictException`.
  - In `ScorecardValidatorTests.cs`, `Raw_supervisor_comments_over_the_ceiling_are_refused`: 12,000,001 characters gives `SupervisorCommentsTooLarge`. The test that sends 4,001 plain characters to the validator now expects **no** validator error, because the 4,000 text cap moved to the service. Update that existing assertion.
- [ ] **Step 2: Run** `--filter "ScorecardServiceTests|ScorecardValidatorTests"`: the new tests fail.
- [ ] **Step 3: Implement** the validator, service, `ScorecardDb` and doc changes above.
- [ ] **Step 4: Run** the full suite in Release: all pass (946 + new).
- [ ] **Step 5: Commit** `feat(scr): sanitise and limit rich Supervisor Comments (BR-SCR-007)`.

### Task 5: Rich Supervisor Comments in the PDF

**Files:**
- Create: `src/CAS.CoreTrack.Infrastructure/Documents/Pdf/RichTextPdf.cs`
- Modify: `src/CAS.CoreTrack.Infrastructure/Documents/Pdf/ScorecardDocument.cs:237-238`. The Supervisor Comments item calls `RichTextPdf.Compose`. Agent Comments stays `Text(...)`.
- Test: `tests/CAS.CoreTrack.Application.Tests/Documents/RichTextPdfTests.cs`

**Interfaces:**
- Consumes: `RichText.IsHtml` (Task 2); `ImageHeaders` (Task 1); `QuestPdfRendererTests.Detail(...)` for a full scorecard model.
- Produces: `internal static class RichTextPdf` with `void Compose(IContainer container, string? stored, string emptyText = "N/A")`.
  - **Empty or whitespace:** `emptyText`.
  - **Legacy plain text** (`!RichText.IsHtml`): `Text(stored)`, exactly as today.
  - **HTML,** parsed with AngleSharp and mapped as in spec §5:
    - `p`: a paragraph;
    - `strong`/`b`: bold; `em`/`i`: italic; `u`: underline;
    - `ol`/`ul` > `li`: numbered or bulleted rows, indented 12pt;
    - `table`: a `Table` with relative columns equal to the widest row, a 0.5pt border, `th` bold, short rows padded with empty cells;
    - `img`: parsed with `ImageHeaders`, size-checked against 2000 × 4000, then `Image(bytes).FitArea()` inside a container whose height is limited to the space left on the page. A bad image gives the line `[image could not be shown]`;
    - `a`: its text;
    - anything else: its text.
  - If conversion throws, the method composes `Text` of the HTML's text content instead, so it never throws.

- [ ] **Step 1: Write the failing tests** in `RichTextPdfTests.cs`. Each renders a full `ScorecardDocument` whose `SupervisorComments` is the case's value, and asserts that the bytes start with `%PDF`:
  - `Formatting_list_table_and_images_render`: bold, italic and underline; an `ol` and a `ul`; a table with rows of 3 and 2 cells and a `th` header row; two PNG images.
  - `Tall_image_is_scaled_onto_one_page` (Review Focus 5): a 1600 × 4000 PNG, generated in the test with QuestPDF's or SkiaSharp's encoder, the way `TestPngs` builds its images.
  - `Bad_image_does_not_throw`: `<p><img src="data:image/png;base64,AAAA"></p>`.
  - `Legacy_plain_text_with_angle_brackets_renders` (Review Focus 4): `"Score < 80 & late\nsecond line"`.
  - `Empty_comment_renders_NA`.
  - `Writes_a_sample_for_review`: writes the "everything" case to `Path.Combine(Path.GetTempPath(), "coretrack-rich-comments-sample.pdf")` and asserts the file exists. Never committed. The controller opens it for a visual check.
- [ ] **Step 2: Run** `--filter RichTextPdfTests`: fails to compile.
- [ ] **Step 3: Implement `RichTextPdf` and wire it into `ScorecardDocument`.**
- [ ] **Step 4: Run** the full suite in Release: all pass. Open the sample PDF. The table, both lists, the formatting and both images should be visible, and the tall image should fit on one page.
- [ ] **Step 5: Commit** `feat(scr): render rich Supervisor Comments in the PDF`.

### Task 6: Editor support for tables and images

**Files:**
- Modify: `src/cas.coretrack.web.client/src/shared/coretrack/components/RichTextField.tsx` (new optional props `features` and `limits`, passed through)
- Modify: `src/cas.coretrack.web.client/src/shared/coretrack/components/RichTextEditor.tsx` (feature-dependent modules, formats, toolbar, uploader, clipboard matcher, `normalise`)
- Modify: `src/cas.coretrack.web.client/src/shared/coretrack/components/RichTextEditor.css` (table borders and scroll, `img { max-width: 100%; height: auto }`)
- Modify: `src/cas.coretrack.web.client/src/shared/coretrack/lib/richText.ts`
- Create: `src/cas.coretrack.web.client/src/shared/coretrack/lib/imageShrink.ts`

**Interfaces:**
- Produces:
  - `RichTextField` props: `features?: { tables?: boolean; images?: boolean }`, default `{}`; `limits?: RichTextLimits`, which the editor needs only when images are on.
  - In `shared/coretrack/lib/richText.ts`:
    - `interface RichTextLimits { maxTextLength: number; maxImages: number; maxImageBytes: number; maxImageWidth: number; maxImageHeight: number; maxTables: number; maxCells: number; maxTotalLength: number }`;
    - `isRichHtml(value: string | null | undefined): boolean`: the legacy rule, with the same cases as Task 2;
    - `plainTextToHtml(text: string): string`;
    - `analyzeRichText(html: string): { textLength: number; images: number; tables: number; cells: number; totalLength: number }`, using `DOMParser`;
    - `isEmptyRichText(html: string): boolean`: no text, no image, no table.
  - In `imageShrink.ts`: `shrinkImage(file: File, limits: RichTextLimits): Promise<{ dataUrl: string } | { error: string }>`. It accepts `image/png` and `image/jpeg` only. It scales to at most 1,600 px wide and the limit's height, keeping the aspect ratio. It encodes PNG first, then JPEG at quality 0.85 when the PNG is over `maxImageBytes`. Errors use Task 4's wording.

- [ ] **Step 1: Check the built-in table module against an Excel paste** (spec, "Left to the builder"). Enable `table: true` in a scratch copy of the editor's modules. On the `/dev` inputs demo page, dispatch a `paste` event whose `DataTransfer` carries the `text/html` Excel puts on the clipboard: an `<html xmlns:x="urn:schemas-microsoft-com:office:excel">` document with a `<table>` of 3 × 4 cells, `mso-` styles and `<col>` tags. Expected: a 3 × 4 table in the editor. If a plain grid does not come through as a table, **stop and report**. Do not add a plugin. Also record whether Quill's semantic HTML uses `li[data-list]`, and tell the controller, so Task 3's allow-list can be adjusted.
- [ ] **Step 2: Implement** the props, modules and helpers:
  - `features.tables` adds Quill's `table` module and format, plus a toolbar button "Insert table" that inserts a 3 × 3 table.
  - `features.images` adds the `image` format, a toolbar button "Insert image" (opens a file picker), and an `uploader` handler for paste, drop and the picker. The handler:
    1. refuses an image beyond `limits.maxImages` with Task 4's message, shown under the editor;
    2. otherwise runs `shrinkImage` and inserts the result.
  - A clipboard matcher for `IMG` drops any `src` that is not a PNG/JPEG data URL.
  - `normalise` returns `""` only when `isEmptyRichText`.
  - Existing uses without `features` keep today's toolbar exactly.
- [ ] **Step 3: Verify.** `npm run build` and `npm run lint` pass. Browser checks, mock mode on the `/dev` inputs demo with both features on:
  - the Step 1 Excel paste gives a table;
  - pasting a PNG gives an inline image of at most 1,600px;
  - a seventh image shows the "at most 6 images" message;
  - a large photo over 1 MB after shrinking shows the size message, with nothing inserted (Review Focus 2);
  - pasting `<p>Hi<img src="https://x.test/a.png"></p>` keeps "Hi" and no image;
  - a table-only value is not empty (Review Focus 1);
  - existing demo editors without `features` look unchanged.
- [ ] **Step 4: Commit** `feat(client): opt-in tables and images for RichTextField`.

### Task 7: Scorecard form and record pages

**Files:**
- Modify: `src/cas.coretrack.web.client/package.json` (add `dompurify`, exact version per Global Constraints)
- Create: `src/cas.coretrack.web.client/src/shared/coretrack/components/RichTextView.tsx`
- Create: `src/cas.coretrack.web.client/src/features/scorecards/lib/commentLimits.ts`
- Modify: `src/cas.coretrack.web.client/src/features/scorecards/schema.ts` (Supervisor Comments rules and messages)
- Modify: `src/cas.coretrack.web.client/src/features/scorecards/pages/ScorecardEntryPage.tsx` (the `Textarea` becomes a `Controller` with `RichTextField features={{ tables: true, images: true }} limits={SUPERVISOR_COMMENT_LIMITS} minHeight="12rem"`, keeping the label, the required asterisk and the error placement)
- Modify: `src/cas.coretrack.web.client/src/features/scorecards/components/RecordPanels.tsx` (`CommentBlock` gains `rich?: boolean`; when set, it renders `RichTextView`)
- Modify: `src/cas.coretrack.web.client/src/features/scorecards/components/ScorecardRecordShell.tsx:58` (`rich` on Supervisor Comments only)
- Modify: `src/cas.coretrack.web.client/src/mocks/scorecards.ts` (one mock record whose Supervisor Comments has a table and a small PNG, so the record page can be checked in mock mode)

**Interfaces:**
- Consumes: `RichTextField` `features`/`limits`; `isRichHtml`, `analyzeRichText`, `isEmptyRichText` (Task 6); the Task 4 message strings.
- Produces:
  - `SUPERVISOR_COMMENT_LIMITS: RichTextLimits`, with the Global Constraints values (the same numbers as `ScorecardRules.SupervisorCommentLimits`).
  - `RichTextView({ value }: { value: string | null | undefined })`:
    - plain text (`!isRichHtml`) renders with `whitespace-pre-line`;
    - HTML is passed through `DOMPurify.sanitize(value, { ALLOWED_TAGS: [the allow-list], ALLOWED_ATTR: ['href', 'src', 'rel', 'target'], ALLOWED_URI_REGEXP })`, which allows only `https?:`, `mailto:` and PNG/JPEG data URLs, and then through `dangerouslySetInnerHTML`;
    - tables are bordered with a bold header and scroll horizontally on phones; images use `max-width: 100%`;
    - empty shows "—".

- [ ] **Step 1: Implement** the files above. The schema's `supervisorComments` uses `.test()` with `isEmptyRichText` for required and `analyzeRichText` for each limit, in the server's order, with the same messages. `ScorecardEntryPage.tsx` stays ≤ 100 lines.
- [ ] **Step 2: Verify.** `npm run build` and `npm run lint` pass. Browser checks in mock mode:
  - submitting an empty editor shows "Supervisor comments are required.";
  - a form with a pasted table and a screenshot submits, and the mock accepts it;
  - the mock record with a table and image renders on the record page at 1280px and at 390px, with the table scrolling and no page-level sideways scroll;
  - a legacy plain-text mock comment keeps its line breaks;
  - the acknowledge page shows the same rich comment.
- [ ] **Step 3: End-to-end against the real API** (controller, with Ralph's running API on dev `.4`): create a scorecard with a pasted Excel table and a screenshot, then open its record page and download the PDF. The comment must look the same in both.
- [ ] **Step 4: Commit** `feat(scr-client): rich Supervisor Comments on the form and record pages (dompurify <version>)`.
