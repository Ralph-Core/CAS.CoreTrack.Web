import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { ConfirmDialog } from "@shared/components/common/ConfirmDialog";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { useDisclosure } from "@shared/hooks/useDisclosure";
import { CategoryFormDialog } from "@features/categories/components/CategoryFormDialog";
import { categoryColumns } from "@features/categories/components/columns";
import { categoryQueries } from "@features/categories/queries";
import type { CategoryDto } from "@features/categories/types";

export default function CategoriesPage() {
  const { data, isLoading } = categoryQueries.useList();
  const remove = categoryQueries.useRemove();
  const formDialog = useDisclosure<CategoryDto>();
  const [pendingDelete, setPendingDelete] = useState<CategoryDto | undefined>();
  const [search, setSearch] = useState("");

  // Matches name only. A module whose users expect the search to also cover
  // description (or other fields) should extend this predicate accordingly.
  const rows = (data ?? []).filter((category) =>
    category.name.toLowerCase().includes(search.toLowerCase()),
  );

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
        data={rows}
        isLoading={isLoading}
        total={rows.length}
        page={1}
        pageSize={rows.length || 1}
        sortColumn="name"
        sortDirection="asc"
        search={search}
        onSearchChange={setSearch}
        onSort={() => undefined}
        onPageChange={() => undefined}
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
