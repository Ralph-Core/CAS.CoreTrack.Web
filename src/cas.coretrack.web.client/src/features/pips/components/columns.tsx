import type { ColumnDef } from "@tanstack/react-table";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { shortDate } from "@features/scorecards/lib/format";
import type { PipListItemDto } from "@features/pips/types";

/** Column id → the server's `SortableColumns` entry (PipService table options); every column is sortable. */
export const PIP_SORT_KEYS: Record<string, string> = {
  id: "Id",
  employeeName: "EmployeeName",
  employeePosition: "EmployeePosition",
  departmentName: "DepartmentName",
  reportDate: "ReportDate",
  status: "Status",
  evaluatorName: "EvaluatorName",
};

const dash = <span className="text-muted-foreground">—</span>;

/**
 * The old dashboard's columns, in its order: (untitled actions), ID, Employee Name, Position, Department, Report
 * Date, Status, Evaluator Name. My records uses the same columns (old EmployeeDashboard.jsx).
 */
export function pipColumns(actionsFor: (row: PipListItemDto) => RowAction[]): ColumnDef<PipListItemDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => <RowActionsMenu label={`PIP #${row.original.id}`} status={row.original.status} actions={actionsFor(row.original)} />,
    },
    { accessorKey: "id", header: "ID" },
    { accessorKey: "employeeName", header: "Employee Name", cell: ({ row }) => row.original.employeeName || dash },
    { accessorKey: "employeePosition", header: "Position", cell: ({ row }) => row.original.employeePosition || dash },
    { accessorKey: "departmentName", header: "Department", cell: ({ row }) => row.original.departmentName || dash },
    {
      accessorKey: "reportDate",
      header: "Report Date",
      cell: ({ row }) => <span className="whitespace-nowrap">{shortDate(row.original.reportDate)}</span>,
    },
    { accessorKey: "status", header: "Status", cell: ({ row }) => <StatusBadge status={row.original.status} /> },
    { accessorKey: "evaluatorName", header: "Evaluator Name", cell: ({ row }) => row.original.evaluatorName || dash },
  ];
}
