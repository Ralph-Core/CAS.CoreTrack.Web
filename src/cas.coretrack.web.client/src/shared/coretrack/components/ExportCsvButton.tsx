import { useState } from "react";
import { IconDownload } from "@tabler/icons-react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { csvFileName, toCsv, type CsvColumn } from "@shared/coretrack/lib/csv";
import { manilaToday } from "@shared/coretrack/lib/period";

export interface ExportCsvButtonProps<Row> {
  /** Column headers and how each cell is read from a row. */
  columns: readonly CsvColumn<Row>[];
  /** Rows already on hand. Use `getRows` instead when the export needs its own fetch. */
  rows?: readonly Row[];
  /** Fetches the rows to export (e.g. every page of the current filter). Takes precedence over `rows`. */
  getRows?: () => Promise<readonly Row[]>;
  /** File name base; today's Manila date and `.csv` are appended, e.g. "scorecards-2026-11-21.csv". */
  fileName: string;
  label?: string;
  disabled?: boolean;
}

/** Saves `text` as a file through a Blob link. Browser only. */
function downloadText(text: string, name: string): void {
  const url = URL.createObjectURL(new Blob([text], { type: "text/csv;charset=utf-8" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  link.rel = "noopener";
  document.body.appendChild(link);
  link.click();
  link.remove();
  // Give the browser a moment to start the download before the URL goes away.
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/**
 * The dashboard header's "Export CSV" button. Builds the file on the client (RFC 4180,
 * CRLF, UTF-8 BOM, formula cells neutralised) and downloads it; no server round trip
 * unless `getRows` fetches.
 */
export function ExportCsvButton<Row>({
  columns, rows, getRows, fileName, label = "Export CSV", disabled = false,
}: ExportCsvButtonProps<Row>) {
  const [busy, setBusy] = useState(false);
  const nothingToExport = !getRows && (!rows || rows.length === 0);

  async function exportCsv() {
    setBusy(true);
    try {
      const data = getRows ? await getRows() : (rows ?? []);
      if (data.length === 0) {
        toast.info("There are no records to export.");
        return;
      }
      downloadText(toCsv(data, columns), csvFileName(fileName, manilaToday()));
    } catch {
      toast.error("Could not export the records. Please try again.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <Button
      variant="outline"
      onClick={() => void exportCsv()}
      disabled={disabled || busy || nothingToExport}
      aria-busy={busy || undefined}
    >
      <IconDownload aria-hidden />
      {busy ? "Exporting…" : label}
    </Button>
  );
}
