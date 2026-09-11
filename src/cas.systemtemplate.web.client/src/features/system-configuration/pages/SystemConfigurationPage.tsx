import { useMemo, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@shared/components/ui/tabs";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { usePermission } from "@shared/hooks/usePermission";
import {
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

/** A static table: this page's lists are small, so paging and sorting stay client-side. */
const staticTableProps = {
  page: 1,
  sortDirection: "asc" as const,
  onSort: () => undefined,
  onPageChange: () => undefined,
};

export default function SystemConfigurationPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const { has } = usePermission();

  const canViewMenus = has("systemmenu.view");
  const canViewUserAccess = has("useraccess.view");
  const canViewAccessTypes = has("useraccesstype.view");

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

  const menus = systemMenuQueries.useList();
  const grants = userAccessQueries.useList();
  const types = userAccessTypeQueries.useList();

  const removeMenu = systemMenuQueries.useRemove();
  const removeGrant = userAccessQueries.useRemove();
  const removeType = userAccessTypeQueries.useRemove();

  const menuDialog = useDisclosure<SystemMenuDto>();
  const grantDialog = useDisclosure<UserAccessDto>();
  const typeDialog = useDisclosure<UserAccessTypeDto>();

  const [pending, setPending] = useState<PendingDelete | undefined>();

  const [menuSearch, setMenuSearch] = useState("");
  const [grantSearch, setGrantSearch] = useState("");
  const [typeSearch, setTypeSearch] = useState("");

  const menuRows = useMemo(
    () =>
      (menus.data ?? []).filter((menu) => {
        const query = menuSearch.toLowerCase();
        return (
          menu.menuName.toLowerCase().includes(query) ||
          menu.menuPath.toLowerCase().includes(query)
        );
      }),
    [menus.data, menuSearch],
  );

  const grantRows = useMemo(
    () =>
      (grants.data ?? []).filter((grant) => {
        const query = grantSearch.toLowerCase();
        return (
          grant.userFullName.toLowerCase().includes(query) ||
          grant.userEmail.toLowerCase().includes(query)
        );
      }),
    [grants.data, grantSearch],
  );

  const typeRows = useMemo(
    () =>
      (types.data ?? []).filter((type) =>
        type.accessType.toLowerCase().includes(typeSearch.toLowerCase()),
      ),
    [types.data, typeSearch],
  );

  const isDeleting = removeMenu.isPending || removeGrant.isPending || removeType.isPending;

  async function confirmDelete() {
    if (!pending) return;
    try {
      if (pending.kind === "menu") {
        await removeMenu.mutateAsync(pending.row.id);
        toast.success("Menu deleted.");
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
      title: "Delete menu?",
      description:
        "This removes the sidebar entry permanently. If it is this page's own menu, the page stays reachable at /system-configuration.",
      label: "Delete",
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
            // The menu form's access-type picker is populated from useraccesstype.view;
            // without it the dropdown is empty and userAccessTypeId cannot be set, so the
            // "New menu" action is withheld rather than opening an unsaveable form.
            has("systemmenu.create") && has("useraccesstype.view") ? (
              <Button onClick={() => menuDialog.open()}>New menu</Button>
            ) : undefined
          ) : tab === "user-access" ? (
            <Can permission="useraccess.create">
              <Button onClick={() => grantDialog.open()}>Grant access</Button>
            </Can>
          ) : (
            <Can permission="useraccesstype.create">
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
              data={menuRows}
              isLoading={menus.isLoading}
              total={menuRows.length}
              pageSize={menuRows.length || 1}
              sortColumn="menuName"
              search={menuSearch}
              onSearchChange={setMenuSearch}
              {...staticTableProps}
            />
          </TabsContent>
        ) : null}

        {canViewUserAccess ? (
          <TabsContent value="user-access">
            <DataTable
              columns={userAccessColumns(grantDialog.open, (row) => setPending({ kind: "grant", row }))}
              data={grantRows}
              isLoading={grants.isLoading}
              total={grantRows.length}
              pageSize={grantRows.length || 1}
              sortColumn="userFullName"
              search={grantSearch}
              onSearchChange={setGrantSearch}
              {...staticTableProps}
            />
          </TabsContent>
        ) : null}

        {canViewAccessTypes ? (
          <TabsContent value="access-types">
            <DataTable
              columns={userAccessTypeColumns(typeDialog.open, (row) => setPending({ kind: "type", row }))}
              data={typeRows}
              isLoading={types.isLoading}
              total={typeRows.length}
              pageSize={typeRows.length || 1}
              sortColumn="accessType"
              search={typeSearch}
              onSearchChange={setTypeSearch}
              {...staticTableProps}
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
