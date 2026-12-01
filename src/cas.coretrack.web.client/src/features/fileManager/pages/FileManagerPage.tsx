import { useMemo } from "react";
import { DataTable } from "@shared/components/common/DataTable";
import { PageHeader } from "@shared/components/common/PageHeader";
import { LoadError } from "@features/scorecards/components/LoadError";
import { contentColumns, trashColumns } from "@features/fileManager/components/columns";
import { FileManagerDialogs } from "@features/fileManager/components/FileManagerDialogs";
import { FileManagerToolbar } from "@features/fileManager/components/FileManagerToolbar";
import { FolderBreadcrumb } from "@features/fileManager/components/FolderBreadcrumb";
import { FolderTree } from "@features/fileManager/components/FolderTree";
import { useFileManagerPage } from "@features/fileManager/hooks/useFileManagerPage";
import { useItemActions } from "@features/fileManager/hooks/useItemActions";
import { ancestorIds } from "@features/fileManager/lib/tree";

/**
 * File Manager (Administrators only, BR-FMG-001): folder tree, breadcrumb and contents table, or the Trash. A caller
 * the server refuses (ruling R13, 409) sees the server's message in place of the page.
 */
export default function FileManagerPage() {
  const page = useFileManagerPage();
  const actions = useItemActions(page);
  const { tree, contents, trash } = page;
  const ancestors = useMemo(() => ancestorIds(tree.data ?? [], page.folderId), [tree.data, page.folderId]);
  const list = page.trashView ? trash : contents;
  const refused = tree.isError ? tree : null;

  return (
    <div className="min-w-0 space-y-4">
      <PageHeader title="File Manager" description="Organisation files, in folders. Deleted items stay in the Trash until they are purged."
        action={refused ? null : <FileManagerToolbar page={page} />} />
      {refused ? (
        <LoadError error={refused.error} what="the File Manager" onRetry={() => void refused.refetch()} />
      ) : (
        <div className={page.trashView ? "min-w-0" : "grid min-w-0 gap-4 lg:grid-cols-[16rem_minmax(0,1fr)]"}>
          {page.trashView ? null : <aside className="max-h-56 overflow-auto rounded-lg border p-2 lg:max-h-none">
            <FolderTree roots={page.roots} current={page.folderId} ancestors={ancestors} onOpen={page.openFolder} />
          </aside>}
          <section className="min-w-0 space-y-3" aria-label={page.trashView ? "Trash" : "Folder contents"}>
            {page.trashView ? <h2 className="text-lg font-semibold">Trash</h2>
              : <FolderBreadcrumb trail={contents.data?.breadcrumb ?? []} onOpen={page.openFolder} />}
            {list.isError ? <LoadError error={list.error} what={page.trashView ? "the Trash" : "this folder"} onRetry={() => void list.refetch()} /> : null}
            {page.trashView ? (
              <DataTable columns={trashColumns(actions.trashActions)} data={page.trashRows} isLoading={trash.isLoading}
                total={page.trashRows.length} search={page.search} onSearchChange={page.setSearch}
                searchLabel="Search the Trash" emptyMessage="The Trash is empty." />
            ) : (
              <DataTable columns={contentColumns(actions.contentActions, page.openFolder)} data={page.rows}
                isLoading={contents.isLoading || tree.isLoading} total={page.rows.length} search={page.search}
                onSearchChange={page.setSearch} searchLabel="Search this folder" emptyMessage="This folder is empty." />
            )}
          </section>
        </div>
      )}
      <FileManagerDialogs page={page} />
    </div>
  );
}
