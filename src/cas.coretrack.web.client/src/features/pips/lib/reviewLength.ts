/**
 * BR-PIP-001 / ruling R6: the PIP's review length in weeks, as the server computes it (`PipRules.ReviewLengthWeeks`):
 * inclusive days of the period / 7, rounded half away from zero to 2 decimals. Display only: the client never
 * sends it; the server computes and stores its own. Pure.
 */

/** `PipRules.MaxReviewLength`: `pip.Sessions.ReviewLength` is DECIMAL(5,2). */
export const MAX_REVIEW_LENGTH = 999.99;

const DATE = /^(\d{4})-(\d{2})-(\d{2})$/;

/** Days since 1970-01-01 of a `yyyy-MM-dd` calendar date (no time zone involved), or null. */
function dayNumber(value: string | null | undefined): number | null {
  const match = value ? DATE.exec(value) : null;
  if (!match) return null;
  const ms = Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
  return Number.isNaN(ms) ? null : Math.round(ms / 86_400_000);
}

/**
 * Weeks, 2 decimals, or null while either date is missing or the end is before the start.
 *
 * @example
 * reviewLengthWeeks("2026-12-01", "2026-12-11") // → 1.57 (11 days)
 * reviewLengthWeeks("2026-12-01", "2026-12-14") // → 2 (14 days; shown "2.00")
 * reviewLengthWeeks("2026-12-01", "2026-12-01") // → 0.14
 * reviewLengthWeeks("2026-12-11", "2026-12-01") // → null
 */
export function reviewLengthWeeks(start: string | null | undefined, end: string | null | undefined): number | null {
  const from = dayNumber(start);
  const to = dayNumber(end);
  if (from === null || to === null || to < from) return null;
  const days = to - from + 1;
  // Positive values: Math.round is half away from zero. Hundredths in integers, so 2.00 is exactly 2.
  return Math.round((days * 100) / 7) / 100;
}

/**
 * Two decimals always, as stored ("1.57", "2.00"); an em dash for none.
 *
 * @example
 * formatWeeks(2)    // → "2.00"
 * formatWeeks(1.57) // → "1.57"
 * formatWeeks(null) // → "—"
 */
export function formatWeeks(weeks: number | null | undefined): string {
  return weeks == null ? "—" : weeks.toFixed(2);
}
