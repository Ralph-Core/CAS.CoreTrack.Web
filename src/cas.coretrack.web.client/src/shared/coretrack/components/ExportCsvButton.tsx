import { useState, type ReactNode } from "react";
import { IconDownload } from "@tabler/icons-react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import {
  Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle,
} from "@shared/components/ui/dialog";
import { csvFileName, toCsv, type CsvColumn } from "@shared/coretrack/lib/csv";
import { saveBlob } from "@shared/coretrack/lib/download";
import { manilaToday } from "@shared/coretrack/lib/period";

export interface ExportCsvConfirm {
  /** Default "Export to CSV". */
  title?: string;
  description: ReactNode;
  /** Default "Export". */
  confirmLabel?: string;
}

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
  /** Ask first (e.g. the old portal's "You are about to export all N records…"). Omit to export on click. */
  confirm?: ExportCsvConfirm;
}

/**
 * The dashboard header's "Export CSV" button. Builds the file on the client (RFC 4180,
 * CRLF, UTF-8 BOM, formula cells neutralised) and downloads it; no server round trip
 * unless `getRows` fetches.
 */
export function ExportCsvButton<Row>({
  columns, rows, getRows, fileName, label = "Export CSV", disabled = false, confirm,
}: ExportCsvButtonProps<Row>) {
  const [busy, setBusy] = useState(false);
  const [asking, setAsking] = useState(false);
  const nothingToExport = !getRows && (!rows || rows.length === 0);

  async function exportCsv() {
    setBusy(true);
    try {
      const data = getRows ? await getRows() : (rows ?? []);
      if (data.length === 0) {
        toast.info("There are no records to export.");
        return;
      }
      const csv = toCsv(data, columns);
      saveBlob(new Blob([csv], { type: "text/csv;charset=utf-8" }), csvFileName(fileName, manilaToday()));
    } catch {
      toast.error("Could not export the records. Please try again.");
    } finally {
      setBusy(false);
      setAsking(false);
    }
  }

  return (
    <>
      <Button
        variant="outline"
        onClick={() => (confirm ? setAsking(true) : void exportCsv())}
        disabled={disabled || busy || nothingToExport}
        aria-busy={busy || undefined}
      >
        <IconDownload aria-hidden />
        {busy ? "Exporting…" : label}
      </Button>

      {confirm ? (
        <Dialog open={asking} onOpenChange={(open) => !busy && setAsking(open)}>
          <DialogContent className="sm:max-w-md">
            <DialogHeader>
              <DialogTitle>{confirm.title ?? "Export to CSV"}</DialogTitle>
              <DialogDescription>{confirm.description}</DialogDescription>
            </DialogHeader>
            <DialogFooter>
              <Button variant="outline" onClick={() => setAsking(false)} disabled={busy}>Cancel</Button>
              <Button onClick={() => void exportCsv()} disabled={busy}>
                {busy ? "Exporting…" : (confirm.confirmLabel ?? "Export")}
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      ) : null}
    </>
  );
}
