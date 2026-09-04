import type { ColumnDef } from "@tanstack/react-table";
import { Pencil, Trash2 } from "lucide-react";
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
      id: "actions",
      header: "",
      cell: ({ row }) => (
        <div className="flex justify-end gap-1">
          <Can permission="item.edit">
            <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
              <Pencil className="h-4 w-4" />
            </Button>
          </Can>
          <Can permission="item.delete">
            <Button variant="ghost" size="icon" onClick={() => onDelete(row.original)} aria-label="Deactivate">
              <Trash2 className="h-4 w-4" />
            </Button>
          </Can>
        </div>
      ),
    },
  ];
}
