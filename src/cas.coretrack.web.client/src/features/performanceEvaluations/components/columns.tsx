import type { ColumnDef } from "@tanstack/react-table";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import type { CsvColumn } from "@shared/coretrack/lib/csv";
import { formatScore } from "@shared/coretrack/lib/scoring";
import { periodShort, shortDate } from "@features/scorecards/lib/format";
import { ratingTone } from "@features/performanceEvaluations/lib/evaluationRules";
import type { EvaluationListItemDto } from "@features/performanceEvaluations/types";

/**
 * Column id → the server's `SortableColumns` entry (PerformanceEvaluationService table options). ID is
 * not sortable on the server, so it is absent; Evaluation Period sorts by its start date.
 */
export const EVALUATION_SORT_KEYS: Record<string, string> = {
  employeeName: "EmployeeName",
  evaluationDate: "EvaluationDate",
  evaluationPeriod: "PeriodStartDate",
  overallScore: "OverallScore",
  ratingLabel: "RatingLabel",
  status: "Status",
  evaluatorName: "EvaluatorName",
};

const dash = <span className="text-muted-foreground">—</span>;

/** The stored overall, 3 decimals (BR-PEV-003); a migrated row without one shows a dash. */
const overallText = (row: EvaluationListItemDto) => (row.overallScore == null ? null : formatScore(row.overallScore));

/**
 * The old dashboard's columns, in its order: (untitled actions), ID, Employee Name, Evaluation Date,
 * Evaluation Period, Overall Score, Remarks (the saved band label as a badge), Status, Evaluator Name.
 * My records uses the same columns (old EmployeeDashboard.jsx).
 */
export function evaluationColumns(
  actionsFor: (row: EvaluationListItemDto) => RowAction[],
): ColumnDef<EvaluationListItemDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => (
        <RowActionsMenu
          label={`Performance Evaluation #${row.original.id}`}
          status={row.original.status}
          actions={actionsFor(row.original)}
        />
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
    {
      accessorKey: "overallScore",
      header: "Overall Score",
      cell: ({ row }) => <span className="font-semibold tabular-nums">{overallText(row.original) ?? dash}</span>,
    },
    {
      accessorKey: "ratingLabel",
      header: "Remarks",
      cell: ({ row }) =>
        row.original.ratingLabel ? <StatusBadge status={row.original.ratingLabel} tone={ratingTone(row.original.ratingLabel)} /> : dash,
    },
    { accessorKey: "status", header: "Status", cell: ({ row }) => <StatusBadge status={row.original.status} /> },
    { accessorKey: "evaluatorName", header: "Evaluator Name", cell: ({ row }) => row.original.evaluatorName || dash },
  ];
}

/** Export CSV: the old export's columns, in its order (ScorecardTable.jsx generateCsv). */
export const EVALUATION_CSV_COLUMNS: readonly CsvColumn<EvaluationListItemDto>[] = [
  { header: "Evaluation Date", value: (row) => shortDate(row.evaluationDate) },
  { header: "Employee Name", value: (row) => row.employeeName },
  { header: "Evaluation Period", value: (row) => periodShort(row.periodStartDate, row.periodEndDate) },
  { header: "Overall Score", value: (row) => overallText(row) },
  { header: "Remarks", value: (row) => row.ratingLabel },
  { header: "Status", value: (row) => row.status },
  { header: "Evaluator Name", value: (row) => row.evaluatorName },
];
