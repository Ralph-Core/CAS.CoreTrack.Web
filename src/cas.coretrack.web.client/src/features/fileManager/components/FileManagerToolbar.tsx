import { IconArrowLeft, IconFolderPlus, IconTrash, IconUpload } from "@tabler/icons-react";
import { Button } from "@shared/components/ui/button";
import { Can } from "@shared/components/common/Can";
import { useIsReadOnlyView } from "@shared/coretrack/lib/readOnlyView";
import type { FileManagerPage } from "@features/fileManager/hooks/useFileManagerPage";
import { FILE_MANAGER_PERMISSIONS as P } from "@features/fileManager/lib/rules";

/** New Folder / Upload Files (not in the Trash, not in a read-only view) and the Trash toggle. */
export function FileManagerToolbar({ page }: { page: FileManagerPage }) {
  const readOnly = useIsReadOnlyView();
  const { setCreatingFolder, setUploading } = page.dialogs;
  return (
    <div className="flex flex-wrap items-center justify-end gap-2">
      {!page.trashView && !readOnly ? (
        <>
          <Can permission={P.create}>
            <Button variant="outline" onClick={() => setCreatingFolder(true)}><IconFolderPlus aria-hidden />New Folder</Button>
          </Can>
          <Can permission={P.create}>
            <Button onClick={() => setUploading(true)}><IconUpload aria-hidden />Upload Files</Button>
          </Can>
        </>
      ) : null}
      <Button variant={page.trashView ? "default" : "outline"} aria-pressed={page.trashView} onClick={() => page.showTrash(!page.trashView)}>
        {page.trashView ? <><IconArrowLeft aria-hidden />Back to files</> : <><IconTrash aria-hidden />Trash</>}
      </Button>
    </div>
  );
}
