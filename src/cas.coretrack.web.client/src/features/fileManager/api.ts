import { createCrudApi } from "@shared/api/crudFactory";
import { request, requestBlob, requestVoid } from "@shared/api/httpClient";
import type {
  AllowedTypeDto, FileItemDto, FolderContentsDto, FolderItemDto, FolderNodeDto, TrashItemDto,
} from "@features/fileManager/types";

const base = "/api/file-manager";
type Kind = "folder" | "file";
const segment = (kind: Kind) => (kind === "folder" ? "folders" : "files");

/**
 * `FileManagerController` (`api/file-manager`). The factory supplies the resource name and key space only: the
 * controller has no `GET /{id}` / `/table` / `/dropdown`, so none of the factory's own calls is used. Every
 * endpoint is added below. Files travel as Blobs through the authenticated client (never a URL with a token).
 */
export const fileManagerCrud = createCrudApi<FolderContentsDto, never, never>("file-manager");

export const fileManagerApi = {
  ...fileManagerCrud,

  /** GET /folders/tree: the flat list of live folders (the client builds the tree). */
  getTree: () => request<FolderNodeDto[]>({ url: `${base}/folders/tree`, method: "GET" }),

  /** GET /folders/root or /folders/{id}: sub-folders, files and the breadcrumb. */
  getFolder: (folderId: number | null) =>
    request<FolderContentsDto>({ url: `${base}/folders/${folderId ?? "root"}`, method: "GET" }),

  /** GET /allowed-types (ruling R14): what the upload dialog may offer. */
  getAllowedTypes: () => request<AllowedTypeDto[]>({ url: `${base}/allowed-types`, method: "GET" }),

  createFolder: (parentFolderId: number | null, name: string) =>
    request<FolderItemDto>({ url: `${base}/folders`, method: "POST", data: { parentFolderId, name } }),

  rename: (kind: Kind, id: number, name: string) =>
    requestVoid({ url: `${base}/${segment(kind)}/${id}/rename`, method: "PUT", data: { name } }),

  move: (kind: Kind, id: number, targetFolderId: number | null) =>
    requestVoid({ url: `${base}/${segment(kind)}/${id}/move`, method: "PUT", data: { targetFolderId } }),

  /** DELETE /folders/{id} or /files/{id}: to the Trash. */
  trash: (kind: Kind, id: number) => requestVoid({ url: `${base}/${segment(kind)}/${id}`, method: "DELETE" }),

  /** POST /files (multipart): `FolderId` (omitted = top level) and the files in `files`; all or nothing. */
  upload: (folderId: number | null, files: readonly File[]) => {
    const form = new FormData();
    if (folderId !== null) form.append("FolderId", String(folderId));
    files.forEach((file) => form.append("files", file));
    return request<FileItemDto[]>({ url: `${base}/files`, method: "POST", data: form });
  },

  /** GET /files/{id}/view and /download: the bytes. */
  view: (id: number) => requestBlob({ url: `${base}/files/${id}/view`, method: "GET" }),
  download: (id: number) => requestBlob({ url: `${base}/files/${id}/download`, method: "GET" }),

  getTrash: () => request<TrashItemDto[]>({ url: `${base}/trash`, method: "GET" }),
  restore: (kind: Kind, id: number) => requestVoid({ url: `${base}/trash/${segment(kind)}/${id}/restore`, method: "POST" }),
  purge: (kind: Kind, id: number) => requestVoid({ url: `${base}/trash/${segment(kind)}/${id}`, method: "DELETE" }),
};
