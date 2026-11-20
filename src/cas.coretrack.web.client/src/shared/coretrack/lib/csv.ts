/**
 * CSV building for "Export CSV". Pure: no DOM. RFC 4180 quoting, CRLF line endings, a
 * UTF-8 BOM so Excel reads names with accents (e.g. "Peña") correctly, and spreadsheet
 * formula injection neutralised.
 */

export type CsvValue = string | number | boolean | Date | null | undefined;

export interface CsvColumn<Row> {
  header: string;
  value: (row: Row) => CsvValue;
}

/** Excel's byte-order mark. Prepended once, at the start of the file. */
export const CSV_BOM = String.fromCharCode(0xfeff);

const FORMULA_TRIGGERS = ["=", "+", "-", "@", "\t", "\r"];

/**
 * One cell, ready to place between commas.
 * - `null`/`undefined` → empty; `Date` → ISO string; numbers and booleans → `String()`.
 * - Text starting with `=`, `+`, `-`, `@`, tab or CR gets a leading `'` so a spreadsheet
 *   shows it as text instead of running it. Leading spaces do not hide a trigger
 *   (`"  =1+1"` is caught too). Numbers are left alone (a negative number is data).
 * - Quoted when it contains a comma, quote, CR or LF; inner quotes are doubled.
 *
 * @example
 * csvCell("Dela Cruz, Juan") // → "\"Dela Cruz, Juan\""
 * csvCell('He said "hi"')    // → "\"He said \"\"hi\"\"\""
 * csvCell("=SUM(A1:A9)")     // → "'=SUM(A1:A9)"
 * csvCell("  =1+1")          // → "'  =1+1"
 * csvCell("-5 days")         // → "'-5 days"
 * csvCell("\tx")             // → "'\tx"
 * csvCell(-5)                // → "-5"
 * csvCell(null)              // → ""
 * csvCell("line 1\nline 2")  // → "\"line 1\nline 2\""
 */
export function csvCell(value: CsvValue): string {
  if (value === null || value === undefined) return "";
  if (typeof value === "number" || typeof value === "boolean") return quoteIfNeeded(String(value));
  let text = value instanceof Date ? value.toISOString() : value;
  if (startsWithFormulaTrigger(text)) text = `'${text}`;
  return quoteIfNeeded(text);
}

/** Tab and CR count as written; every trigger also counts after leading whitespace. */
function startsWithFormulaTrigger(text: string): boolean {
  const trimmed = text.trimStart();
  return FORMULA_TRIGGERS.some((trigger) => text.startsWith(trigger) || trimmed.startsWith(trigger));
}

function quoteIfNeeded(text: string): string {
  return /[",\r\n]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text;
}

/**
 * The whole file: BOM, header row, then one row per item, CRLF between rows (and after the last).
 *
 * @example
 * toCsv([{ name: "Ana", score: 4.5 }], [
 *   { header: "Name", value: (r) => r.name },
 *   { header: "Score", value: (r) => r.score },
 * ])
 * // → CSV_BOM + "Name,Score\r\nAna,4.5\r\n"   (CSV_BOM is U+FEFF)
 */
export function toCsv<Row>(rows: readonly Row[], columns: readonly CsvColumn<Row>[]): string {
  const lines = [columns.map((column) => csvCell(column.header))];
  for (const row of rows) lines.push(columns.map((column) => csvCell(column.value(row))));
  return CSV_BOM + lines.map((cells) => cells.join(",")).join("\r\n") + "\r\n";
}

/**
 * A safe file name ending in `.csv`, with an optional `YYYY-MM-DD` stamp.
 *
 * @example
 * csvFileName("Coaching records", "2026-11-21") // → "coaching-records-2026-11-21.csv"
 * csvFileName("scorecards.csv")                 // → "scorecards.csv"
 */
export function csvFileName(base: string, stamp?: string): string {
  const slug = base
    .replace(/\.csv$/i, "")
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "") || "export";
  return `${stamp ? `${slug}-${stamp}` : slug}.csv`;
}
