import { formatDateTime } from "@shared/coretrack/lib/recordView";

const MINUTE = 60_000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;

/**
 * The instant a server time stands for. A value without an offset is Manila wall-clock time
 * (ADR 0009), so "+08:00" is appended instead of letting the browser read it as its own local
 * time. Fractions past milliseconds (.NET writes up to 7 digits) are cut to 3 for every engine.
 */
function toInstant(at: string): Date {
  const value = at.trim();
  if (/^\d{4}-\d{2}-\d{2}$/.test(value)) return new Date(`${value}T00:00:00+08:00`);
  const trimmed = value.replace(/(\.\d{3})\d+/, "$1");
  const hasOffset = /(Z|[+-]\d{2}:?\d{2})$/i.test(trimmed);
  return new Date(hasOffset ? trimmed : `${trimmed}+08:00`);
}

/**
 * How long ago `at` was, as of `now`, whatever the viewer's own timezone.
 *
 * relativeTime("2026-11-24T09:50:00", new Date("2026-11-24T10:00:00+08:00")) // → "10 min ago"
 * relativeTime("2026-11-24T07:00:00", new Date("2026-11-24T10:00:00+08:00")) // → "3 hr ago"
 * relativeTime("2026-11-23T09:00:00", new Date("2026-11-24T10:00:00+08:00")) // → "1 day ago"
 * relativeTime("2026-11-10T09:00:00", new Date("2026-11-24T10:00:00+08:00")) // → "Nov 10, 2026, 9:00 AM"
 * A future time reads "just now" (never "in -3 min"); an unparseable one is returned as is.
 */
export function relativeTime(at: string, now: Date): string {
  const instant = toInstant(at);
  const elapsed = now.getTime() - instant.getTime();
  if (Number.isNaN(elapsed)) return at;
  if (elapsed < MINUTE) return "just now";
  if (elapsed < HOUR) return `${Math.floor(elapsed / MINUTE)} min ago`;
  if (elapsed < DAY) return `${Math.floor(elapsed / HOUR)} hr ago`;
  if (elapsed < 7 * DAY) {
    const days = Math.floor(elapsed / DAY);
    return days === 1 ? "1 day ago" : `${days} days ago`;
  }
  return formatDateTime(at);
}
