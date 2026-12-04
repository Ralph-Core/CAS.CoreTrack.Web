import type { ColumnDef } from "@tanstack/react-table";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { formatDateTime } from "@shared/coretrack/lib/recordView";
import { PolicyStatusBadge } from "@features/policies/components/PolicyBits";
import type { PolicyEmployeeStatusDto } from "@features/policies/types";

const dash = <span className="text-muted-foreground">—</span>;

/**
 * The summary's employee table (old DocumentSummary.jsx, with department and copy signature): (untitled actions),
 * Employee Name, Department, Business Unit, Status, Signed At, Copy Signature. An acknowledgement by someone no
 * longer in the audience is marked (it does not count towards progress, BR-POL-004).
 */
export function summaryColumns(
  actionsFor: (row: PolicyEmployeeStatusDto) => RowAction[],
): ColumnDef<PolicyEmployeeStatusDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => (
        <RowActionsMenu label={row.original.employeeName ?? `Employee #${row.original.employeeId}`} status={row.original.status} actions={actionsFor(row.original)} />
      ),
    },
    {
      id: "employeeName",
      header: "Employee Name",
      cell: ({ row }) => (
        <span className="block min-w-36">
          <span className="font-medium">{row.original.employeeName || `Employee #${row.original.employeeId}`}</span>
          {row.original.isRequired ? null : <span className="block text-xs text-muted-foreground">No longer in the audience</span>}
        </span>
      ),
    },
    { id: "departmentName", header: "Department", cell: ({ row }) => row.original.departmentName || dash },
    { id: "businessUnit", header: "Business Unit", cell: ({ row }) => row.original.businessUnit || dash },
    { id: "status", header: "Status", cell: ({ row }) => <PolicyStatusBadge status={row.original.status} /> },
    {
      id: "acknowledgedAt",
      header: "Signed At",
      cell: ({ row }) => (row.original.acknowledgedAt
        ? <time className="whitespace-nowrap" dateTime={row.original.acknowledgedAt}>{formatDateTime(row.original.acknowledgedAt)}</time>
        : dash),
    },
    {
      id: "copySigned",
      header: "Copy Signature",
      cell: ({ row }) => (row.original.copySigned ? (
        <span className="block text-xs">
          <span className="font-medium">{row.original.copySignedBy ?? "Signed"}</span>
          {row.original.copySignedAt ? <time className="block text-muted-foreground" dateTime={row.original.copySignedAt}>{formatDateTime(row.original.copySignedAt)}</time> : null}
        </span>
      ) : dash),
    },
  ];
}
