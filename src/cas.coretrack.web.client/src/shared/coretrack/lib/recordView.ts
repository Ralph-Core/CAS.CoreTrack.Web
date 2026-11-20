/**
 * Pure helpers for record pages: initials for the avatar, signature slots, the status
 * timeline and date display. No React.
 */

/** One signature slot. Roles are module-defined (Supervisor/Employee, Approver/Head/Trainee...). */
export interface SignatureEntry {
  /** Stable key from the module, e.g. "Supervisor". */
  role: string;
  /** Shown text, e.g. "Supervisor signature". */
  label: string;
  signerName?: string | null;
  /** Server date-time string; absent while the slot is unsigned. */
  signedAt?: string | null;
  /** PNG data URL of the signature image (D5). */
  imageDataUrl?: string | null;
}

export interface TimelineEvent {
  key: string;
  label: string;
  /** Server date-time string. */
  at?: string | null;
  by?: string | null;
  done: boolean;
}

/**
 * Up to two initials from a person's name.
 *
 * @example
 * initials("Juan Dela Cruz") // → "JC"
 * initials("ana")            // → "A"
 * initials("  ")             // → "?"
 */
export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return "?";
  const first = parts[0][0];
  const last = parts.length > 1 ? parts[parts.length - 1][0] : "";
  return (first + last).toUpperCase();
}

/**
 * True only for a base64 PNG data URL (D5, the old portal's format). Anything else (another
 * image type, an SVG, a remote URL, stray markup) is never put in an <img src>.
 *
 * @example
 * isPngDataUrl("data:image/png;base64,iVBORw0KGgo=") // → true
 * isPngDataUrl("data:image/svg+xml;base64,PHN2Zz4=") // → false
 * isPngDataUrl("https://example.com/sig.png")       // → false
 * isPngDataUrl(null)                                // → false
 */
export function isPngDataUrl(value: string | null | undefined): value is string {
  return typeof value === "string" && /^data:image\/png;base64,[A-Za-z0-9+/=]+$/.test(value);
}

/** True once the slot has a signing time. */
export function isSigned(entry: SignatureEntry): boolean {
  return Boolean(entry.signedAt);
}

/**
 * Timeline steps from the signature slots, in the module's order: one step per slot,
 * done when signed. `created` (optional) is put first.
 *
 * @example
 * signatureTimeline([
 *   { role: "Supervisor", label: "Supervisor", signerName: "M. Santos", signedAt: "2026-11-20T09:15:00" },
 *   { role: "Employee", label: "Employee" },
 * ])
 * // → [
 * //   { key: "Supervisor", label: "Signed by Supervisor", at: "2026-11-20T09:15:00", by: "M. Santos", done: true },
 * //   { key: "Employee", label: "Awaiting Employee signature", at: null, by: null, done: false },
 * // ]
 */
export function signatureTimeline(
  signatures: readonly SignatureEntry[],
  created?: { at?: string | null; by?: string | null },
): TimelineEvent[] {
  const steps: TimelineEvent[] = signatures.map((s) => ({
    key: s.role,
    label: isSigned(s) ? `Signed by ${s.label}` : `Awaiting ${s.label} signature`,
    at: s.signedAt ?? null,
    by: s.signerName ?? null,
    done: isSigned(s),
  }));
  if (!created) return steps;
  return [{ key: "created", label: "Record created", at: created.at ?? null, by: created.by ?? null, done: true }, ...steps];
}

/**
 * Display form of a server date-time. A value without an offset is the server's Manila
 * wall-clock time and is shown as written; a value with an offset is shown in Manila time.
 * Unparseable input comes back unchanged.
 *
 * @example
 * formatDateTime("2026-11-20T09:15:00")  // → "Nov 20, 2026, 9:15 AM"
 * formatDateTime("2026-11-20T01:15:00Z") // → "Nov 20, 2026, 9:15 AM"
 * formatDateTime("2026-11-20")           // → "Nov 20, 2026"
 */
export function formatDateTime(value: string): string {
  const dateOnly = /^\d{4}-\d{2}-\d{2}$/.test(value);
  const hasOffset = /(Z|[+-]\d{2}:?\d{2})$/i.test(value);
  const instant = new Date(dateOnly || hasOffset ? value : `${value}Z`);
  if (Number.isNaN(instant.getTime())) return value;
  return new Intl.DateTimeFormat("en-US", {
    timeZone: hasOffset ? "Asia/Manila" : "UTC",
    year: "numeric",
    month: "short",
    day: "numeric",
    ...(dateOnly ? {} : { hour: "numeric", minute: "2-digit" }),
  }).format(instant);
}
