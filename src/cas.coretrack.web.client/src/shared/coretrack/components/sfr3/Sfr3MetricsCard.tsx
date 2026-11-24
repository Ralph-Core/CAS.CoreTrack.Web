import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from "@shared/components/ui/table";
import { cn } from "@shared/lib/cn";
import { Sfr3CardFrame } from "@shared/coretrack/components/sfr3/Sfr3CardFrame";
import {
  SFR3_TONE_ROW_CLASSES, extractMetric, formatStartOfPeriod, metricColumns, metricTone, type Sfr3ScoreRow,
} from "@shared/coretrack/lib/sfr3";

export interface Sfr3MetricsCardProps {
  /** The SFR3 Performance Metrics lines, already in period order. */
  rows: readonly Sfr3ScoreRow[];
  className?: string;
}

/**
 * "SFR3 Performance Metrics": Start of Period, Score, then PPH / Points / Hours or Total Win Rate /
 * Fair Sign Rate / Move In Success (whichever the notes carry), then Notes. Rows are tinted by the
 * tier written in the notes. Presentational only: the PAGE decides whether the card applies, from
 * the server's flag (BR-SCR-003), never from a department id.
 */
export function Sfr3MetricsCard({ rows, className }: Sfr3MetricsCardProps) {
  const extra = metricColumns(rows);
  return (
    <Sfr3CardFrame
      title="SFR3 Performance Metrics"
      description="Performance metrics over the evaluation period"
      className={className}
    >
      {rows.length === 0 ? (
        <p className="text-sm text-muted-foreground">No performance metrics available.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Start of Period</TableHead>
              <TableHead>Score</TableHead>
              {extra.map((column) => <TableHead key={column.key}>{column.label}</TableHead>)}
              <TableHead>Notes</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((row, index) => {
              const tone = metricTone(row.notes);
              return (
                <TableRow key={row.sourceRecordId ?? index} className={cn(tone && SFR3_TONE_ROW_CLASSES[tone])}>
                  <TableCell>{formatStartOfPeriod(row.periodStartDate)}</TableCell>
                  <TableCell>{row.performanceScore ?? "—"}</TableCell>
                  {extra.map((column) => (
                    <TableCell key={column.key}>{extractMetric(row.notes, column.pattern) ?? "—"}</TableCell>
                  ))}
                  <TableCell className="min-w-48 whitespace-normal">{row.notes || "—"}</TableCell>
                </TableRow>
              );
            })}
          </TableBody>
        </Table>
      )}
    </Sfr3CardFrame>
  );
}
