import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDataTable } from "@shared/hooks/useDataTable";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { CategoryFormDialog } from "@features/categories/components/CategoryFormDialog";
import { CATEGORY_SORT_KEYS, categoryColumns } from "@features/categories/components/columns";
import { categoryQueries } from "@features/categories/queries";
import type { CategoryDto } from "@features/categories/types";

export default function CategoriesPage() {
  const table = useDataTable({ defaultSort: "Name" });
  const { data, isLoading } = categoryQueries.useTable(table.request);
  const remove = categoryQueries.useRemove();
  const formDialog = useDisclosure<CategoryDto>();
  const [pendingDelete, setPendingDelete] = useState<CategoryDto | undefined>();

  async function confirmDelete() {
    if (!pendingDelete) return;
    try {
      await remove.mutateAsync(pendingDelete.id);
      toast.success("Category deactivated.");
    } catch {
      toast.error("Could not deactivate the category.");
    } finally {
      setPendingDelete(undefined);
    }
  }

  return (
    <>
      <PageHeader
        title="Categories"
        description="Lookup values that items are grouped by."
        action={
          <Can permission="category.create">
            <Button onClick={() => formDialog.open()}>New category</Button>
          </Can>
        }
      />

      <DataTable
        columns={categoryColumns(formDialog.open, setPendingDelete)}
        data={data?.data ?? []}
        isLoading={isLoading}
        total={data?.recordsFiltered ?? 0}
        page={table.page}
        pageSize={table.pageSize}
        sortColumn={table.sortColumn}
        sortDirection={table.sortDirection}
        search={table.search}
        sortKeyFor={(columnId) => CATEGORY_SORT_KEYS[columnId]}
        onSearchChange={table.setSearch}
        onSort={table.onSort}
        onPageChange={table.onPageChange}
      />

      <CategoryFormDialog
        open={formDialog.isOpen}
        category={formDialog.data}
        onClose={formDialog.close}
      />

      <ConfirmDialog
        open={pendingDelete !== undefined}
        title="Deactivate category?"
        description={`"${pendingDelete?.name}" will be hidden from pickers. Existing items keep their category.`}
        confirmLabel="Deactivate"
        isPending={remove.isPending}
        onConfirm={confirmDelete}
        onCancel={() => setPendingDelete(undefined)}
      />
    </>
  );
}
