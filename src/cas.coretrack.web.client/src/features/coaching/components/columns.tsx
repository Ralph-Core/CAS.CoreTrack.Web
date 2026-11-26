import type { ColumnDef } from "@tanstack/react-table";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import type { CsvColumn } from "@shared/coretrack/lib/csv";
import { shortDate } from "@features/scorecards/lib/format";
import { coachingActions } from "@features/coaching/lib/recordView";
import type { CoachingListItemDto } from "@features/coaching/types";

/**
 * Column id → the server's `SortableColumns` entry (CoachingService table options). ID and Coaching Actions are
 * not sortable on the server, so they are absent.
 */
export const COACHING_SORT_KEYS: Record<string, string> = {
  employeeName: "EmployeeName",
  employeePosition: "EmployeePosition",
  departmentName: "DepartmentName",
  coachingDate: "CoachingDate",
  status: "Status",
  supervisorName: "SupervisorName",
};

const dash = <span className="text-muted-foreground">—</span>;

/**
 * The old dashboard's columns, in its order: (untitled actions), ID, Employee Name, Position, Department,
 * Coaching Date, Coaching Actions, Status, Supervisor Name. My records uses the same columns (old
 * EmployeeDashboard.jsx).
 */
export function coachingColumns(
  actionsFor: (row: CoachingListItemDto) => RowAction[],
): ColumnDef<CoachingListItemDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => (
        <RowActionsMenu label={`Coaching #${row.original.id}`} status={row.original.status} actions={actionsFor(row.original)} />
      ),
    },
    { accessorKey: "id", header: "ID" },
    { accessorKey: "employeeName", header: "Employee Name", cell: ({ row }) => row.original.employeeName || dash },
    { accessorKey: "employeePosition", header: "Position", cell: ({ row }) => row.original.employeePosition || dash },
    { accessorKey: "departmentName", header: "Department", cell: ({ row }) => row.original.departmentName || dash },
    {
      accessorKey: "coachingDate",
      header: "Coaching Date",
      cell: ({ row }) => <span className="whitespace-nowrap">{shortDate(row.original.coachingDate)}</span>,
    },
    {
      id: "categories",
      header: "Coaching Actions",
      cell: ({ row }) => (row.original.categories.length > 0 ? coachingActions(row.original) : dash),
    },
    { accessorKey: "status", header: "Status", cell: ({ row }) => <StatusBadge status={row.original.status} /> },
    { accessorKey: "supervisorName", header: "Supervisor Name", cell: ({ row }) => row.original.supervisorName || dash },
  ];
}

/** Export CSV: the old export's columns, in its order (CoachingTable.jsx generateCsv). */
export const COACHING_CSV_COLUMNS: readonly CsvColumn<CoachingListItemDto>[] = [
  { header: "Coaching Date", value: (row) => shortDate(row.coachingDate) },
  { header: "Employee Name", value: (row) => row.employeeName },
  { header: "Position", value: (row) => row.employeePosition },
  { header: "Department", value: (row) => row.departmentName },
  { header: "Coaching Action", value: (row) => coachingActions(row) },
  { header: "Status", value: (row) => row.status },
  { header: "Supervisor Name", value: (row) => row.supervisorName },
];
