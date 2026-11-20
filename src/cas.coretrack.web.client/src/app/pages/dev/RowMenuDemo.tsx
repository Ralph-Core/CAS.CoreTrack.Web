import { useState } from "react";
import { IconDownload, IconEye, IconPencil, IconRefresh, IconSend, IconTrash } from "@tabler/icons-react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import {
  Table, TableBody, TableCell, TableHead, TableHeader, TableRow,
} from "@shared/components/ui/table";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { StatusBadge } from "@shared/coretrack/components/StatusBadge";
import { DEMO_ROWS, delay, type DemoRow } from "@app/pages/dev/demoData";
import { ShowcaseSection } from "@app/pages/dev/ShowcaseSection";

/** Row menu: status-aware actions, a neutral confirm, a failing action and a confirmed delete. */
export function RowMenuDemo({ readOnly }: { readOnly: boolean }) {
  const [rows, setRows] = useState<readonly DemoRow[]>(DEMO_ROWS);

  const actionsFor = (row: DemoRow): RowAction[] => [
    { id: "view", label: "View Record Detail", icon: IconEye, readonly: true, onSelect: () => void toast(`Viewing #${row.id}`) },
    { id: "edit", label: "Edit", icon: IconPencil, statuses: ["Pending"], onSelect: () => void toast(`Editing #${row.id}`) },
    { id: "download", label: "Download Record", icon: IconDownload, readonly: true, onSelect: () => void toast(`Downloading #${row.id}`) },
    {
      id: "remind", label: "Send reminder", icon: IconSend, statuses: ["Pending"], confirm: {},
      onSelect: async () => { await delay(500); toast.success(`Reminder sent for #${row.id}.`); },
    },
    {
      id: "fail", label: "Sync (always fails)", icon: IconRefresh,
      onSelect: () => Promise.reject(new Error("Sync failed (demo rejection, caught by the menu).")),
    },
    {
      id: "delete", label: "Delete Record", icon: IconTrash, destructive: true,
      onSelect: async () => {
        await delay(600);
        setRows((current) => current.filter((r) => r.id !== row.id));
        toast.success(`Record #${row.id} deleted.`);
      },
    },
  ];

  return (
    <ShowcaseSection
      title="Row actions menu"
      description="Untitled first column with one ⋯ button. Pending rows offer Edit and Send reminder (neutral confirm); Completed rows do not. Delete is last, red, and confirmed. Read-only keeps View and Download only."
    >
      <div className="overflow-x-auto rounded-lg ring-1 ring-foreground/10">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead className="w-12"><span className="sr-only">Actions</span></TableHead>
              <TableHead>Record</TableHead>
              <TableHead>Employee</TableHead>
              <TableHead>Status</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.length === 0 ? (
              <TableRow>
                <TableCell colSpan={4} className="py-8 text-center text-muted-foreground">No records to show.</TableCell>
              </TableRow>
            ) : rows.map((row) => (
              <TableRow key={row.id}>
                <TableCell>
                  <RowActionsMenu label={`Record #${row.id}`} status={row.status} readOnly={readOnly} actions={actionsFor(row)} />
                </TableCell>
                <TableCell>#{row.id}</TableCell>
                <TableCell>{row.employee}</TableCell>
                <TableCell><StatusBadge status={row.status} /></TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <Button type="button" variant="outline" size="sm" onClick={() => setRows(DEMO_ROWS)}>Reset rows</Button>
    </ShowcaseSection>
  );
}
