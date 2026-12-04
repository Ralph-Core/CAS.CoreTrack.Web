import type { FileItemDto } from "@features/fileManager/types";

/**
 * What the viewer may show inline (BR-FMG-004, ruling R15): the server's own allow-list. Everything else, and
 * always html / svg / js / css / xml, is downloaded, never opened in the app.
 */
const INLINE_TYPES = {
  pdf: { mime: "application/pdf", view: "frame", sandbox: false },
  txt: { mime: "text/plain;charset=utf-8", view: "frame", sandbox: true },
  png: { mime: "image/png", view: "image", sandbox: true },
  jpg: { mime: "image/jpeg", view: "image", sandbox: true },
  jpeg: { mime: "image/jpeg", view: "image", sandbox: true },
  gif: { mime: "image/gif", view: "image", sandbox: true },
} as const;

export type InlineView = "frame" | "image";

function inlineType(extension: string) {
  const key = extension.replace(/^\./, "").toLowerCase();
  return Object.hasOwn(INLINE_TYPES, key) ? INLINE_TYPES[key as keyof typeof INLINE_TYPES] : undefined;
}

/** True when the file opens in the viewer: the server says inline (`viewInline`) AND the extension is on the list. */
export function canViewInline(file: Pick<FileItemDto, "extension" | "viewInline">): boolean {
  return file.viewInline && inlineType(file.extension) !== undefined;
}

/** `frame` (iframe: pdf, txt) or `image`; null when the file is not viewable. */
export function inlineViewOf(extension: string): InlineView | null {
  return inlineType(extension)?.view ?? null;
}

/**
 * The Blob to show: the bytes retyped from OUR extension map, never from the response's content type, so a wrong
 * or hostile type can never make the browser treat the blob as HTML. Null when the extension is not viewable.
 */
export function viewerBlob(bytes: Blob, extension: string): Blob | null {
  const type = inlineType(extension);
  return type ? new Blob([bytes], { type: type.mime }) : null;
}

/**
 * The `sandbox` attribute for the frame: empty (no scripts, no same-origin) for text. A PDF is the exception:
 * Chrome's built-in PDF viewer refuses to run inside ANY sandboxed frame (it shows the "blocked" page, even with
 * allow-scripts and allow-same-origin), so the PDF frame has none. That is safe here because the blob is retyped
 * as application/pdf from our own extension map (never HTML), the server accepted the file only after its content
 * signature matched a PDF, and the PDF viewer, not the page, interprets the bytes. `undefined` = no attribute.
 */
export function frameSandbox(extension: string): "" | undefined {
  return inlineType(extension)?.sandbox === false ? undefined : "";
}
