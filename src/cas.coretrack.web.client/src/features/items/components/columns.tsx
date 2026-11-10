import type { ColumnDef } from "@tanstack/react-table";
import { IconPencil, IconTrash } from "@tabler/icons-react";
import { Badge } from "@shared/components/ui/badge";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ITEM_STATUS_LABELS, type ItemDto } from "@features/items/types";

/** Maps a column id to the server's SortableColumns entry.
 *  A column absent from this map renders unsortable — which is correct,
 *  because the server rejects anything not in its own list. */
export const ITEM_SORT_KEYS: Record<string, string> = {
  name: "Name",
  unitPrice: "UnitPrice",
  quantity: "Quantity",
  status: "Status",
};

export function itemColumns(
  onEdit: (item: ItemDto) => void,
  onDelete: (item: ItemDto) => void,
): ColumnDef<ItemDto, unknown>[] {
  return [
    { accessorKey: "name", header: "Name" },
    { accessorKey: "categoryName", header: "Category" },
    {
      accessorKey: "unitPrice",
      header: "Unit price",
      cell: ({ row }) => row.original.unitPrice.toFixed(2),
    },
    { accessorKey: "quantity", header: "Quantity" },
    {
      accessorKey: "status",
      header: "Status",
      cell: ({ row }) => <Badge variant="outline">{ITEM_STATUS_LABELS[row.original.status]}</Badge>,
    },
    {
      // Mirrors the Categories module's soft-delete indicator. Without it, deactivating
      // an item looks like a no-op: the list endpoint returns deactivated rows too
      // (see CONVENTIONS.md's "List endpoints return every row"), so the row stays put
      // and only this badge shows that anything happened. Headed "Active" rather than
      // "Status" because Items already has a domain Status column above.
      // Absent from ITEM_SORT_KEYS on purpose: IsActive is not in the server's
      // SortableColumns, so the column renders unsortable.
      accessorKey: "isActive",
      header: "Active",
      cell: ({ row }) => (
        <Badge variant={row.original.isActive ? "default" : "secondary"}>
          {row.original.isActive ? "Active" : "Inactive"}
        </Badge>
      ),
    },
    {
      id: "actions",
      header: "",
      cell: ({ row }) => (
        <div className="flex justify-end gap-1">
          <Can permission="item.edit">
            <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
              <IconPencil className="h-4 w-4" />
            </Button>
          </Can>
          <Can permission="item.delete">
            <Button variant="ghost" size="icon" onClick={() => onDelete(row.original)} aria-label="Deactivate">
              <IconTrash className="h-4 w-4" />
            </Button>
          </Can>
        </div>
      ),
    },
  ];
}
