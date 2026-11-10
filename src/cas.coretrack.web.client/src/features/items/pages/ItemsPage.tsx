import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDataTable } from "@shared/hooks/useDataTable";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { ItemFormDialog } from "@features/items/components/ItemFormDialog";
import { ITEM_SORT_KEYS, itemColumns } from "@features/items/components/columns";
import { itemQueries } from "@features/items/queries";
import type { ItemDto } from "@features/items/types";

export default function ItemsPage() {
  const table = useDataTable({ defaultSort: "Name" });
  const { data, isLoading } = itemQueries.useTable(table.request);
  const remove = itemQueries.useRemove();
  const formDialog = useDisclosure<ItemDto>();
  const [pendingDelete, setPendingDelete] = useState<ItemDto | undefined>();

  async function confirmDelete() {
    if (!pendingDelete) return;
    try {
      await remove.mutateAsync(pendingDelete.id);
      toast.success("Item deactivated.");
    } catch {
      toast.error("Could not deactivate the item.");
    } finally {
      setPendingDelete(undefined);
    }
  }

  return (
    <>
      <PageHeader
        title="Items"
        description="Stock records, paged and sorted by the server."
        action={
          <Can permission="item.create">
            <Button onClick={() => formDialog.open()}>New item</Button>
          </Can>
        }
      />

      <DataTable
        columns={itemColumns(formDialog.open, setPendingDelete)}
        data={data?.data ?? []}
        isLoading={isLoading}
        total={data?.recordsFiltered ?? 0}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => ITEM_SORT_KEYS[columnId]}
        onSearchChange={table.setSearch}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
      />

      <ItemFormDialog open={formDialog.isOpen} item={formDialog.data} onClose={formDialog.close} />

      <ConfirmDialog
        open={pendingDelete !== undefined}
        title="Deactivate item?"
        description={`"${pendingDelete?.name}" will be marked inactive and hidden from pickers. It stays in this table, flagged Inactive, and existing references keep it.`}
        confirmLabel="Deactivate"
        isPending={remove.isPending}
        onConfirm={confirmDelete}
        onCancel={() => setPendingDelete(undefined)}
      />
    </>
  );
}
