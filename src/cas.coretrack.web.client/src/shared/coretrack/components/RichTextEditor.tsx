import { useEffect, useImperativeHandle, useRef, useState, type Ref } from "react";
import ReactQuill, { Quill, type DeltaStatic, type RangeStatic } from "react-quill-new";
import { shrinkImage } from "@shared/coretrack/lib/imageShrink";
import {
  cleanEditorHtml, defaultImageMessages, isBlankText, isEmptyRichText,
  type RichTextFeatures, type RichTextFieldHandle, type RichTextImageMessages, type RichTextLimits,
} from "@shared/coretrack/lib/richText";
// Quill's CSS lives only in this lazily loaded chunk, never in the main bundle.
import "react-quill-new/dist/quill.snow.css";
import "./RichTextEditor.css";

/** The props RichTextField passes in. Loaded only through RichTextField's React.lazy. */
export interface RichTextEditorProps {
  value: string;
  onChange: (html: string) => void;
  onBlur?: () => void;
  placeholder?: string;
  required?: boolean;
  readOnly?: boolean;
  labelId: string;
  describedBy?: string;
  invalid?: boolean;
  features?: RichTextFeatures;
  /** Required when `features.images` is on. */
  limits?: RichTextLimits;
  /** Image refusal messages (the module's server wording). Default: neutral wording from `limits`. */
  imageMessages?: RichTextImageMessages;
  /** A message to show under the editor (an image refused), or null to clear it. */
  onNotice?: (message: string | null) => void;
  /** RichTextField's ref: `focus()` focuses Quill's editable root. */
  ref?: Ref<RichTextFieldHandle>;
  /** See RichTextField's `ignoreLoadChanges`. */
  ignoreLoadChanges?: boolean;
}

const Delta = Quill.import("delta");

// No keyboard trap: Tab leaves the editor (WCAG 2.1.2) instead of inserting a tab or indenting.
// Indent stays off in every mode: the server refuses nested lists, so a pasted one is flattened.
const KEYBOARD = {
  bindings: {
    tab: false, "remove tab": false, indent: false, outdent: false,
    "indent code-block": false, "outdent code-block": false,
  },
};
const BASE_TOOLBAR = [["bold", "italic", "underline"], [{ list: "ordered" }, { list: "bullet" }], ["link"]];
const BASE_FORMATS = ["bold", "italic", "underline", "list", "link"];

// Stable module-level objects: react-quill-new deep-compares `modules` and rebuilds the
// editor when they change.
const MODULES = { toolbar: BASE_TOOLBAR, keyboard: KEYBOARD };
const FORMATS = BASE_FORMATS;

// Every image type a paste or drop may carry reaches the handler, so a GIF or WebP gets a message
// instead of being ignored; shrinkImage accepts PNG and JPEG only.
const IMAGE_MIMETYPES = [
  "image/png", "image/jpeg", "image/gif", "image/webp", "image/bmp", "image/svg+xml", "image/avif",
  "image/tiff", "image/x-icon", "image/heic", "image/heif",
];
const DATA_IMAGE = /^data:image\/(?:png|jpeg);base64,/;

/** Pasted HTML keeps an image only when it is a PNG or JPEG data URL: no remote pictures (tracking pixels). */
function keepDataImages(_node: Node, delta: DeltaStatic): DeltaStatic {
  return new Delta(delta.ops.filter((op) => {
    const insert = op.insert;
    if (typeof insert !== "object" || insert === null || !("image" in insert)) return true;
    return typeof insert.image === "string" && DATA_IMAGE.test(insert.image);
  }));
}

interface EditorConfig {
  modules: Record<string, unknown>;
  formats: string[];
}

const CONFIGS = new Map<string, EditorConfig>();

/**
 * The modules and formats for a feature set, one stable object per set. Formats stay limited to
 * bold, italic, underline, list, link, table and image: no strike, colour, size, align, indent or code,
 * so Quill never emits `<s>` or `style`, and the clipboard drops anything else on paste (server grammar,
 * ruling R9).
 */
