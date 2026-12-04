import {
  IconDownload, IconEye, IconFolderOpen, IconFolderShare, IconPencil, IconRestore, IconTrash, IconTrashX,
} from "@tabler/icons-react";
import { toast } from "sonner";
import type { RowAction } from "@shared/coretrack/components/RowActionsMenu";
import { saveBlob } from "@shared/coretrack/lib/download";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { fileManagerApi } from "@features/fileManager/api";
import { isStale, useFileManagerMutations, useInvalidateFileManager } from "@features/fileManager/queries";
import type { FileManagerPage } from "@features/fileManager/hooks/useFileManagerPage";
import { canViewInline } from "@features/fileManager/lib/viewer";
import { FILE_MANAGER_PERMISSIONS as P, purgeWording, refOf, trashWording } from "@features/fileManager/lib/rules";
import type { ContentRow, FileItemDto, ItemRef, TrashItemDto } from "@features/fileManager/types";

/**
 * Saves a file as an attachment through the authenticated client (GET /files/{id}/download, always an attachment,
 * ruling R15). Resolves after toasting, never rejects; a 404/409 (trashed meanwhile) refreshes the listing.
 */
export function useFileDownload() {
  const invalidate = useInvalidateFileManager();
  return async (file: Pick<FileItemDto, "fileId" | "fileName">) => {
    const toastId = toast.loading(`Downloading ${file.fileName}...`);
    try {
      const { blob, fileName } = await fileManagerApi.download(file.fileId);
      saveBlob(blob, fileName ?? file.fileName);
      toast.success("File downloaded successfully!", { id: toastId });
    } catch (error) {
      toast.error(`Failed to download file. ${apiErrorMessage(error, "Please try again.")}`, { id: toastId });
      if (isStale(error)) void invalidate();
    }
  };
}

/**
 * The ⋯ menus. A failed write toasts the server's message (RowActionsMenu does) after refetching on a 409/404, so
 * a non-Admin or an out-of-date screen sees the server's words, never a crash. Delete asks first and says it moves
 * to the Trash (ruling R16); Purge asks with the strong wording.
 */
export function useItemActions(page: FileManagerPage) {
  const m = useFileManagerMutations();
  const invalidate = useInvalidateFileManager();
  const download = useFileDownload();
  const { setRenaming, setMoving, setViewing } = page.dialogs;

  async function run(action: () => Promise<unknown>, success: string) {
    try {
      await action();
      toast.success(success);
    } catch (error) {
      if (isStale(error)) void invalidate();
      throw error;
    }
  }

  const contentActions = (row: ContentRow): RowAction[] => {
    const item: ItemRef = refOf(row);
    const open: RowAction[] = row.kind === "folder"
      ? [{ id: "open", label: "Open", icon: IconFolderOpen, readonly: true, onSelect: () => page.openFolder(row.id) }]
      : [
        ...(canViewInline(row.item)
          ? [{ id: "view", label: "View", icon: IconEye, readonly: true, onSelect: () => setViewing(row.item) } satisfies RowAction]
          : []),
        { id: "download", label: "Download", icon: IconDownload, readonly: true, onSelect: () => download(row.item) },
      ];
    return [
      ...open,
      { id: "rename", label: "Rename", icon: IconPencil, permission: P.edit, onSelect: () => setRenaming(item) },
      { id: "move", label: "Move to Folder", icon: IconFolderShare, permission: P.edit, onSelect: () => setMoving(item) },
      {
        id: "delete", label: "Delete", icon: IconTrash, destructive: true, permission: P.delete,
        confirm: trashWording(item),
        onSelect: () => run(() => m.trash.mutateAsync(item), item.kind === "folder" ? "Folder moved to the Trash." : "File moved to the Trash."),
      },
    ];
  };

  const trashActions = (row: TrashItemDto): RowAction[] => {
    const item: ItemRef = { kind: row.itemType, id: row.id, name: row.name };
    return [
      {
        id: "restore", label: "Restore", icon: IconRestore, permission: P.edit,
        onSelect: () => run(() => m.restore.mutateAsync(item), "Restored successfully."),
      },
      {
        id: "purge", label: "Delete permanently", icon: IconTrashX, destructive: true, permission: P.delete,
        confirm: purgeWording(row),
        onSelect: () => run(() => m.purge.mutateAsync(item), row.itemType === "folder" ? "Folder purged." : "File purged."),
      },
    ];
  };

  return { contentActions, trashActions, download };
}
