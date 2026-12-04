import type { ContentRow, FolderContentsDto, ItemRef, TrashItemDto } from "@features/fileManager/types";
import { formatBytes } from "@shared/coretrack/lib/filePurposes";

/** Permission strings, exactly the controller's `[HasPermission]` values. */
export const FILE_MANAGER_PERMISSIONS = {
  view: "filemanager.view",
  create: "filemanager.create",
  edit: "filemanager.edit",
  delete: "filemanager.delete",
} as const;

/** The server's cap per upload request (BR-FMG-002). */
export const MAX_FILES_PER_UPLOAD = 5;

/** Sub-folders first, then files (the old listing's order), as one list for the table. */
export function contentRows(contents: FolderContentsDto | undefined): ContentRow[] {
  if (!contents) return [];
  return [
    ...contents.folders.map((item): ContentRow => ({ kind: "folder", id: item.folderId, name: item.folderName, item })),
    ...contents.files.map((item): ContentRow => ({ kind: "file", id: item.fileId, name: item.fileName, item })),
  ];
}

/** Name search over the loaded folder (the folder endpoint is not paged). */
export function filterByName<T extends { name: string }>(rows: readonly T[], search: string): T[] {
  const needle = search.trim().toLowerCase();
  return needle ? rows.filter((row) => row.name.toLowerCase().includes(needle)) : [...rows];
}

/** The Type column: "File folder", or the extension in capitals ("PDF"). */
export function typeLabel(row: ContentRow): string {
  return row.kind === "folder" ? "File folder" : row.item.extension.replace(/^\./, "").toUpperCase() || "File";
}

/** The Type column of a trash row. */
export function trashTypeLabel(item: TrashItemDto): string {
  return item.itemType === "folder" ? "File folder" : (item.extension ?? "").replace(/^\./, "").toUpperCase() || "File";
}

export const sizeLabel = formatBytes;

/** `?folder=` of the page: a positive id, else the top level. */
export function folderFromParam(value: string | null): number | null {
  const id = Number(value);
  return Number.isInteger(id) && id > 0 ? id : null;
}

/**
 * "Deleted by" of a trash row: the HRIS name the server resolved (final fix wave), else the id, else "Unknown".
 *
 * @example
 * deletedByLabel({ deletedBy: 7, deletedByName: "Ana Reyes" }) // → "Ana Reyes"
 * deletedByLabel({ deletedBy: 7 })                             // → "Employee #7"
 * deletedByLabel({})                                           // → "Unknown"
 */
export function deletedByLabel(row: { deletedBy?: number; deletedByName?: string | null }): string {
  if (row.deletedByName) return row.deletedByName;
  return row.deletedBy === undefined ? "Unknown" : `Employee #${row.deletedBy}`;
}

export function refOf(row: ContentRow): ItemRef {
  return { kind: row.kind, id: row.id, name: row.name };
}

/** Delete confirmation (ruling R16): honest, it moves to the Trash. */
export function trashWording(item: ItemRef) {
  return {
    title: "Move to Trash?",
    description: item.kind === "folder"
      ? `"${item.name}" and everything inside it will be moved to the Trash. An administrator can restore it from there.`
      : `"${item.name}" will be moved to the Trash. An administrator can restore it from there.`,
    confirmLabel: "Move to Trash",
  };
}

/** Purge confirmation: permanent for the stored file. */
export function purgeWording(item: Pick<TrashItemDto, "name" | "itemType">) {
  return {
    title: "Delete permanently?",
    description: item.itemType === "folder"
      ? `This cannot be undone. The files that were deleted with "${item.name}" are removed from the server and cannot be restored.`
      : `This cannot be undone. "${item.name}" is removed from the server and cannot be restored.`,
    confirmLabel: "Delete permanently",
  };
}