function editorConfig(features: RichTextFeatures | undefined): EditorConfig {
  const tables = Boolean(features?.tables);
  const images = Boolean(features?.images);
  if (!tables && !images) return { modules: MODULES, formats: FORMATS };

  const key = `${tables}-${images}`;
  let config = CONFIGS.get(key);
  if (!config) {
    const extra = [...(tables ? ["table"] : []), ...(images ? ["image"] : [])];
    config = {
      modules: {
        toolbar: [...BASE_TOOLBAR, extra],
        keyboard: KEYBOARD,
        ...(tables ? { table: true } : {}),
        ...(images ? { uploader: { mimetypes: IMAGE_MIMETYPES }, clipboard: { matchers: [["img", keepDataImages]] } } : {}),
      },
      formats: [...BASE_FORMATS, ...extra],
    };
    CONFIGS.set(key, config);
  }
  return config;
}

const BUTTON_LABELS: Record<string, string> = {
  "ql-bold": "Bold",
  "ql-italic": "Italic",
  "ql-underline": "Underline",
  "ql-link": "Insert link",
  "ql-table": "Insert table",
  "ql-image": "Insert image",
};

/** The empty document is reported as "" (so `required` works); otherwise the cleaned HTML. */
function normalise(html: string, text: string): string {
  // getText() has no images or tables, so text that is not blank settles it without parsing.
  return isBlankText(text) && isEmptyRichText(html) ? "" : cleanEditorHtml(html);
}

// The parts of Quill's modules used here (getModule returns unknown).
interface UploaderModule {
  upload: (range: RangeStatic, files: FileList | File[]) => void;
  options: { handler: (range: RangeStatic, files: File[]) => void };
}
interface ToolbarModule {
  addHandler: (format: string, handler: () => void) => void;
}
interface TableModule {
  insertTable: (rows: number, columns: number) => void;
}

/** "Insert table": a 3 x 3 table on a line of its own, never splitting the line the caret is on. */
function insertTable(quill: Quill): void {
  const range = quill.getSelection(true);
  const [line] = quill.getLine(range.index);
  if (!line || line.statics.blotName === "table") return; // no table inside a cell
  let index = range.index;
  if (line.length() > 1) {
    index = quill.getIndex(line) + line.length() - 1;
    quill.insertText(index, "\n", "user");
    index += 1;
  }
  quill.setSelection(index, 0, "silent");
  (quill.getModule("table") as TableModule).insertTable(3, 3);
}

