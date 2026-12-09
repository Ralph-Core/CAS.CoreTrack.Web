import {
  useMutation, useQuery, useQueryClient, type UseMutationResult, type UseQueryResult,
} from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { coachingApi } from "@features/coaching/api";
import type {
  AcknowledgeCoachingRequest,
  CoachingDashboardSummaryDto,
  CoachingDashboardSummaryRequest,
  CoachingDetailDto,
  CoachingFormDto,
  CoachingListItemDto,
  CoachingTableRequest,
  CoachingTemplateDto,
  CreateCoachingInput,
  UpdateCoachingInput,
} from "@features/coaching/types";

/** `useDetail`, `useCreate`, `useUpdate`, `useRemove` with invalidation of every "coaching" key. */
export const coachingQueries = createCrudQueries<CoachingDetailDto, CreateCoachingInput, UpdateCoachingInput>(
  "coaching",
  coachingApi,
);

const keys = coachingQueries.keys;

/** Refetches everything about coaching; used after a 409 so the page shows the server's current state. */
export function useInvalidateCoaching(): () => Promise<void> {
  const client = useQueryClient();
  return () => client.invalidateQueries({ queryKey: keys.all });
}

/** The dashboard table; keeps the previous page on screen while the next loads. */
export function useCoachingTable(
  body: CoachingTableRequest,
): UseQueryResult<DataTableResponse<CoachingListItemDto>, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "table", body],
    queryFn: () => coachingApi.getCoachingTable(body),
    placeholderData: (previous) => previous,
  });
}

/** The dashboard tiles; keeps the previous figures on screen while a filter change reloads them. */
export function useCoachingDashboardSummary(
  params: CoachingDashboardSummaryRequest,
): UseQueryResult<CoachingDashboardSummaryDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dashboard-summary", params],
    queryFn: () => coachingApi.getDashboardSummary(params),
    placeholderData: (previous) => previous,
  });
}

/** My records (GET /mine). Refetched on mount, so a signature made elsewhere shows at once. */
export function useMyCoaching(): UseQueryResult<CoachingListItemDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "mine"], queryFn: () => coachingApi.getMine(), refetchOnMount: "always" });
}

/** The checklists for a new log about this employee (GET form?employeeId=); off until an employee is chosen. */
export function useCoachingForm(employeeId: number | null): UseQueryResult<CoachingFormDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "form", employeeId],
    queryFn: () => coachingApi.getForm(employeeId as number),
    enabled: employeeId !== null && employeeId > 0,
    retry: false,
  });
}

/** The download dialog's templates (it mounts this only while open); may be empty (FR I2: the default layout). */
export function useCoachingTemplates(): UseQueryResult<CoachingTemplateDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "templates"], queryFn: () => coachingApi.getTemplates() });
}

export function useCoachingDepartments(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "dropdowns", "departments"], queryFn: () => coachingApi.getDepartments() });
}

export function useCoachingBusinessUnits(departmentId: number | null): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "business-units", departmentId],
    queryFn: () => coachingApi.getBusinessUnits(departmentId as number),
    enabled: departmentId !== null && departmentId > 0,
  });
}

export function useCoachingEmployees(
  departmentId: number | null,
  businessUnitId: number | null,
): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "employees", departmentId, businessUnitId],
    queryFn: () => coachingApi.getEmployees(departmentId as number, businessUnitId as number),
    enabled: departmentId !== null && departmentId > 0 && businessUnitId !== null && businessUnitId > 0,
  });
}

export function useAcknowledgeCoaching(): UseMutationResult<void, ApiError, { id: number; body: AcknowledgeCoachingRequest }> {
  const invalidate = useInvalidateCoaching();
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: AcknowledgeCoachingRequest }) => coachingApi.acknowledge(id, body),
    onSuccess: invalidate,
  });
}
