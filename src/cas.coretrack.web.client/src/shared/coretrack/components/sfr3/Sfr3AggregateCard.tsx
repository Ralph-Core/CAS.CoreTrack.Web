import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from "@shared/components/ui/table";
import { cn } from "@shared/lib/cn";
import { Sfr3CardFrame } from "@shared/coretrack/components/sfr3/Sfr3CardFrame";
import {
  SFR3_TONE_ROW_CLASSES, aggregateTone, formatAggregateMonth, type Sfr3ScoreRow,
} from "@shared/coretrack/lib/sfr3";

export interface Sfr3AggregateCardProps {
  /** The SFR3 Scorecard Aggregate lines, already in month order. */
  rows: readonly Sfr3ScoreRow[];
  className?: string;
}

/**
 * "SFR3 Scorecard Aggregate": Month, Performance Score, Scorecard Cadence, Color; rows tinted by
 * the Color column. Presentational only: the PAGE decides whether the card applies, from the
 * server's flag (BR-SCR-003), and leaves it out of every employee acknowledgement page.
 */
export function Sfr3AggregateCard({ rows, className }: Sfr3AggregateCardProps) {
  return (
    <Sfr3CardFrame
      title="SFR3 Scorecard Aggregate"
      description="Scorecard aggregate records over the evaluation period"
      className={className}
    >
      {rows.length === 0 ? (
        <p className="text-sm text-muted-foreground">No scorecard aggregate records available.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Month</TableHead>
              <TableHead>Performance Score</TableHead>
              <TableHead>Scorecard Cadence</TableHead>
              <TableHead>Color</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((row, index) => {
              const tone = aggregateTone(row.color);
              return (
                <TableRow key={row.sourceRecordId ?? index} className={cn(tone && SFR3_TONE_ROW_CLASSES[tone])}>
                  <TableCell>{formatAggregateMonth(row.periodStartDate)}</TableCell>
                  <TableCell>{row.performanceScore ?? "—"}</TableCell>
                  <TableCell>{row.cadence || "—"}</TableCell>
                  <TableCell>{row.color || "—"}</TableCell>
                </TableRow>
              );
            })}
          </TableBody>
        </Table>
      )}
    </Sfr3CardFrame>
  );
}
