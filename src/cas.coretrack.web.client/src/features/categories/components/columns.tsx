import type { ColumnDef } from "@tanstack/react-table";
import { IconPencil, IconTrash } from "@tabler/icons-react";
import { Badge } from "@shared/components/ui/badge";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import type { CategoryDto } from "@features/categories/types";

/** Maps a column id to the server's SortableColumns entry.
 *  A column absent from this map renders unsortable — which is correct,
 *  because the server rejects anything not in its own list. */
export const CATEGORY_SORT_KEYS: Record<string, string> = {
  name: "Name",
  isActive: "IsActive",
};

export function categoryColumns(
  onEdit: (category: CategoryDto) => void,
  onDelete: (category: CategoryDto) => void,
): ColumnDef<CategoryDto, unknown>[] {
  return [
    { accessorKey: "name", header: "Name" },
    {
      accessorKey: "description",
      header: "Description",
      cell: ({ row }) => row.original.description ?? <span className="text-muted-foreground">—</span>,
    },
    {
      accessorKey: "isActive",
      header: "Status",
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
          <Can permission="category.edit">
            <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
              <IconPencil className="h-4 w-4" />
            </Button>
          </Can>
          <Can permission="category.delete">
            <Button variant="ghost" size="icon" onClick={() => onDelete(row.original)} aria-label="Deactivate">
              <IconTrash className="h-4 w-4" />
            </Button>
          </Can>
        </div>
      ),
    },
  ];
}
