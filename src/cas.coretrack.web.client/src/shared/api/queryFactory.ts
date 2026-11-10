import {
  useMutation,
  useQuery,
  useQueryClient,
  type UseMutationResult,
  type UseQueryResult,
} from "@tanstack/react-query";
import type { CrudApi } from "@shared/api/crudFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DataTableRequest, DataTableResponse, DropDownDto } from "@shared/types/api.types";

/**
 * Typed TanStack hooks for one resource, with invalidation already wired:
 * every mutation invalidates the resource's whole key space, so a create or
 * delete refreshes lists, tables and dropdowns without the caller remembering to.
 */
export function createCrudQueries<TDto, TCreate, TUpdate>(key: string, api: CrudApi<TDto, TCreate, TUpdate>) {
  const keys = {
    all: [key] as const,
    list: () => [key, "list"] as const,
    detail: (id: number) => [key, "detail", id] as const,
    dropdown: () => [key, "dropdown"] as const,
    table: (body: DataTableRequest, params?: Record<string, unknown>) =>
      [key, "table", body, params ?? {}] as const,
  };

  function useInvalidate() {
    const client = useQueryClient();
    return () => client.invalidateQueries({ queryKey: keys.all });
  }

  return {
    keys,

    useList: (): UseQueryResult<TDto[], ApiError> =>
      useQuery({ queryKey: keys.list(), queryFn: () => api.getAll() }),

    useDetail: (id: number | undefined): UseQueryResult<TDto, ApiError> =>
      useQuery({
        queryKey: keys.detail(id ?? 0),
        queryFn: () => api.getById(id as number),
        enabled: id !== undefined && id > 0,
      }),

    useDropDown: (): UseQueryResult<DropDownDto[], ApiError> =>
      useQuery({ queryKey: keys.dropdown(), queryFn: () => api.getDropDown() }),

    useTable: (
      body: DataTableRequest,
      params?: Record<string, unknown>,
    ): UseQueryResult<DataTableResponse<TDto>, ApiError> =>
      useQuery({
        queryKey: keys.table(body, params),
        queryFn: () => api.getTable(body, params),
        placeholderData: (previous) => previous, // keeps the table on screen while paging
      }),

    useCreate: (): UseMutationResult<TDto, ApiError, TCreate> => {
      const invalidate = useInvalidate();
      return useMutation({ mutationFn: (payload: TCreate) => api.create(payload), onSuccess: invalidate });
    },

    useUpdate: (): UseMutationResult<TDto, ApiError, { id: number; payload: TUpdate }> => {
      const invalidate = useInvalidate();
      return useMutation({
        mutationFn: ({ id, payload }: { id: number; payload: TUpdate }) => api.update(id, payload),
        onSuccess: invalidate,
      });
    },

    useRemove: (): UseMutationResult<void, ApiError, number> => {
      const invalidate = useInvalidate();
      return useMutation({ mutationFn: (id: number) => api.remove(id), onSuccess: invalidate });
    },
  };
}
