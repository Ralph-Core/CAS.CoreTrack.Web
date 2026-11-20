import { useState } from "react";
import { IconAlertTriangle, IconChecklist, IconClock, IconUsers } from "@tabler/icons-react";
import { ExportCsvButton } from "@shared/coretrack/components/ExportCsvButton";
import { LockBanner } from "@shared/coretrack/components/LockBanner";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { SummaryTiles } from "@shared/coretrack/components/SummaryTiles";
import type { CsvColumn } from "@shared/coretrack/lib/csv";
import { CSV_ROWS, delay } from "@app/pages/dev/demoData";
import { ShowcaseSection, StateLabel } from "@app/pages/dev/ShowcaseSection";

type CsvRow = (typeof CSV_ROWS)[number];
const CSV_COLUMNS: readonly CsvColumn<CsvRow>[] = [
  { header: "Employee Name", value: (r) => r.name },
  { header: "Note", value: (r) => r.note },
  { header: "Score", value: (r) => r.score },
  { header: "Signed At", value: (r) => r.when },
];

/** Summary tiles (figures, filters, loading), status badges, lock banner and CSV export. */
export function DataPartsDemo() {
  const [filter, setFilter] = useState<"all" | "pending" | "completed">("all");
  const tile = (key: typeof filter) => ({ selected: filter === key, onSelect: () => setFilter(key) });

  return (
    <ShowcaseSection
      title="Summary tiles, statuses and export"
      description="Filter tiles use the pill selection style; one accent figure at most. The CSV rows include commas, quotes, newlines, formulas and accents."
    >
      <StateLabel>Filter tiles (selected: {filter})</StateLabel>
      <SummaryTiles
        label="Scorecard summary"
        tiles={[
          { key: "all", label: "All records", value: "128", icon: IconChecklist, ...tile("all") },
          { key: "pending", label: "Pending", value: "17", hint: "Awaiting signature", icon: IconClock, accent: true, ...tile("pending") },
          { key: "completed", label: "Completed", value: "111", icon: IconUsers, ...tile("completed") },
          { key: "none", label: "Not counted", value: null, hint: "No data yet", icon: IconAlertTriangle },
        ]}
      />
      <StateLabel>Loading</StateLabel>
      <SummaryTiles tiles={[]} isLoading label="Loading summary" />

      <StateLabel>Status badges</StateLabel>
      <div className="flex flex-wrap gap-2">
        <StatusBadge status="Pending" />
        <StatusBadge status="Completed" />
        <StatusBadge status="Draft" />
        <StatusBadge status="In review" tone="info" />
        <StatusBadge status="Cancelled" tone="danger" />
      </div>

      <StateLabel>Lock banner</StateLabel>
      <LockBanner />

      <StateLabel>CSV export</StateLabel>
      <div className="flex flex-wrap gap-2">
        <ExportCsvButton columns={CSV_COLUMNS} rows={CSV_ROWS} fileName="Tricky export" />
        <ExportCsvButton
          columns={CSV_COLUMNS}
          getRows={async () => { await delay(400); throw new Error("Network down"); }}
          fileName="Failing export"
          label="Export (fails)"
        />
        <ExportCsvButton columns={CSV_COLUMNS} rows={[]} fileName="Empty" label="Export (no rows)" />
      </div>
    </ShowcaseSection>
  );
}
