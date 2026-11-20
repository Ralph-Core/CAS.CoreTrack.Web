import { useId, useRef, useState, type DragEvent, type ReactNode } from "react";
import { IconUpload } from "@tabler/icons-react";
import { cn } from "@shared/lib/cn";
import {
  FILE_PURPOSES, acceptAttribute, describeExtensions, fileProblem, formatBytes,
  type FilePurpose, type FilePurposeRule,
} from "@shared/coretrack/lib/filePurposes";

export interface FileDropzoneProps {
  /** Server file purpose; gives the accepted extensions and the size limit. */
  purpose: FilePurpose;
  /**
   * Extensions (lower case, no dot) instead of the purpose's list. Required for FileManager,
   * whose allowed types are data (Plan 06). With no extensions at all, nothing is accepted.
   */
  accept?: readonly string[];
  /** Size limit in bytes instead of the purpose's default (never above the server's). */
  maxBytes?: number;
  /** Allow several files at once. Default false. */
  multiple?: boolean;
  /** Receives the files that passed the checks. No upload happens here. */
  onFiles: (files: File[]) => void;
  /** Visible label, e.g. "Supporting Documents". */
  label: string;
  /** Extra text under the accepted types. */
  hint?: ReactNode;
  disabled?: boolean;
  /** Inline error from the form, e.g. "Attach the signed document." */
  error?: string;
  className?: string;
}

/**
 * Drag-and-drop or click (Enter / Space) to choose files. Shows the accepted types and the
 * size limit and rejects other files with a clear message. Client checks are UX only: the
 * server checks the type, size and content again.
 */
export function FileDropzone({
  purpose, accept, maxBytes, multiple = false, onFiles, label, hint, disabled = false, error, className,
}: FileDropzoneProps) {
  const baseId = useId();
  const inputRef = useRef<HTMLInputElement>(null);
  const [dragging, setDragging] = useState(false);
  const [problems, setProblems] = useState<string[]>([]);

  const rule: FilePurposeRule = {
    extensions: accept ?? FILE_PURPOSES[purpose].extensions,
    maxBytes: maxBytes ?? FILE_PURPOSES[purpose].maxBytes,
  };
  const off = disabled || rule.extensions.length === 0;

  function take(list: FileList | null) {
    const files = Array.from(list ?? []);
    if (files.length === 0) return;
    const found: string[] = [];
    if (!multiple && files.length > 1) found.push("Choose one file only.");
    const candidates = multiple ? files : files.slice(0, 1);
    const accepted = candidates.filter((file) => {
      const problem = fileProblem(file, rule);
      if (problem) found.push(problem);
      return !problem;
    });
    setProblems(found);
    if (accepted.length > 0 && (multiple || found.length === 0)) onFiles(accepted);
  }

  function onDrop(event: DragEvent<HTMLButtonElement>) {
    event.preventDefault();
    setDragging(false);
    if (!off) take(event.dataTransfer.files);
  }

  const types = rule.extensions.length > 0 ? describeExtensions(rule.extensions) : null;
  const messages = error ? [error, ...problems] : problems;
  const hintId = `${baseId}-hint`;
  const errorId = `${baseId}-error`;

  return (
    <div className={cn("space-y-1.5", className)}>
      <p id={`${baseId}-label`} className="text-sm font-medium">{label}</p>
      <button
        type="button"
        disabled={off}
        aria-labelledby={`${baseId}-label ${baseId}-action`}
        aria-describedby={messages.length > 0 ? `${hintId} ${errorId}` : hintId}
        aria-invalid={messages.length > 0 || undefined}
        onClick={() => inputRef.current?.click()}
        onDragOver={(event) => {
          event.preventDefault();
          if (!off) setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        data-dragging={dragging || undefined}
        className={cn(
          "flex w-full flex-col items-center justify-center gap-1.5 rounded-lg border-2 border-dashed bg-background px-4 py-6 text-center text-sm transition-colors outline-none",
          "hover:bg-muted focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-60 disabled:hover:bg-background",
          "data-dragging:border-primary/60 data-dragging:bg-primary/5",
          messages.length > 0 ? "border-destructive/60" : "border-border",
        )}
      >
        <IconUpload aria-hidden className="size-6 text-muted-foreground" />
        <span id={`${baseId}-action`} className="font-medium">
          {multiple ? "Drop files here or click to choose" : "Drop a file here or click to choose"}
        </span>
        <span id={hintId} className="text-xs text-muted-foreground">
          {types ? `${types} · up to ${formatBytes(rule.maxBytes)}${multiple ? " each" : ""}` : "No file types are allowed yet."}
          {hint ? <> · {hint}</> : null}
        </span>
      </button>
      <input
        ref={inputRef}
        type="file"
        hidden
        tabIndex={-1}
        accept={acceptAttribute(rule.extensions)}
        multiple={multiple}
        onChange={(event) => {
          take(event.target.files);
          event.target.value = ""; // the same file can be chosen again after a fix
        }}
      />
      {messages.length > 0 ? (
        <ul id={errorId} role="alert" className="space-y-0.5 text-sm text-destructive">
          {messages.map((message) => <li key={message}>{message}</li>)}
        </ul>
      ) : null}
    </div>
  );
}
