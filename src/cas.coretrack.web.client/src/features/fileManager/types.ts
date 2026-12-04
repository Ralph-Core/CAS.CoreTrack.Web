/** DTOs of `FileManagerController` (`api/file-manager`), camelCase as the server writes them (nulls are omitted). */

export interface FolderNodeDto {
  folderId: number;
  parentFolderId?: number;
  folderName: string;
}

export interface BreadcrumbDto {
  folderId: number;
  folderName: string;
}

export interface FolderItemDto {
  folderId: number;
  parentFolderId?: number;
  folderName: string;
  createdAt: string;
  itemCount: number;
  sizeBytes: number;
}

export interface FileItemDto {
  fileId: number;
  folderId?: number;
  fileName: string;
  /** Lowercase with its dot (".pdf"). */
  extension: string;
  contentType: string;
  sizeBytes: number;
  uploadedAt: string;
  /** BR-FMG-004: `GET /files/{id}/view` answers inline. */
  viewInline: boolean;
}

export interface FolderContentsDto {
  /** Absent for the top level. */
  folderId?: number;
  folderName?: string;
  parentFolderId?: number;
  breadcrumb: BreadcrumbDto[];
  folders: FolderItemDto[];
  files: FileItemDto[];
}

export type TrashItemType = "folder" | "file";

export interface TrashItemDto {
  itemType: TrashItemType;
  id: number;
  name: string;
  extension?: string;
  sizeBytes?: number;
  /** The parent folder's path ("Forms / 2026"); empty for the top level. */
  location: string;
  deletedAt: string;
  /** HRIS employee id of who deleted it. */
  deletedBy?: number;
  /** Their HRIS name ("Employee #id" when HRIS does not know them). */
  deletedByName?: string | null;
}

export interface AllowedTypeDto {
  /** Lowercase with its dot (".pdf"). */
  extension: string;
  contentType: string;
  maxBytes: number;
}

/** One row of the contents table: a folder or a file, in one list. */
export type ContentRow =
  | { kind: "folder"; id: number; name: string; item: FolderItemDto }
  | { kind: "file"; id: number; name: string; item: FileItemDto };

/** A folder or file the user picked a row action for (rename, move, delete). */
export interface ItemRef {
  kind: "folder" | "file";
  id: number;
  name: string;
}
