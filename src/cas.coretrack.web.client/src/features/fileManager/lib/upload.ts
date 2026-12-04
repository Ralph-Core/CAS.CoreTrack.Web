import { fileExtension, formatBytes } from "@shared/coretrack/lib/filePurposes";
import type { AllowedTypeDto } from "@features/fileManager/types";
import { MAX_FILES_PER_UPLOAD } from "@features/fileManager/lib/rules";

/** The dropzone's `accept`: the server's list, lowercase without the dot (ruling R14). */
export function acceptedExtensions(types: readonly AllowedTypeDto[]): string[] {
  return types.map((t) => t.extension.replace(/^\./, "").toLowerCase());
}

/** The dropzone's size cap: the largest per-type limit; `typeSizeProblem` then applies each type's own. */
export function largestLimit(types: readonly AllowedTypeDto[]): number {
  return types.reduce((max, t) => Math.max(max, t.maxBytes), 0);
}

/** "PDF up to 10 MB" lines for the dialog, one per type, in the server's order. */
export function typeLimitLines(types: readonly AllowedTypeDto[]): string[] {
  return types.map((t) => `${t.extension.replace(/^\./, "").toUpperCase()}: up to ${formatBytes(t.maxBytes)}`);
}

/** Why `file` exceeds ITS type's limit (the server's per-type MaxBytes), or null. */
export function typeSizeProblem(file: Pick<File, "name" | "size">, types: readonly AllowedTypeDto[]): string | null {
  const type = types.find((t) => t.extension.replace(/^\./, "").toLowerCase() === fileExtension(file.name));
  return type && file.size > type.maxBytes ? `“${file.name}” is larger than ${formatBytes(type.maxBytes)}.` : null;
}

export interface Selection {
  files: File[];
  /** Messages for files that were left out (over a type's limit, already chosen, past the cap). */
  notes: string[];
}

/**
 * Adds newly chosen files to the selection: skips one already chosen (same name; the server refuses duplicates
 * within a request), one over its type's limit, and anything past the per-request cap of five files.
 */
export function addToSelection(current: readonly File[], incoming: readonly File[], types: readonly AllowedTypeDto[]): Selection {
  const files = [...current];
  const notes: string[] = [];
  for (const file of incoming) {
    const problem = typeSizeProblem(file, types);
    if (problem) notes.push(problem);
    else if (files.some((f) => f.name.toLowerCase() === file.name.toLowerCase())) notes.push(`“${file.name}” is already in the list.`);
    else if (files.length >= MAX_FILES_PER_UPLOAD) notes.push(`Upload at most ${MAX_FILES_PER_UPLOAD} files at a time; “${file.name}” was left out.`);
    else files.push(file);
  }
  return { files, notes };
}

export interface UploadErrors {
  /** Per selected file (by position), from the 400's `files[i]` keys. */
  byIndex: Map<number, string>;
  /** Everything else (the `files` key, `folderId`, ...). */
  general: string[];
}

/** Splits the server's 400 keys into per-file messages and the rest. */
export function splitUploadErrors(errors: Record<string, string[]> | undefined): UploadErrors {
  const byIndex = new Map<number, string>();
  const general: string[] = [];
  for (const [key, messages] of Object.entries(errors ?? {})) {
    const index = /^files\[(\d+)\]$/i.exec(key)?.[1];
    if (index !== undefined && messages[0]) byIndex.set(Number(index), messages.join(" "));
    else general.push(...messages);
  }
  return { byIndex, general };
}
