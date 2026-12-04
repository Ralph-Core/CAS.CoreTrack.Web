import { IconEye, IconSignature } from "@tabler/icons-react";
import type { ColumnDef } from "@tanstack/react-table";
import { Link } from "react-router-dom";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { formatDateTime } from "@shared/coretrack/lib/recordView";
import { shortDate } from "@features/scorecards/lib/format";
import { PolicyStatusBadge } from "@features/policies/components/PolicyBits";
import { POLICY_PERMISSIONS, policyDocumentPath } from "@features/policies/lib/policyRules";
import type { PolicyMineItemDto } from "@features/policies/types";

const dash = <span className="text-muted-foreground">—</span>;

/** My Records' row menu (old AcknowledgementDashboard.jsx): Acknowledge and Sign while Pending, View Document. */
export function mineActions(row: PolicyMineItemDto, open: (path: string) => void): RowAction[] {
  return [
    {
      id: "sign", label: "Acknowledge and Sign", icon: IconSignature, permission: POLICY_PERMISSIONS.acknowledge,
      statuses: ["Pending"], onSelect: () => open(policyDocumentPath(row.documentId)),
    },
    { id: "view", label: "View Document", icon: IconEye, readonly: true, onSelect: () => open(policyDocumentPath(row.documentId)) },
  ];
}

/** (untitled actions), Document Name (opens the employee page), Status, Acknowledgement Date, Published. */
export function mineColumns(actionsFor: (row: PolicyMineItemDto) => RowAction[]): ColumnDef<PolicyMineItemDto, unknown>[] {
  return [
    {
      id: "actions",
      header: () => <span className="sr-only">Actions</span>,
      cell: ({ row }) => <RowActionsMenu label={row.original.documentName} status={row.original.status} actions={actionsFor(row.original)} />,
    },
    {
      id: "documentName",
      header: "Document Name",
      cell: ({ row }) => (
        <Link to={policyDocumentPath(row.original.documentId)} className="block max-w-96 font-medium break-words underline-offset-4 hover:underline">
          {row.original.documentName}
        </Link>
      ),
    },
    { id: "status", header: "Status", cell: ({ row }) => <PolicyStatusBadge status={row.original.status} /> },
    {
      id: "acknowledgedAt",
      header: "Acknowledgement Date",
      cell: ({ row }) => (row.original.acknowledgedAt
        ? <time className="whitespace-nowrap" dateTime={row.original.acknowledgedAt}>{formatDateTime(row.original.acknowledgedAt)}</time>
        : dash),
    },
    { id: "createdAt", header: "Published", cell: ({ row }) => <span className="whitespace-nowrap">{shortDate(row.original.createdAt)}</span> },
  ];
}
