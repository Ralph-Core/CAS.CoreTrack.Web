import { useCallback } from "react";
import { useMutation, useQuery, useQueryClient, type UseQueryResult } from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import { ApiError, type FileDownload } from "@shared/api/httpClient";
import { fileManagerApi, fileManagerCrud } from "@features/fileManager/api";
import type {
  AllowedTypeDto, FileItemDto, FolderContentsDto, FolderNodeDto, ItemRef, TrashItemDto,
} from "@features/fileManager/types";

/** Only the key space is used (see api.ts): every File Manager query lives under `["file-manager", ...]`. */
export const fileManagerQueries = createCrudQueries("file-manager", fileManagerCrud);
const keys = fileManagerQueries.keys;

/** True for a refusal the screen answers by reloading: the item changed or is gone (409 / 404). */
export const isStale = (error: unknown) => error instanceof ApiError && (error.status === 409 || error.status === 404);

/** Refetches the tree, the open folder and the Trash: after every write and after a 409/404. */
export function useInvalidateFileManager(): () => Promise<void> {
  const client = useQueryClient();
  return () => client.invalidateQueries({ queryKey: keys.all });
}

/**
 * Refetches the listings (tree, folders, Trash) but not the open viewer's file: a viewer that got 404/409 calls it
 * once per failure without refetching itself (5b M4). Stable across renders, so an effect may depend on it.
 */
export function useInvalidateListings(): () => Promise<void> {
  const client = useQueryClient();
  return useCallback(
    () => client.invalidateQueries({ queryKey: keys.all, predicate: (query) => query.queryKey[keys.all.length] !== "view" }),
    [client],
  );
}

export function useFolderTree(): UseQueryResult<FolderNodeDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "tree"], queryFn: () => fileManagerApi.getTree(), retry: false });
}

/** The open folder (`null` = top level); keeps the previous listing on screen while the next loads. */
export function useFolderContents(folderId: number | null, enabled = true): UseQueryResult<FolderContentsDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "folder", folderId],
    queryFn: () => fileManagerApi.getFolder(folderId),
    enabled,
    retry: false,
    placeholderData: (previous) => previous,
  });
}

export function useAllowedTypes(enabled: boolean): UseQueryResult<AllowedTypeDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "allowed-types"], queryFn: () => fileManagerApi.getAllowedTypes(), enabled });
}

export function useTrashItems(enabled: boolean): UseQueryResult<TrashItemDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "trash"], queryFn: () => fileManagerApi.getTrash(), enabled, retry: false });
}

/** The file's bytes for the viewer; never cached across mounts. */
export function useViewFile(id: number, enabled: boolean): UseQueryResult<FileDownload, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "view", id],
    queryFn: () => fileManagerApi.view(id),
    enabled,
    gcTime: 0,
    staleTime: 0,
    retry: false,
  });
}

/** Every write refetches every File Manager key on success. */
export function useFileManagerMutations() {
  const invalidate = useInvalidateFileManager();
  const onSuccess = () => invalidate();
  return {
    createFolder: useMutation({
      mutationFn: ({ parentFolderId, name }: { parentFolderId: number | null; name: string }) =>
        fileManagerApi.createFolder(parentFolderId, name),
      onSuccess,
    }),
    rename: useMutation({
      mutationFn: ({ item, name }: { item: ItemRef; name: string }) => fileManagerApi.rename(item.kind, item.id, name),
      onSuccess,
    }),
    move: useMutation({
      mutationFn: ({ item, targetFolderId }: { item: ItemRef; targetFolderId: number | null }) =>
        fileManagerApi.move(item.kind, item.id, targetFolderId),
      onSuccess,
    }),
    trash: useMutation({ mutationFn: (item: ItemRef) => fileManagerApi.trash(item.kind, item.id), onSuccess }),
    upload: useMutation<FileItemDto[], Error, { folderId: number | null; files: File[] }>({
      mutationFn: ({ folderId, files }) => fileManagerApi.upload(folderId, files),
      onSuccess,
    }),
    restore: useMutation({ mutationFn: (item: ItemRef) => fileManagerApi.restore(item.kind, item.id), onSuccess }),
    purge: useMutation({ mutationFn: (item: ItemRef) => fileManagerApi.purge(item.kind, item.id), onSuccess }),
  };
}
