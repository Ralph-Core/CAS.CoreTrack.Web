import type { ColumnDef } from "@tanstack/react-table";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import type { CsvColumn } from "@shared/coretrack/lib/csv";
import { periodShort, shortDate } from "@features/scorecards/lib/format";
import type { ScorecardListItemDto } from "@features/scorecards/types";

/**
 * Column id → the server's `SortableColumns` entry (ScorecardService.TableOptions). ID is not
 * sortable on the server, so it is absent; Evaluation Period sorts by its start date.
 */
export const SCORECARD_SORT_KEYS: Record<string, string> = {
  employeeName: "EmployeeName",
  evaluationDate: "EvaluationDate",
  evaluationPeriod: "PeriodStartDate",
  status: "Status",
  evaluatorName: "EvaluatorName",
};

const dash = <span className="text-muted-foreground">—</span>;

/**
 * The old dashboard's columns, in its order: (untitled actions), ID, Employee Name, Evaluation
 * Date, Evaluation Period, Status, Evaluator Name. My records uses the same columns (old
 * EmployeeDashboard.jsx).
 */
export function scorecardColumns(
  actionsFor: (row: ScorecardListItemDto) => RowAction[],
): ColumnDef<ScorecardListItemDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => (
        <RowActionsMenu label={`Scorecard #${row.original.id}`} status={row.original.status} actions={actionsFor(row.original)} />
      ),
    },
    { accessorKey: "id", header: "ID" },
    { accessorKey: "employeeName", header: "Employee Name", cell: ({ row }) => row.original.employeeName || dash },
    { accessorKey: "evaluationDate", header: "Evaluation Date", cell: ({ row }) => shortDate(row.original.evaluationDate) },
    {
      id: "evaluationPeriod",
      header: "Evaluation Period",
      cell: ({ row }) => <span className="whitespace-nowrap">{periodShort(row.original.periodStartDate, row.original.periodEndDate)}</span>,
    },
    { accessorKey: "status", header: "Status", cell: ({ row }) => <StatusBadge status={row.original.status} /> },
    { accessorKey: "evaluatorName", header: "Evaluator Name", cell: ({ row }) => row.original.evaluatorName || dash },
  ];
}

/**
 * Export CSV: the old export's columns minus Overall Score and Remarks, which the lean scorecard
 * does not have (BR-SCR-006; the old file left them empty).
 */
export const SCORECARD_CSV_COLUMNS: readonly CsvColumn<ScorecardListItemDto>[] = [
  { header: "Evaluation Date", value: (row) => shortDate(row.evaluationDate) },
  { header: "Employee Name", value: (row) => row.employeeName },
  { header: "Evaluation Period", value: (row) => periodShort(row.periodStartDate, row.periodEndDate) },
  { header: "Status", value: (row) => row.status },
  { header: "Evaluator Name", value: (row) => row.evaluatorName },
];
