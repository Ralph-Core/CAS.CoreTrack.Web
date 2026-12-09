import {
  useMutation, useQuery, useQueryClient, type UseMutationResult, type UseQueryResult,
} from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { pipsApi } from "@features/pips/api";
import type {
  CreatePipCheckInRequest,
  CreatePipRequest,
  PipDashboardSummaryDto,
  PipDashboardSummaryRequest,
  PipDetailDto,
  PipFormDto,
  PipListItemDto,
  PipTableRequest,
  SignRequest,
  UpdatePipCheckInRequest,
  UpdatePipRequest,
} from "@features/pips/types";

/** `useDetail`, `useCreate`, `useUpdate`, `useRemove` with invalidation of every "pips" key. */
export const pipQueries = createCrudQueries<PipDetailDto, CreatePipRequest, UpdatePipRequest>("pips", pipsApi);

const keys = pipQueries.keys;

/**
 * Refetches everything about PIPs. Used after every check-in add, edit, sign and delete (each moves the PIP's
 * version, so the next PIP or check-in signature must send the fresh one) and after a 409.
 */
export function useInvalidatePips(): () => Promise<void> {
  const client = useQueryClient();
  return () => client.invalidateQueries({ queryKey: keys.all });
}

/** The dashboard table; keeps the previous page on screen while the next loads. */
export function usePipTable(body: PipTableRequest): UseQueryResult<DataTableResponse<PipListItemDto>, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "table", body],
    queryFn: () => pipsApi.getPipTable(body),
    placeholderData: (previous) => previous,
  });
}

/** The dashboard tiles; keeps the previous figures on screen while a filter change reloads them. */
export function usePipDashboardSummary(params: PipDashboardSummaryRequest): UseQueryResult<PipDashboardSummaryDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dashboard-summary", params],
    queryFn: () => pipsApi.getDashboardSummary(params),
    placeholderData: (previous) => previous,
  });
}

/** My records (GET /mine). Refetched on mount, so a signature made elsewhere shows at once. */
export function useMyPips(): UseQueryResult<PipListItemDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "mine"], queryFn: () => pipsApi.getMine(), refetchOnMount: "always" });
}

/** The issue-card count, the cap and the active review objectives (GET /form). */
export function usePipForm(): UseQueryResult<PipFormDto, ApiError> {
  return useQuery({ queryKey: [...keys.all, "form"], queryFn: () => pipsApi.getForm() });
}

export function usePipDepartments(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "dropdowns", "departments"], queryFn: () => pipsApi.getDepartments() });
}

export function usePipBusinessUnits(departmentId: number | null): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "business-units", departmentId],
    queryFn: () => pipsApi.getBusinessUnits(departmentId as number),
    enabled: departmentId !== null && departmentId > 0,
  });
}

export function usePipEmployees(departmentId: number | null, businessUnitId: number | null): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "employees", departmentId, businessUnitId],
    queryFn: () => pipsApi.getEmployees(departmentId as number, businessUnitId as number),
    enabled: departmentId !== null && departmentId > 0 && businessUnitId !== null && businessUnitId > 0,
  });
}

export function usePipManagers(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "dropdowns", "managers"], queryFn: () => pipsApi.getManagers() });
}

/** The PIP's acknowledgement; refetches every PIP key on success. */
export function useAcknowledgePip(): UseMutationResult<void, ApiError, { id: number; body: SignRequest }> {
  const invalidate = useInvalidatePips();
  return useMutation({ mutationFn: ({ id, body }) => pipsApi.acknowledge(id, body), onSuccess: invalidate });
}

export type SaveCheckInVariables =
  | { id: number; checkInId?: undefined; body: CreatePipCheckInRequest }
  | { id: number; checkInId: number; body: UpdatePipCheckInRequest };

/**
 * Adds (no `checkInId`) or edits a check-in. The answer is the whole PIP, so the detail cache is seeded from it
 * at once; every PIP key is then refetched (the table's status and the version move with it).
 */
export function useSaveCheckIn(): UseMutationResult<PipDetailDto, ApiError, SaveCheckInVariables> {
  const client = useQueryClient();
  const invalidate = useInvalidatePips();
  return useMutation({
    mutationFn: (v: SaveCheckInVariables) =>
      v.checkInId === undefined ? pipsApi.addCheckIn(v.id, v.body as CreatePipCheckInRequest) : pipsApi.updateCheckIn(v.id, v.checkInId, v.body),
    onSuccess: (detail) => {
      client.setQueryData(keys.detail(detail.id), detail);
      return invalidate();
    },
  });
}

/** The employee signs one check-in with its version read. */
export function useAcknowledgeCheckIn(): UseMutationResult<void, ApiError, { id: number; checkInId: number; body: SignRequest }> {
  const invalidate = useInvalidatePips();
  return useMutation({
    mutationFn: ({ id, checkInId, body }) => pipsApi.acknowledgeCheckIn(id, checkInId, body),
    onSuccess: invalidate,
  });
}

export function useDeleteCheckIn(): UseMutationResult<void, ApiError, { id: number; checkInId: number }> {
  const invalidate = useInvalidatePips();
  return useMutation({ mutationFn: ({ id, checkInId }) => pipsApi.deleteCheckIn(id, checkInId), onSuccess: invalidate });
}
