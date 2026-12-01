import type { ColumnDef } from "@tanstack/react-table";
import { NameCell } from "@features/fileManager/components/NameCell";
import { RowActionsMenu, type RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { shiftTime } from "@features/scorecards/lib/format";
import {
  deletedByLabel, sizeLabel, trashTypeLabel, typeLabel,
} from "@features/fileManager/lib/rules";
import type { ContentRow, TrashItemDto } from "@features/fileManager/types";


const actionsHeader = () => <span className="sr-only">Actions</span>;

/** Contents table: (untitled actions), Name, Type, Size, Date Uploaded. Folders open on click, in place. */
export function contentColumns(
  actionsFor: (row: ContentRow) => RowAction[],
  openFolder: (id: number) => void,
): ColumnDef<ContentRow, unknown>[] {
  return [
    {
      id: "actions",
      header: actionsHeader,
      cell: ({ row }) => <RowActionsMenu label={row.original.name} actions={actionsFor(row.original)} />,
    },
    {
      id: "name",
      header: "Name",
      cell: ({ row }) => (
        <NameCell folder={row.original.kind === "folder"} name={row.original.name}
          onOpen={row.original.kind === "folder" ? () => openFolder(row.original.id) : undefined} />
      ),
    },
    { id: "type", header: "Type", cell: ({ row }) => typeLabel(row.original) },
    { id: "size", header: "Size", cell: ({ row }) => <span className="tabular-nums">{sizeLabel(row.original.item.sizeBytes)}</span> },
    {
      id: "date",
      header: "Date Uploaded",
      cell: ({ row }) => (row.original.kind === "file" ? shiftTime(row.original.item.uploadedAt) : shiftTime(row.original.item.createdAt)),
    },
  ];
}

export type TrashRow = TrashItemDto & { key: string };

/** Trash table: (untitled actions), Name, Type, Original Location, Deleted By, Deleted At. */
export function trashColumns(actionsFor: (row: TrashItemDto) => RowAction[]): ColumnDef<TrashRow, unknown>[] {
  return [
    {
      id: "actions",
      header: actionsHeader,
      cell: ({ row }) => <RowActionsMenu label={row.original.name} actions={actionsFor(row.original)} />,
    },
    { id: "name", header: "Name", cell: ({ row }) => <NameCell folder={row.original.itemType === "folder"} name={row.original.name} /> },
    { id: "type", header: "Type", cell: ({ row }) => trashTypeLabel(row.original) },
    {
      id: "location",
      header: "Original Location",
      cell: ({ row }) => <span className="break-words">{row.original.location || "Top level"}</span>,
    },
    { id: "deletedBy", header: "Deleted By", cell: ({ row }) => deletedByLabel(row.original.deletedBy) },
    { id: "deletedAt", header: "Deleted At", cell: ({ row }) => shiftTime(row.original.deletedAt) },
  ];
}
