import type { ColumnDef } from "@tanstack/react-table";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { shortDate } from "@features/scorecards/lib/format";
import type { OvrListItemDto } from "@features/violationReports/types";

/** Column id → the server's `SortableColumns` entry (OvrService table options); every column is sortable. */
export const OVR_SORT_KEYS: Record<string, string> = {
  id: "Id",
  employeeName: "EmployeeName",
  employeePosition: "EmployeePosition",
  departmentName: "DepartmentName",
  reportDate: "ReportDate",
  status: "Status",
  evaluatorName: "EvaluatorName",
};

const dash = <span className="text-muted-foreground">—</span>;

/** (untitled actions), ID, Employee Name, Position, Department, Report Date, Status, Supervisor. My records uses the same. */
export function ovrColumns(actionsFor: (row: OvrListItemDto) => RowAction[]): ColumnDef<OvrListItemDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => <RowActionsMenu label={`OVR #${row.original.id}`} status={row.original.status} actions={actionsFor(row.original)} />,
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
    { accessorKey: "evaluatorName", header: "Supervisor", cell: ({ row }) => row.original.evaluatorName || dash },
  ];
}
