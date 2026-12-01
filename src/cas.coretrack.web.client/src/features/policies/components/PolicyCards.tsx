import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { Button } from "@shared/components/ui/button";
import { Input } from "@shared/components/ui/input";
import { Skeleton } from "@shared/components/ui/skeleton";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { AssignmentBadges, ManagementSignedTag, ProgressBar } from "@features/policies/components/PolicyBits";
import type { PolicyDashboard } from "@features/policies/hooks/usePolicyDashboard";
import { policySummaryPath, progressLabels } from "@features/policies/lib/policyRules";
import type { PolicyListItemDto } from "@features/policies/types";

interface PolicyCardsProps {
  dashboard: PolicyDashboard;
  actionsFor: (row: PolicyListItemDto) => RowAction[];
  toolbar: ReactNode;
  emptyMessage: string;
}

/**
 * The card view (prototype default; old PolicyCards.jsx): Document ID and the ⋯ menu, the name (opens the summary),
 * the assignment badges, the progress bar with "{n} Acknowledged" / "{n} Pending", and the management indicator.
 * The same server page, search and filter as the table.
 */
export function PolicyCards({ dashboard, actionsFor, toolbar, emptyMessage }: PolicyCardsProps) {
  const { table, records } = dashboard;
  const rows = records.data?.data ?? [];
  const total = records.data?.recordsFiltered ?? 0;
  const lastPage = Math.max(1, Math.ceil(total / table.pageSize));

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center gap-2">
        <Input
          value={table.search} placeholder="Search…" aria-label="Search policy documents" className="max-w-xs"
          onChange={(event) => { table.setSearch(event.target.value); table.onPageChange(1); }}
        />
        {toolbar}
      </div>

      {records.isLoading ? (
        <ul aria-busy="true" aria-label="Loading policy documents" className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {Array.from({ length: 3 }, (_, i) => <li key={i}><Skeleton className="h-44 w-full rounded-xl" /></li>)}
        </ul>
      ) : rows.length === 0 ? (
        <p className="rounded-xl border border-dashed border-border p-8 text-center text-sm text-muted-foreground">{emptyMessage}</p>
      ) : (
        <ul aria-label="Policy documents" className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {rows.map((row) => <PolicyCard key={row.id} row={row} actions={actionsFor(row)} />)}
        </ul>
      )}

      <div className="flex flex-wrap items-center justify-between gap-2 text-sm text-muted-foreground">
        <span>{total === 0 ? "No records" : `Showing ${(table.page - 1) * table.pageSize + 1}–${Math.min(table.page * table.pageSize, total)} of ${total}`}</span>
        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" disabled={table.page <= 1} onClick={() => table.onPageChange(table.page - 1)}>Previous</Button>
          <span className="tabular-nums">Page {table.page} of {lastPage}</span>
          <Button variant="outline" size="sm" disabled={table.page >= lastPage} onClick={() => table.onPageChange(table.page + 1)}>Next</Button>
        </div>
      </div>
    </div>
  );
}

function PolicyCard({ row, actions }: { row: PolicyListItemDto; actions: RowAction[] }) {
  const [acknowledged, pending] = progressLabels(row);
  return (
    <li className="flex min-w-0 flex-col gap-3 rounded-xl bg-card p-4 text-card-foreground ring-1 ring-foreground/10">
      <div className="flex items-center justify-between gap-2">
        <span className="text-xs font-medium tracking-wider text-muted-foreground uppercase">Document ID - {row.id}</span>
        <RowActionsMenu label={`Document #${row.id}`} actions={actions} />
      </div>
      <Link to={policySummaryPath(row.id)} className="text-base leading-snug font-semibold break-words underline-offset-4 hover:underline">
        {row.documentName}
      </Link>
      <AssignmentBadges level={row.assignmentLevel} targets={row.targets} />
      <div className="mt-auto space-y-1.5">
        <ProgressBar value={row.progress} label={`${row.documentName}: ${row.progress}% acknowledged`} />
        <div className="flex flex-wrap justify-between gap-x-3 text-xs">
          <Link to={policySummaryPath(row.id, "acknowledged")} className="text-emerald-700 underline-offset-4 hover:underline dark:text-emerald-400">{acknowledged}</Link>
          <Link to={policySummaryPath(row.id, "pending")} className="text-amber-700 underline-offset-4 hover:underline dark:text-amber-400">{pending}</Link>
        </div>
        <ManagementSignedTag signed={row.managementSigned} />
      </div>
    </li>
  );
}
