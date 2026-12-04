import { toast } from "sonner";
import { useFileManagerMutations } from "@features/fileManager/queries";
import type { FileManagerPage } from "@features/fileManager/hooks/useFileManagerPage";
import { splitFileName, joinFileName } from "@features/fileManager/lib/names";
import { MoveDialog } from "@features/fileManager/components/MoveDialog";
import { NameDialog } from "@features/fileManager/components/NameDialog";
import { UploadDialog } from "@features/fileManager/components/UploadDialog";
import { ViewerDialog } from "@features/fileManager/components/ViewerDialog";

/** Every dialog of the page, driven by `page.dialogs`. Rename edits a file's base name only (the extension is shown). */
export function FileManagerDialogs({ page }: { page: FileManagerPage }) {
  const { creatingFolder, setCreatingFolder, uploading, setUploading, renaming, setRenaming, moving, setMoving, viewing, setViewing } = page.dialogs;
  const { createFolder, rename } = useFileManagerMutations();
  const split = renaming?.kind === "file" ? splitFileName(renaming.name) : { base: renaming?.name ?? "", extension: "" };

  return (
    <>
      <NameDialog open={creatingFolder} title="New Folder" label="Folder name" submitLabel="Create" initial=""
        onClose={() => setCreatingFolder(false)}
        onSubmit={async (name) => {
          await createFolder.mutateAsync({ parentFolderId: page.folderId, name });
          toast.success("Folder created successfully.");
        }} />
      <NameDialog open={renaming !== null} title={renaming?.kind === "folder" ? "Rename Folder" : "Rename File"}
        label={renaming?.kind === "folder" ? "Folder name" : "File name"} submitLabel="Rename"
        initial={split.base} suffix={split.extension || undefined} onClose={() => setRenaming(null)}
        onSubmit={async (name) => {
          if (!renaming) return;
          await rename.mutateAsync({ item: renaming, name: joinFileName(name, split.extension) });
          toast.success(renaming.kind === "folder" ? "Folder renamed successfully." : "File renamed successfully.");
        }} />
      <MoveDialog item={moving} roots={page.roots} currentFolderId={page.folderId} onClose={() => setMoving(null)} />
      <UploadDialog open={uploading} folderId={page.folderId} onClose={() => setUploading(false)} />
      <ViewerDialog file={viewing} onClose={() => setViewing(null)} />
    </>
  );
}