export default function RichTextEditor({
  value, onChange, onBlur, placeholder, required = false, readOnly = false, labelId, describedBy, invalid = false,
  features, limits, imageMessages, onNotice, ref: handleRef, ignoreLoadChanges = false,
}: RichTextEditorProps) {
  const ref = useRef<ReactQuill>(null);
  useImperativeHandle(handleRef, () => ({ focus: () => ref.current?.getEditor().root.focus() }), []);
  // Images still being shrunk: they count toward the limit before they are inserted.
  const pending = useRef(0);
  // What Quill last emitted and what the form received for it. While the form still holds that
  // value, Quill gets its own raw string back; handing it the cleaned one would make it reload
  // its contents (and lose the caret) on every keystroke.
  const [last, setLast] = useState({ raw: "", clean: "" });
  const quillValue = value === last.clean ? last.raw : value;
  const config = editorConfig(features);
  const tables = Boolean(features?.tables);
  const images = Boolean(features?.images);

  // Quill owns its DOM: label the editable area and the toolbar buttons for screen readers.
  useEffect(() => {
    const quill = ref.current?.getEditor();
    if (!quill) return;
    const root = quill.root;
    root.setAttribute("role", "textbox");
    root.setAttribute("aria-multiline", "true");
    root.setAttribute("aria-labelledby", labelId);
    if (describedBy) root.setAttribute("aria-describedby", describedBy);
    else root.removeAttribute("aria-describedby");
    if (invalid) root.setAttribute("aria-invalid", "true");
    else root.removeAttribute("aria-invalid");
    root.setAttribute("aria-readonly", String(readOnly));
    if (required) root.setAttribute("aria-required", "true");
    else root.removeAttribute("aria-required");
    const toolbar = root.parentElement?.parentElement?.querySelector(".ql-toolbar");
    toolbar?.setAttribute("aria-label", "Formatting");
    toolbar?.querySelectorAll("button").forEach((button) => {
      const known = Object.keys(BUTTON_LABELS).find((name) => button.classList.contains(name));
      if (known) button.setAttribute("aria-label", BUTTON_LABELS[known]);
      else if (button.classList.contains("ql-list")) {
        button.setAttribute("aria-label", button.value === "ordered" ? "Numbered list" : "Bulleted list");
      }
    });
  }, [labelId, describedBy, invalid, required, readOnly, tables, images]);

  // "Insert table" button.
  useEffect(() => {
    const quill = ref.current?.getEditor();
    if (!quill || !tables) return;
    (quill.getModule("toolbar") as ToolbarModule | undefined)?.addHandler("table", () => insertTable(quill));
  }, [tables]);

  // Images: paste, drop and the "Insert image" picker all go through the uploader's handler.
  useEffect(() => {
    const quill = ref.current?.getEditor();
    if (!quill || !images || !limits) return;
    const uploader = quill.getModule("uploader") as UploaderModule;
    const messages = imageMessages ?? defaultImageMessages(limits);

    uploader.options.handler = (range, files) => {
      // The uploader's drop listener ignores read-only.
      if (!range || !quill.isEnabled()) return;
      onNotice?.(null);
      // BR-SCR-007: images already in the editor (and still being shrunk) count toward the limit.
      const present = quill.root.querySelectorAll("img").length + pending.current;
      if (present + files.length > limits.maxImages) {
        onNotice?.(messages.tooManyImages);
        return;
      }

      // A paste over a selection replaces it now, while `range` still describes that text; the
      // images arrive after the shrink, when the document may have changed.
      if (range.length > 0) {
        quill.deleteText(range.index, range.length, "user");
        quill.setSelection(range.index, 0, "silent");
      }
      // The insertion point follows every edit made while the images shrink (typing before it moves
      // it on, deleting around it pulls it back), so it never lands at a stale index.
      let at = range.index;
      const follow = (delta: DeltaStatic) => { at = delta.transformPosition(at); };
      quill.on("text-change", follow);

      pending.current += files.length;
      void (async () => {
        const urls: string[] = [];
        try {
          for (const file of files) {
            const result = await shrinkImage(file, limits, messages);
            if ("error" in result) onNotice?.(result.error);
            else urls.push(result.dataUrl);
          }
        } finally {
          pending.current -= files.length;
          quill.off("text-change", follow);
        }
        // Unmounted, or locked (e.g. signed) while shrinking: nothing to insert into.
        if (urls.length === 0 || !quill.root.isConnected || !quill.isEnabled()) return;
        const index = Math.min(at, quill.getLength() - 1);
        const caretHere = quill.hasFocus() && quill.getSelection()?.index === index;
        quill.updateContents(urls.reduce((delta, image) => delta.insert({ image }), new Delta().retain(index)), "user");
        // Move the caret past the images only if it was waiting at that spot.
        if (caretHere) quill.setSelection(index + urls.length, 0, "silent");
      })();
    };

    (quill.getModule("toolbar") as ToolbarModule | undefined)?.addHandler("image", () => {
      const input = document.createElement("input");
      input.type = "file";
      input.accept = "image/png,image/jpeg";
      input.multiple = true;
      input.addEventListener("change", () => {
        if (input.files?.length) uploader.upload(quill.getSelection(true), input.files);
      });
      input.click();
    });
  }, [images, limits, imageMessages, onNotice]);

  return (
    <ReactQuill
      ref={ref}
      theme="snow"
      value={quillValue}
      readOnly={readOnly}
      placeholder={placeholder}
      modules={config.modules}
      formats={config.formats}
      onChange={(html, _delta, source, editor) => {
        const clean = normalise(html, editor.getText());
        // Bail out when nothing changed: Quill also emits after it loads a new `value`, and HTML
        // that does not round-trip exactly (e.g. a trailing space) would otherwise reload forever.
        setLast((prev) => (prev.raw === html && prev.clean === clean ? prev : { raw: html, clean }));
        // Quill loads a value with source "api"; typing, paste, image and table inserts are "user".
        if (ignoreLoadChanges && source !== "user") return;
        if (clean !== value) onChange(clean);
      }}
      onBlur={() => onBlur?.()}
    />
  );
}
