/**
 * Period shortcuts for evaluation periods and report filters, in Manila time (UTC+8, no
 * DST) whatever the browser's time zone. Pure: every function takes `now` (default
 * `new Date()`) so results are deterministic for a given instant.
 *
 * Ranges are inclusive ISO dates (`YYYY-MM-DD`), matching the server's `DATE` columns
 * (e.g. `PeriodStartDate` / `PeriodEndDate`).
 */

export const PERIOD_PRESETS = ["thisMonth", "lastMonth", "last3Months"] as const;
export type PeriodPreset = (typeof PERIOD_PRESETS)[number];

export const PERIOD_PRESET_LABELS: Record<PeriodPreset, string> = {
  thisMonth: "This month",
  lastMonth: "Last month",
  last3Months: "Last 3 months",
};

/** Inclusive date range, both ends `YYYY-MM-DD`. */
export interface DateRange {
  start: string;
  end: string;
}

const MANILA_OFFSET_MS = 8 * 60 * 60 * 1000;

function pad(n: number, width = 2): string {
  return String(n).padStart(width, "0");
}

/** `YYYY-MM-DD` for a calendar date; `month` is 1–12. */
export function isoDate(year: number, month: number, day: number): string {
  return `${pad(year, 4)}-${pad(month)}-${pad(day)}`;
}

/**
 * The Manila calendar date at instant `now`.
 *
 * @example
 * manilaDate(new Date("2026-11-30T16:30:00Z")) // → { year: 2026, month: 12, day: 1 } (00:30 in Manila)
 * manilaDate(new Date("2026-11-30T15:59:00Z")) // → { year: 2026, month: 11, day: 30 }
 */
export function manilaDate(now: Date = new Date()): { year: number; month: number; day: number } {
  const shifted = new Date(now.getTime() + MANILA_OFFSET_MS);
  return {
    year: shifted.getUTCFullYear(),
    month: shifted.getUTCMonth() + 1,
    day: shifted.getUTCDate(),
  };
}

/**
 * Today in Manila as `YYYY-MM-DD`.
 *
 * @example
 * manilaToday(new Date("2026-11-30T16:30:00Z")) // → "2026-12-01"
 */
export function manilaToday(now: Date = new Date()): string {
  const { year, month, day } = manilaDate(now);
  return isoDate(year, month, day);
}

/** Moves a (year, 1–12 month) pair by `delta` months. */
function shiftMonth(year: number, month: number, delta: number): { year: number; month: number } {
  const index = year * 12 + (month - 1) + delta;
  return { year: Math.floor(index / 12), month: (index % 12) + 1 };
}

function daysInMonth(year: number, month: number): number {
  return new Date(Date.UTC(year, month, 0)).getUTCDate();
}

/** First to last day of the month `delta` months from the Manila month at `now`. */
function monthRange(now: Date, fromDelta: number, toDelta: number): DateRange {
  const today = manilaDate(now);
  const from = shiftMonth(today.year, today.month, fromDelta);
  const to = shiftMonth(today.year, today.month, toDelta);
  return {
    start: isoDate(from.year, from.month, 1),
    end: isoDate(to.year, to.month, daysInMonth(to.year, to.month)),
  };
}

/**
 * The range a preset stands for at instant `now` (Manila calendar).
 * - This month: the whole current month.
 * - Last month: the whole previous month.
 * - Last 3 months: the two previous full months plus the whole current month.
 *
 * @example
 * const now = new Date("2026-01-15T02:00:00Z"); // 10:00, Jan 15 in Manila
 * presetRange("thisMonth", now)   // → { start: "2026-01-01", end: "2026-01-31" }
 * presetRange("lastMonth", now)   // → { start: "2025-12-01", end: "2025-12-31" }
 * presetRange("last3Months", now) // → { start: "2025-11-01", end: "2026-01-31" }
 * presetRange("lastMonth", new Date("2024-03-10T00:00:00Z")) // → { start: "2024-02-01", end: "2024-02-29" }
 */
export function presetRange(preset: PeriodPreset, now: Date = new Date()): DateRange {
  switch (preset) {
    case "thisMonth":
      return monthRange(now, 0, 0);
    case "lastMonth":
      return monthRange(now, -1, -1);
    case "last3Months":
      return monthRange(now, -2, 0);
  }
}

/**
 * The preset whose range equals `range` at `now`, or `null` for a custom range.
 * Used to highlight the current pill.
 *
 * @example
 * const now = new Date("2026-01-15T02:00:00Z");
 * matchPreset({ start: "2025-12-01", end: "2025-12-31" }, now) // → "lastMonth"
 * matchPreset({ start: "2026-01-05", end: "2026-01-31" }, now) // → null
 * matchPreset(null, now)                                        // → null
 */
export function matchPreset(range: DateRange | null | undefined, now: Date = new Date()): PeriodPreset | null {
  if (!range) return null;
  for (const preset of PERIOD_PRESETS) {
    const candidate = presetRange(preset, now);
    if (candidate.start === range.start && candidate.end === range.end) return preset;
  }
  return null;
}
