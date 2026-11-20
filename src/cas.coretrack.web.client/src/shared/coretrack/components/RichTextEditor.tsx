import { useEffect, useRef, useState } from "react";
import ReactQuill from "react-quill-new";
import { cleanEditorHtml } from "@shared/coretrack/lib/richText";
// Quill's CSS lives only in this lazily loaded chunk, never in the main bundle.
import "react-quill-new/dist/quill.snow.css";
import "./RichTextEditor.css";

/** The props RichTextField passes in. Loaded only through RichTextField's React.lazy. */
export interface RichTextEditorProps {
  value: string;
  onChange: (html: string) => void;
  onBlur?: () => void;
  placeholder?: string;
  readOnly?: boolean;
  labelId: string;
  describedBy?: string;
  invalid?: boolean;
}

// Stable module-level objects: react-quill-new deep-compares `modules` and rebuilds the
// editor when they change.
const MODULES = {
  toolbar: [["bold", "italic", "underline"], [{ list: "ordered" }, { list: "bullet" }], ["link"]],
  // No keyboard trap: Tab leaves the editor (WCAG 2.1.2) instead of inserting a tab or indenting.
  keyboard: {
    bindings: {
      tab: false, "remove tab": false, indent: false, outdent: false,
      "indent code-block": false, "outdent code-block": false,
    },
  },
};
const FORMATS = ["bold", "italic", "underline", "list", "link"];

const BUTTON_LABELS: Record<string, string> = {
  "ql-bold": "Bold",
  "ql-italic": "Italic",
  "ql-underline": "Underline",
  "ql-link": "Insert link",
};

/** Quill's empty document is reported as "" (so `required` works); otherwise the cleaned HTML. */
function normalise(html: string, text: string): string {
  return text.trim().length === 0 ? "" : cleanEditorHtml(html);
}

export default function RichTextEditor({
  value, onChange, onBlur, placeholder, readOnly = false, labelId, describedBy, invalid = false,
}: RichTextEditorProps) {
  const ref = useRef<ReactQuill>(null);
  // What Quill last emitted and what the form received for it. While the form still holds that
  // value, Quill gets its own raw string back; handing it the cleaned one would make it reload
  // its contents (and lose the caret) on every keystroke.
  const [last, setLast] = useState({ raw: "", clean: "" });
  const quillValue = value === last.clean ? last.raw : value;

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
    const toolbar = root.parentElement?.parentElement?.querySelector(".ql-toolbar");
    toolbar?.setAttribute("aria-label", "Formatting");
    toolbar?.querySelectorAll("button").forEach((button) => {
      const known = Object.keys(BUTTON_LABELS).find((name) => button.classList.contains(name));
      if (known) button.setAttribute("aria-label", BUTTON_LABELS[known]);
      else if (button.classList.contains("ql-list")) {
        button.setAttribute("aria-label", button.value === "ordered" ? "Numbered list" : "Bulleted list");
      }
    });
  }, [labelId, describedBy, invalid, readOnly]);

  return (
    <ReactQuill
      ref={ref}
      theme="snow"
      value={quillValue}
      readOnly={readOnly}
      placeholder={placeholder}
      modules={MODULES}
      formats={FORMATS}
      onChange={(html, _delta, _source, editor) => {
        const clean = normalise(html, editor.getText());
        // Bail out when nothing changed: Quill also emits after it loads a new `value`, and HTML
        // that does not round-trip exactly (e.g. a trailing space) would otherwise reload forever.
        setLast((prev) => (prev.raw === html && prev.clean === clean ? prev : { raw: html, clean }));
        if (clean !== value) onChange(clean);
      }}
      onBlur={() => onBlur?.()}
    />
  );
}
