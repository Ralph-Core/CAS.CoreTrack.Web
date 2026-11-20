import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@shared/components/ui/tabs";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDataTable } from "@shared/hooks/useDataTable";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { usePermission } from "@shared/hooks/usePermission";
import {
  SYSTEM_MENU_SORT_KEYS,
  USER_ACCESS_SORT_KEYS,
  USER_ACCESS_TYPE_SORT_KEYS,
  systemMenuColumns,
  userAccessColumns,
  userAccessTypeColumns,
} from "@features/system-configuration/components/columns";
import { SystemMenuFormDialog } from "@features/system-configuration/components/SystemMenuFormDialog";
import { UserAccessFormDialog } from "@features/system-configuration/components/UserAccessFormDialog";
import { UserAccessTypeFormDialog } from "@features/system-configuration/components/UserAccessTypeFormDialog";
import {
  systemMenuQueries,
  userAccessQueries,
  userAccessTypeQueries,
} from "@features/system-configuration/queries";
import type {
  SystemMenuDto,
  UserAccessDto,
  UserAccessTypeDto,
} from "@features/system-configuration/types";

type PendingDelete =
  | { kind: "menu"; row: SystemMenuDto }
  | { kind: "grant"; row: UserAccessDto }
  | { kind: "type"; row: UserAccessTypeDto };

type TabKey = "menus" | "user-access" | "access-types";

/** Each tab is its own server-paged table: the three keep independent page, sort and
 *  search state, so switching tabs does not disturb the other two. */
