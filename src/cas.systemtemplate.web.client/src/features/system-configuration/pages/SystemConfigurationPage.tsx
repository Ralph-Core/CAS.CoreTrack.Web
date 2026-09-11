import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@shared/components/ui/tabs";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDisclosure } from "@shared/hooks/useDisclosure";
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

/** A static table: this page's lists are small, so paging and sorting stay client-side. */
const staticTableProps = {
  page: 1,
  sortDirection: "asc" as const,
  onSort: () => undefined,
  onPageChange: () => undefined,
};

export default function SystemConfigurationPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const tab = searchParams.get("tab") ?? "menus";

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
            <Can permission="systemmenu.create">
              <Button onClick={() => menuDialog.open()}>New menu</Button>
            </Can>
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
          <TabsTrigger value="menus">Menus</TabsTrigger>
          <TabsTrigger value="user-access">User Access</TabsTrigger>
          <TabsTrigger value="access-types">Access Types</TabsTrigger>
        </TabsList>

        <TabsContent value="menus">
          <DataTable
            columns={systemMenuColumns(menuDialog.open, (row) => setPending({ kind: "menu", row }))}
            data={menus.data ?? []}
            isLoading={menus.isLoading}
            total={menus.data?.length ?? 0}
            pageSize={menus.data?.length || 1}
            sortColumn="menuName"
            search=""
            onSearchChange={() => undefined}
            {...staticTableProps}
          />
        </TabsContent>

        <TabsContent value="user-access">
          <DataTable
            columns={userAccessColumns(grantDialog.open, (row) => setPending({ kind: "grant", row }))}
            data={grants.data ?? []}
            isLoading={grants.isLoading}
            total={grants.data?.length ?? 0}
            pageSize={grants.data?.length || 1}
            sortColumn="userFullName"
            search=""
            onSearchChange={() => undefined}
            {...staticTableProps}
          />
        </TabsContent>

        <TabsContent value="access-types">
          <DataTable
            columns={userAccessTypeColumns(typeDialog.open, (row) => setPending({ kind: "type", row }))}
            data={types.data ?? []}
            isLoading={types.isLoading}
            total={types.data?.length ?? 0}
            pageSize={types.data?.length || 1}
            sortColumn="accessType"
            search=""
            onSearchChange={() => undefined}
            {...staticTableProps}
          />
        </TabsContent>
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
