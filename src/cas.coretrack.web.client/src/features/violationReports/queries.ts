import {
  useMutation, useQuery, useQueryClient, type UseMutationResult, type UseQueryResult,
} from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { ovrApi } from "@features/violationReports/api";
import type {
  AcknowledgeOvrRequest,
  CreateOvrRequest,
  OvrCascadeDto,
  OvrCascadeRequest,
  OvrDashboardSummaryDto,
  OvrDashboardSummaryRequest,
  OvrDetailDto,
  OvrEmployeePlacementDto,
  OvrListItemDto,
  OvrTableRequest,
  UpdateOvrRequest,
} from "@features/violationReports/types";

/** `useDetail`, `useCreate`, `useUpdate`, `useRemove` with invalidation of every "violation-reports" key. */
export const ovrQueries = createCrudQueries<OvrDetailDto, CreateOvrRequest, UpdateOvrRequest>("violation-reports", ovrApi);

const keys = ovrQueries.keys;

/** Refetches everything about OVRs (after a signature, a 409 or a 404). */
export function useInvalidateOvrs(): () => Promise<void> {
  const client = useQueryClient();
  return () => client.invalidateQueries({ queryKey: keys.all });
}

/** The dashboard table; keeps the previous page on screen while the next loads. */
export function useOvrTable(body: OvrTableRequest): UseQueryResult<DataTableResponse<OvrListItemDto>, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "table", body],
    queryFn: () => ovrApi.getOvrTable(body),
    placeholderData: (previous) => previous,
  });
}

/** The dashboard tiles; keeps the previous figures while a filter change reloads them. */
export function useOvrDashboardSummary(params: OvrDashboardSummaryRequest): UseQueryResult<OvrDashboardSummaryDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dashboard-summary", params],
    queryFn: () => ovrApi.getDashboardSummary(params),
    placeholderData: (previous) => previous,
  });
}

/** My records (GET /mine). Refetched on mount, so a signature made elsewhere shows at once. */
export function useMyOvrs(): UseQueryResult<OvrListItemDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "mine"], queryFn: () => ovrApi.getMine(), refetchOnMount: "always" });
}

/**
 * The cascade's options for the current ticks (BR-OVR-001). The previous answer stays on screen while the next
 * loads (`isPlaceholderData`), so a tick never makes the lists flash empty; downstream ticks are dropped only
 * against an answer for exactly the ticks on screen.
 */
export function useOvrCascade(params: OvrCascadeRequest): UseQueryResult<OvrCascadeDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "cascade", params.violationTypeIds, params.offenseLevelIds],
    queryFn: () => ovrApi.getCascade(params),
    placeholderData: (previous) => previous,
  });
}

/** The picked employee's position and department (BR-OVR-002). */
export function useOvrPlacement(employeeId: number | null): UseQueryResult<OvrEmployeePlacementDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "placement", employeeId],
    queryFn: () => ovrApi.getPlacement(employeeId as number),
    enabled: employeeId !== null && employeeId > 0,
  });
}

export function useOvrDepartments(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "dropdowns", "departments"], queryFn: () => ovrApi.getDepartments() });
}

export function useOvrBusinessUnits(departmentId: number | null): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "business-units", departmentId],
    queryFn: () => ovrApi.getBusinessUnits(departmentId as number),
    enabled: departmentId !== null && departmentId > 0,
  });
}

/** The employee picker: the roster members of one team, so both the department and the business unit are needed. */
export function useOvrEmployees(
  departmentId: number | null,
  businessUnitId: number | null,
): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "employees", departmentId, businessUnitId],
    queryFn: () => ovrApi.getEmployees(departmentId as number, businessUnitId as number),
    enabled: departmentId !== null && departmentId > 0 && businessUnitId !== null && businessUnitId > 0,
  });
}

export function useOvrTeamLeads(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "dropdowns", "team-leads"], queryFn: () => ovrApi.getTeamLeads() });
}

/** The subject's acknowledgement; refetches every OVR key on success. */
export function useAcknowledgeOvr(): UseMutationResult<void, ApiError, { id: number; body: AcknowledgeOvrRequest }> {
  const invalidate = useInvalidateOvrs();
  return useMutation({ mutationFn: ({ id, body }) => ovrApi.acknowledge(id, body), onSuccess: invalidate });
}

/** The supervisor signature added later; refetches every OVR key on success. */
export function useSupervisorSignOvr(): UseMutationResult<void, ApiError, { id: number; signature: string }> {
  const invalidate = useInvalidateOvrs();
  return useMutation({ mutationFn: ({ id, signature }) => ovrApi.supervisorSign(id, { signature }), onSuccess: invalidate });
}
