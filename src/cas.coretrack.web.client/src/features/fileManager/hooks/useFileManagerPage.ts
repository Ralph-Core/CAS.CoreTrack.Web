import { useMemo, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { useFolderContents, useFolderTree, useTrashItems } from "@features/fileManager/queries";
import { buildTree } from "@features/fileManager/lib/tree";
import { contentRows, filterByName, folderFromParam } from "@features/fileManager/lib/rules";
import type { FileItemDto, ItemRef } from "@features/fileManager/types";

/**
 * The File Manager page's state: which folder is open and whether the Trash is shown (both in the URL, so a
 * reload or a shared link lands in the same place), the three reads, the name search and the open dialogs.
 * The folder and the Trash are read only after the tree answered: a caller who is refused (ruling R13, 409) is
 * refused by the first read, and the page then shows that one message.
 */
export function useFileManagerPage() {
  const [params, setParams] = useSearchParams();
  const folderId = folderFromParam(params.get("folder"));
  const trashView = params.get("view") === "trash";
  const [search, setSearch] = useState("");
  const [creatingFolder, setCreatingFolder] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [renaming, setRenaming] = useState<ItemRef | null>(null);
  const [moving, setMoving] = useState<ItemRef | null>(null);
  const [viewing, setViewing] = useState<FileItemDto | null>(null);

  const tree = useFolderTree();
  const allowed = tree.isSuccess;
  const contents = useFolderContents(folderId, allowed && !trashView);
  const trash = useTrashItems(allowed && trashView);
  const roots = useMemo(() => buildTree(tree.data ?? []), [tree.data]);
  const rows = useMemo(() => filterByName(contentRows(contents.data), search), [contents.data, search]);
  const trashRows = useMemo(
    () => filterByName((trash.data ?? []).map((item) => ({ ...item, key: `${item.itemType}-${item.id}` })), search),
    [trash.data, search],
  );

  function navigate(next: { folder?: number | null; trash?: boolean }) {
    const query: Record<string, string> = {};
    const folder = next.folder === undefined ? folderId : next.folder;
    if (next.trash) query.view = "trash";
    else if (folder !== null) query.folder = String(folder);
    setSearch("");
    setParams(query);
  }

  return {
    folderId, trashView, search, setSearch, tree, roots, contents, trash, rows, trashRows,
    openFolder: (id: number | null) => navigate({ folder: id }),
    showTrash: (on: boolean) => navigate({ trash: on, folder: null }),
    dialogs: { creatingFolder, setCreatingFolder, uploading, setUploading, renaming, setRenaming, moving, setMoving, viewing, setViewing },
  };
}

export type FileManagerPage = ReturnType<typeof useFileManagerPage>;
