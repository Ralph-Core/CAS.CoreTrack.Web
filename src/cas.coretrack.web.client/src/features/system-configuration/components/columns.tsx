import type { ColumnDef } from "@tanstack/react-table";
import { IconPencil, IconTrash } from "@tabler/icons-react";
import { Badge } from "@shared/components/ui/badge";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import type {
  SystemMenuDto,
  UserAccessDto,
  UserAccessTypeDto,
} from "@features/system-configuration/types";

function actionsColumn<T>(
  editPermission: string,
  deletePermission: string,
  deleteLabel: string,
  onEdit: (row: T) => void,
  onDelete: (row: T) => void,
): ColumnDef<T, unknown> {
  return {
    id: "actions",
    header: "",
    cell: ({ row }) => (
      <div className="flex justify-end gap-1">
        <Can permission={editPermission}>
          <Button variant="ghost" size="icon" onClick={() => onEdit(row.original)} aria-label="Edit">
            <IconPencil className="h-4 w-4" />
          </Button>
        </Can>
        <Can permission={deletePermission}>
          <Button
            variant="ghost"
            size="icon"
            onClick={() => onDelete(row.original)}
            aria-label={deleteLabel}
          >
            <IconTrash className="h-4 w-4" />
          </Button>
        </Can>
      </div>
    ),
  };
}

function statusColumn<T extends { isActive: boolean }>(): ColumnDef<T, unknown> {
  return {
    accessorKey: "isActive",
    header: "Status",
    cell: ({ row }) => (
      <Badge variant={row.original.isActive ? "default" : "secondary"}>
        {row.original.isActive ? "Active" : "Inactive"}
      </Badge>
    ),
  };
}

const dash = <span className="text-muted-foreground">—</span>;

/** Maps a column id to the server's SortableColumns entry. A column absent from this
 *  map renders unsortable, which is correct: the server rejects anything not in its
 *  own list. parentName is omitted because it is a correlated subquery, not a column. */
export const SYSTEM_MENU_SORT_KEYS: Record<string, string> = {
  menuName: "MenuName",
  menuPath: "MenuPath",
  displayOrder: "DisplayOrder",
  isActive: "IsActive",
};

export function systemMenuColumns(
  onEdit: (menu: SystemMenuDto) => void,
  onDelete: (menu: SystemMenuDto) => void,
): ColumnDef<SystemMenuDto, unknown>[] {
  return [
    { accessorKey: "menuName", header: "Menu" },
    { accessorKey: "menuPath", header: "Path" },
    {
      id: "accessTypeNames",
      header: "Access types",
      cell: ({ row }) => row.original.accessTypeNames.join(", ") || dash,
    },
    {
      accessorKey: "parentMenuName",
      header: "Parent",
      cell: ({ row }) => row.original.parentMenuName ?? dash,
    },
    {
      accessorKey: "displayOrder",
      header: "Order",
      cell: ({ row }) => row.original.displayOrder ?? dash,
    },
    statusColumn<SystemMenuDto>(),
    actionsColumn("systemsettings.edit", "systemsettings.delete", "Delete", onEdit, onDelete),
  ];
}

/** userFullName is omitted on purpose: the server concatenates it in the projection,
 *  so it is not a sortable column. Email sorts in its place. */
export const USER_ACCESS_SORT_KEYS: Record<string, string> = {
  userEmail: "UserEmail",
  accessTypeName: "AccessTypeName",
  isActive: "IsActive",
};

export function userAccessColumns(
  onEdit: (grant: UserAccessDto) => void,
  onDelete: (grant: UserAccessDto) => void,
): ColumnDef<UserAccessDto, unknown>[] {
  return [
    { accessorKey: "userFullName", header: "User" },
    { accessorKey: "userEmail", header: "Email" },
    { accessorKey: "accessTypeName", header: "Access type" },
    statusColumn<UserAccessDto>(),
    actionsColumn("systemsettings.edit", "systemsettings.delete", "Deactivate", onEdit, onDelete),
  ];
}

/** The two counts are correlated subqueries rather than columns, so they stay
 *  unsortable. */
export const USER_ACCESS_TYPE_SORT_KEYS: Record<string, string> = {
  accessTypeName: "AccessTypeName",
  accessTypeCode: "AccessTypeCode",
  displayOrder: "DisplayOrder",
  isActive: "IsActive",
};

export function userAccessTypeColumns(
  onEdit: (type: UserAccessTypeDto) => void,
  onDelete: (type: UserAccessTypeDto) => void,
): ColumnDef<UserAccessTypeDto, unknown>[] {
  return [
    { accessorKey: "accessTypeName", header: "Name" },
    { accessorKey: "accessTypeCode", header: "Code" },
    { accessorKey: "menuCount", header: "Menus" },
    { accessorKey: "activeGrantCount", header: "Users" },
    statusColumn<UserAccessTypeDto>(),
    actionsColumn("systemsettings.edit", "systemsettings.delete", "Deactivate", onEdit, onDelete),
  ];
}
