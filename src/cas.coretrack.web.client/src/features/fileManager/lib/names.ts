/** Name rules mirrored from the server (`FileManagerRules`, BR-FMG-002). Client checks are UX only. */

const INVALID = /[\\/:*?"<>|]/;
const MAX_LENGTH = 255;

function hasControlCharacter(value: string): boolean {
  return Array.from(value).some((c) => {
    const code = c.codePointAt(0) ?? 0;
    return code <= 0x1f || (code >= 0x7f && code <= 0x9f);
  });
}

/** The error for `name` after trimming (the server's texts), or null when it is a valid name. */
export function nameError(name: string): string | null {
  const trimmed = name.trim();
  if (trimmed.length === 0) return "Enter a name.";
  if (trimmed.length > MAX_LENGTH) return `The name must be ${MAX_LENGTH} characters or fewer.`;
  if (trimmed === "." || trimmed === ".." || INVALID.test(trimmed) || hasControlCharacter(trimmed)) {
    return 'The name contains invalid characters. It cannot contain \\ / : * ? " < > | or control characters, and cannot be . or ..';
  }
  return null;
}

/**
 * Splits a file name at its last dot for the Rename dialog, which edits the base name only (the server refuses an
 * extension change). The extension keeps its case and dot; a name with no dot, or only a leading dot, has none.
 *
 * @example
 * splitFileName("Report.v2.PDF") // → { base: "Report.v2", extension: ".PDF" }
 * splitFileName("README")        // → { base: "README", extension: "" }
 */
export function splitFileName(fileName: string): { base: string; extension: string } {
  const dot = fileName.lastIndexOf(".");
  if (dot <= 0) return { base: fileName, extension: "" };
  return { base: fileName.slice(0, dot), extension: fileName.slice(dot) };
}

/** The full name sent to the server: the edited base name (trimmed) plus the unchanged extension. */
export function joinFileName(base: string, extension: string): string {
  return `${base.trim()}${extension}`;
}
