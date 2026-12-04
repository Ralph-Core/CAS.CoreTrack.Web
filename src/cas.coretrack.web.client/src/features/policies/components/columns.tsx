import type { ColumnDef } from "@tanstack/react-table";
import { Link } from "react-router-dom";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { shortDate } from "@features/scorecards/lib/format";
import { AssignmentBadges, ManagementSignedTag, ProgressBar } from "@features/policies/components/PolicyBits";
import { policySummaryPath } from "@features/policies/lib/policyRules";
import type { PolicyListItemDto } from "@features/policies/types";

/** Column id → the server's `SortableColumns` entry (PolicyService table options: Id, DocumentName, CreatedAt). */
export const POLICY_SORT_KEYS: Record<string, string> = {
  id: "Id",
  documentName: "DocumentName",
  createdAt: "CreatedAt",
};

const countLink = "font-medium tabular-nums underline-offset-4 hover:underline focus-visible:underline";

/**
 * The dashboard table (old PolicyTable.jsx, with the R10 figures): (untitled actions), Document ID, Document Name
 * (opens the summary), Assignment Level, Acknowledged and Pending (each opens the summary filtered), Progress,
 * Management, Created.
 */
export function policyColumns(actionsFor: (row: PolicyListItemDto) => RowAction[]): ColumnDef<PolicyListItemDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => <RowActionsMenu label={`Document #${row.original.id}`} actions={actionsFor(row.original)} />,
    },
    { accessorKey: "id", header: "Document ID" },
    {
      accessorKey: "documentName",
      header: "Document Name",
      cell: ({ row }) => (
        <Link to={policySummaryPath(row.original.id)} className="block max-w-72 font-medium break-words underline-offset-4 hover:underline">
          {row.original.documentName}
        </Link>
      ),
    },
    {
      id: "assignmentLevel",
      header: "Assignment Level",
      cell: ({ row }) => <AssignmentBadges level={row.original.assignmentLevel} targets={row.original.targets} className="max-w-72" />,
    },
    {
      id: "acknowledged",
      header: "Acknowledged",
      cell: ({ row }) => (
        <Link to={policySummaryPath(row.original.id, "acknowledged")} className={`${countLink} text-emerald-700 dark:text-emerald-400`}
          aria-label={`${row.original.acknowledged} acknowledged: open the summary`}>
          {row.original.acknowledged}
        </Link>
      ),
    },
    {
      id: "pending",
      header: "Pending",
      cell: ({ row }) => (
        <Link to={policySummaryPath(row.original.id, "pending")} className={`${countLink} text-amber-700 dark:text-amber-400`}
          aria-label={`${row.original.pending} pending: open the summary`}>
          {row.original.pending}
        </Link>
      ),
    },
    {
      id: "progress",
      header: "Progress",
      cell: ({ row }) => (
        <div className="flex w-32 items-center gap-2">
          <ProgressBar value={row.original.progress} label={`${row.original.documentName}: ${row.original.progress}% acknowledged`} />
          <span className="text-xs tabular-nums">{row.original.progress}%</span>
        </div>
      ),
    },
    { id: "management", header: "Management", cell: ({ row }) => <ManagementSignedTag signed={row.original.managementSigned} /> },
    { accessorKey: "createdAt", header: "Created", cell: ({ row }) => <span className="whitespace-nowrap">{shortDate(row.original.createdAt)}</span> },
  ];
}
