import type { ReactElement } from "react";
import type { ColumnDef } from "@tanstack/react-table";
import { IconPencil, IconRestore, IconTrash } from "@tabler/icons-react";
import { Badge } from "@shared/components/ui/badge";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { retireWording } from "@features/violationReports/setup/lib/setupRules";
import type { OffenseItemDto, SetupListDto, SetupListKind } from "@features/violationReports/setup/types";
import { LIST_KINDS } from "@features/violationReports/setup/lib/setupRules";

const dash = <span className="text-muted-foreground">{"—"}</span>;

/** Edit, Reactivate (retired rows) and Retire (red, last, confirmed: BR-SIG-004). Permissions are the server's. */
export function setupActions(
  singular: string,
  row: { name: string; isActive: boolean },
  on: { edit: () => void; reactivate: () => Promise<unknown>; retire: () => Promise<unknown> },
): RowAction[] {
  return [
    { id: "edit", label: "Edit", icon: IconPencil, permission: "ovrsettings.edit", onSelect: on.edit },
    { id: "reactivate", label: "Reactivate", icon: IconRestore, permission: "ovrsettings.edit", when: !row.isActive, onSelect: on.reactivate },
    {
      id: "retire", label: "Retire", icon: IconTrash, permission: "ovrsettings.delete", destructive: true, when: row.isActive,
      confirm: retireWording(singular, row.name), onSelect: on.retire,
    },
  ];
}

const actionsColumn = <T,>(menu: (row: T) => ReactElement): ColumnDef<T, unknown> => ({
  id: "actions",
  header: () => <span className="sr-only">Actions</span>,
  cell: ({ row }) => menu(row.original),
});

/** A retired row is greyed and says so; an available row has no badge (ADR 0002). */
const stateColumn = <T extends { isActive: boolean }>(): ColumnDef<T, unknown> => ({
  id: "state",
  header: "State",
  cell: ({ row }) => (row.original.isActive ? dash : <Badge variant="secondary">Retired</Badge>),
});

const textCell = (retired: boolean, value: string | null | undefined) =>
  value ? <span className={retired ? "text-muted-foreground line-through decoration-1" : undefined}>{value}</span> : dash;

const yesNo = (value: boolean | undefined) => (value ? "Yes" : "No");

export function listColumns(
  kind: SetupListKind,
  actionsFor: (row: SetupListDto) => RowAction[],
): ColumnDef<SetupListDto, unknown>[] {
  const spec = LIST_KINDS[kind];
  const cols: ColumnDef<SetupListDto, unknown>[] = [
    actionsColumn((row) => <RowActionsMenu label={`${spec.singular} ${row.name}`} actions={actionsFor(row)} />),
    { accessorKey: "code", header: "Code", cell: ({ row }) => textCell(!row.original.isActive, row.original.code) },
    { accessorKey: "name", header: "Name", cell: ({ row }) => textCell(!row.original.isActive, row.original.name) },
  ];
  if (spec.hasDescription) cols.push({ accessorKey: "description", header: "Description", cell: ({ row }) => textCell(!row.original.isActive, row.original.description) });
  if (spec.hasExplanation) cols.push({ id: "requiresExplanation", header: "Asks for an explanation", cell: ({ row }) => yesNo(row.original.requiresExplanation) });
  cols.push({ id: "displayOrder", header: "Order", cell: ({ row }) => row.original.displayOrder ?? dash }, stateColumn<SetupListDto>());
  return cols;
}

export function itemColumns(actionsFor: (row: OffenseItemDto) => RowAction[]): ColumnDef<OffenseItemDto, unknown>[] {
  return [
    actionsColumn((row: OffenseItemDto) => <RowActionsMenu label={`policy violation ${row.name}`} actions={actionsFor(row)} />),
    { accessorKey: "code", header: "Code", cell: ({ row }) => textCell(!row.original.isActive, row.original.code) },
    { accessorKey: "name", header: "Policy violation", cell: ({ row }) => textCell(!row.original.isActive, row.original.name) },
    { id: "violation", header: "Violation", cell: ({ row }) => row.original.violationName || <span className="text-muted-foreground">Level-wide</span> },
    { accessorKey: "offenseLevelName", header: "Offense level", cell: ({ row }) => row.original.offenseLevelName || dash },
    { id: "requiresExplanation", header: "Asks for an explanation", cell: ({ row }) => yesNo(row.original.requiresExplanation) },
    { id: "displayOrder", header: "Order", cell: ({ row }) => row.original.displayOrder ?? dash },
    stateColumn<OffenseItemDto>(),
  ];
}
