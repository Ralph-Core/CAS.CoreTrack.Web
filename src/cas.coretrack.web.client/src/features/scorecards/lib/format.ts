/**
 * Display formats for Scorecard, as the old portal showed them (tables `MM/dd/yyyy`, record pages
 * `MMMM dd, yyyy`). Pure. Date-only values are parsed as calendar dates (never through UTC), and a
 * server date-time without an offset is Manila wall-clock time, shown as written (ADR 0009).
 */
import { format, isValid, parseISO } from "date-fns";
import type { ScorecardListItemDto } from "@features/scorecards/types";

function show(value: string | null | undefined, pattern: string): string {
  if (!value) return "—";
  const date = parseISO(value);
  return isValid(date) ? format(date, pattern) : value;
}

/** @example shortDate("2026-11-03") // → "11/03/2026" */
export const shortDate = (value: string | null | undefined) => show(value, "MM/dd/yyyy");

/** @example longDate("2026-11-03") // → "November 03, 2026" */
export const longDate = (value: string | null | undefined) => show(value, "MMMM dd, yyyy");

/** @example shiftTime("2026-11-03T08:00:00") // → "11/03/2026 08:00 AM" */
export const shiftTime = (value: string | null | undefined) => show(value, "MM/dd/yyyy hh:mm a");

/** The table's Evaluation Period (old DashboardScorecardDto.EvaluationPeriod). @example "11/01/2026 - 11/30/2026" */
export const periodShort = (start: string, end: string) => `${shortDate(start)} - ${shortDate(end)}`;

/** The record pages' Evaluation Period. @example "November 01, 2026 - November 30, 2026" */
export const periodLong = (start: string, end: string) => `${longDate(start)} - ${longDate(end)}`;

/**
 * My records' client-side search: name, evaluator, department, status and the dates as shown.
 *
 * @example
 * filterRecords(rows, "pend") // → the Pending rows (and any name containing "pend")
 * filterRecords(rows, "  ")   // → rows
 */
export function filterRecords(rows: readonly ScorecardListItemDto[], search: string): ScorecardListItemDto[] {
  const needle = search.trim().toLowerCase();
  if (!needle) return [...rows];
  return rows.filter((row) =>
    [
      String(row.id), row.employeeName, row.evaluatorName, row.departmentName, row.status,
      shortDate(row.evaluationDate), periodShort(row.periodStartDate, row.periodEndDate),
    ].some((text) => text?.toLowerCase().includes(needle)),
  );
}