export default function SystemConfigurationPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const { has } = usePermission();

  // All three tabs share one set of codes on the server, so a role sees all tabs or none.
  const canViewMenus = has("systemsettings.view");
  const canViewUserAccess = canViewMenus;
  const canViewAccessTypes = canViewMenus;

  // The first tab (in display order) the user actually has permission to see.
  // Falls back to "menus" only when the user can see none of them — the tab
  // content itself is still gated below, so nothing renders in that case.
  const firstVisibleTab: TabKey = canViewMenus
    ? "menus"
    : canViewUserAccess
      ? "user-access"
      : canViewAccessTypes
        ? "access-types"
        : "menus";

  const requestedTab = searchParams.get("tab");
  const tabIsVisible =
    (requestedTab === "menus" && canViewMenus) ||
    (requestedTab === "user-access" && canViewUserAccess) ||
    (requestedTab === "access-types" && canViewAccessTypes);
  const tab: TabKey = tabIsVisible ? (requestedTab as TabKey) : firstVisibleTab;

  const menuTable = useDataTable({ defaultSort: "MenuName" });
  const grantTable = useDataTable({ defaultSort: "UserEmail" });
  const typeTable = useDataTable({ defaultSort: "AccessTypeName" });

  const menus = systemMenuQueries.useTable(menuTable.request);
  const grants = userAccessQueries.useTable(grantTable.request);
  const types = userAccessTypeQueries.useTable(typeTable.request);

  const removeMenu = systemMenuQueries.useRemove();
  const removeGrant = userAccessQueries.useRemove();
  const removeType = userAccessTypeQueries.useRemove();

  const menuDialog = useDisclosure<SystemMenuDto>();
  const grantDialog = useDisclosure<UserAccessDto>();
  const typeDialog = useDisclosure<UserAccessTypeDto>();

  const [pending, setPending] = useState<PendingDelete | undefined>();

  const isDeleting = removeMenu.isPending || removeGrant.isPending || removeType.isPending;

  async function confirmDelete() {
    if (!pending) return;
    try {
      if (pending.kind === "menu") {
        await removeMenu.mutateAsync(pending.row.id);
        toast.success("Menu removed.");
      } else if (pending.kind === "grant") {
        await removeGrant.mutateAsync(pending.row.id);
        toast.success("Access grant deactivated.");
      } else {
        await removeType.mutateAsync(pending.row.id);
        toast.success("Access type deactivated.");
      }
    } catch (error) {
      // The server's 409 message names the guard that refused, so show it verbatim.
      toast.error(error instanceof Error ? error.message : "Could not complete that.");
    } finally {
      setPending(undefined);
    }
  }

  const deleteCopy: Record<PendingDelete["kind"], { title: string; description: string; label: string }> = {
    menu: {
      title: "Remove menu?",
      description:
        "The menu will be removed and no longer available. If it is this page's own menu, the page stays reachable at /system-configuration.",
      label: "Remove",
    },
    grant: {
      title: "Deactivate access grant?",
      description: "The user loses access to this system at their next login.",
      label: "Deactivate",
    },
    type: {
      title: "Deactivate access type?",
      description: "The type is hidden from pickers. Existing menus and grants keep pointing at it.",
      label: "Deactivate",
    },
  };

  return (
    <>
      <PageHeader
        title="System Configuration"
        description="Menus, user access, and access types for this system."
        action={
          tab === "menus" ? (
            <Can permission="systemsettings.create">
              <Button onClick={() => menuDialog.open()}>New menu</Button>
            </Can>
          ) : tab === "user-access" ? (
            <Can permission="systemsettings.create">
              <Button onClick={() => grantDialog.open()}>Grant access</Button>
            </Can>
          ) : (
            <Can permission="systemsettings.create">
              <Button onClick={() => typeDialog.open()}>New access type</Button>
            </Can>
          )
        }
      />

      <Tabs value={tab} onValueChange={(value) => setSearchParams({ tab: value })}>
        <TabsList>
          {canViewMenus ? <TabsTrigger value="menus">Menus</TabsTrigger> : null}
          {canViewUserAccess ? <TabsTrigger value="user-access">User Access</TabsTrigger> : null}
          {canViewAccessTypes ? <TabsTrigger value="access-types">Access Types</TabsTrigger> : null}
        </TabsList>

        {canViewMenus ? (
          <TabsContent value="menus">
            <DataTable
              columns={systemMenuColumns(menuDialog.open, (row) => setPending({ kind: "menu", row }))}
              data={menus.data?.data ?? []}
              isLoading={menus.isLoading}
              total={menus.data?.recordsFiltered ?? 0}
              page={menuTable.page}
              pageSize={menuTable.pageSize}
              sortColumn={menuTable.sortColumn}
              sortDirection={menuTable.sortDirection}
              search={menuTable.search}
              sortKeyFor={(columnId) => SYSTEM_MENU_SORT_KEYS[columnId]}
              onSearchChange={menuTable.setSearch}
              onSort={menuTable.onSort}
              onPageChange={menuTable.onPageChange}
            />
          </TabsContent>
        ) : null}

        {canViewUserAccess ? (
          <TabsContent value="user-access">
            <DataTable
              columns={userAccessColumns(grantDialog.open, (row) => setPending({ kind: "grant", row }))}
              data={grants.data?.data ?? []}
              isLoading={grants.isLoading}
              total={grants.data?.recordsFiltered ?? 0}
              page={grantTable.page}
              pageSize={grantTable.pageSize}
              sortColumn={grantTable.sortColumn}
              sortDirection={grantTable.sortDirection}
              search={grantTable.search}
              sortKeyFor={(columnId) => USER_ACCESS_SORT_KEYS[columnId]}
              onSearchChange={grantTable.setSearch}
              onSort={grantTable.onSort}
              onPageChange={grantTable.onPageChange}
            />
          </TabsContent>
        ) : null}

        {canViewAccessTypes ? (
          <TabsContent value="access-types">
            <DataTable
              columns={userAccessTypeColumns(typeDialog.open, (row) => setPending({ kind: "type", row }))}
              data={types.data?.data ?? []}
              isLoading={types.isLoading}
              total={types.data?.recordsFiltered ?? 0}
              page={typeTable.page}
              pageSize={typeTable.pageSize}
              sortColumn={typeTable.sortColumn}
              sortDirection={typeTable.sortDirection}
              search={typeTable.search}
              sortKeyFor={(columnId) => USER_ACCESS_TYPE_SORT_KEYS[columnId]}
              onSearchChange={typeTable.setSearch}
              onSort={typeTable.onSort}
              onPageChange={typeTable.onPageChange}
            />
          </TabsContent>
        ) : null}
      </Tabs>

      <SystemMenuFormDialog open={menuDialog.isOpen} menu={menuDialog.data} onClose={menuDialog.close} />
      <UserAccessFormDialog open={grantDialog.isOpen} grant={grantDialog.data} onClose={grantDialog.close} />
      <UserAccessTypeFormDialog
        open={typeDialog.isOpen}
        accessType={typeDialog.data}
        onClose={typeDialog.close}
      />

      <ConfirmDialog
        open={pending !== undefined}
        title={pending ? deleteCopy[pending.kind].title : ""}
        description={pending ? deleteCopy[pending.kind].description : ""}
        confirmLabel={pending ? deleteCopy[pending.kind].label : ""}
        isPending={isDeleting}
        onConfirm={confirmDelete}
        onCancel={() => setPending(undefined)}
      />
    </>
  );
}
