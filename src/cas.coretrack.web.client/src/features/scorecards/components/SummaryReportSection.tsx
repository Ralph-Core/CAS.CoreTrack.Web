import { useId } from "react";
import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from "@shared/components/ui/table";
import { SummaryTiles } from "@shared/coretrack/components/SummaryTiles";
import { Sfr3AggregateCard } from "@shared/coretrack/components/sfr3/Sfr3AggregateCard";
import { Sfr3MetricsCard } from "@shared/coretrack/components/sfr3/Sfr3MetricsCard";
import { shiftTime, shortDate } from "@features/scorecards/lib/format";
import type { ScorecardSummaryReportDto } from "@features/scorecards/types";

interface SummaryReportSectionProps {
  report: ScorecardSummaryReportDto;
  /**
   * Show the SFR3 cards the report's flags allow. False on the employee acknowledgement page, which
   * never shows them (BR-SCR-003, open question (p)).
   */
  includeSfr3?: boolean;
  /**
   * With `includeSfr3`, also show the SFR3 Aggregate card here. Default true. Performance Evaluation's
   * record page passes false and shows the card itself after the Summary Report (prototype).
   */
  includeAggregate?: boolean;
}

/**
 * The Summary Report: Absences / Lates figures, the Attendance List, then the SFR3 cards. A card
 * shows only when the server's flag says it applies (frozen with the snapshot on a saved record,
 * BR-SCR-003 / BR-SCR-005); the client never decides from the department id.
 */
export function SummaryReportSection({ report, includeSfr3 = true, includeAggregate = true }: SummaryReportSectionProps) {
  const attendanceId = useId();
  return (
    <div className="min-w-0 space-y-4">
      <SummaryTiles
        label="Attendance summary"
        className="lg:grid-cols-2"
        tiles={[
          { key: "absences", label: "Absences", value: report.absenceCount, tone: report.absenceCount > 0 ? "warning" : "default" },
          { key: "lates", label: "Lates", value: report.lateCount, tone: report.lateCount > 0 ? "warning" : "default" },
        ]}
      />

      <section aria-labelledby={attendanceId} className="min-w-0 space-y-3 rounded-xl bg-card p-4 ring-1 ring-foreground/10">
        <div className="space-y-1">
          <h3 id={attendanceId} className="text-base font-semibold">Attendance List</h3>
          <p className="text-sm text-muted-foreground">Recent attendance and absence records</p>
        </div>
        {report.attendance.length === 0 ? (
          <p className="text-sm text-muted-foreground">No attendance records available.</p>
        ) : (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Shift Date</TableHead>
                <TableHead>Shift Start</TableHead>
                <TableHead>Shift End</TableHead>
                <TableHead>Late</TableHead>
                <TableHead>Undertime</TableHead>
                <TableHead>Tag</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {report.attendance.map((row, index) => (
                <TableRow key={`${row.shiftDate}-${row.attendanceRemarks}-${index}`}>
                  <TableCell>{shortDate(row.shiftDate)}</TableCell>
                  <TableCell>{shiftTime(row.shiftStart)}</TableCell>
                  <TableCell>{shiftTime(row.shiftEnd)}</TableCell>
                  <TableCell>{row.late || "—"}</TableCell>
                  <TableCell>{row.undertime || "—"}</TableCell>
                  <TableCell>{row.attendanceRemarks || "—"}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </section>

      {/* BR-SCR-003: the server's flags decide; never shown on the acknowledgement page. */}
      {includeSfr3 && report.showSfr3Metrics ? <Sfr3MetricsCard rows={report.sfr3Metrics} /> : null}
      {includeSfr3 && includeAggregate && report.showSfr3Aggregates ? <Sfr3AggregateCard rows={report.sfr3Aggregates} /> : null}
    </div>
  );
}
