import {
  useMutation, useQuery, useQueryClient, type UseMutationResult, type UseQueryResult,
} from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { scorecardsApi } from "@features/scorecards/api";
import type {
  AcknowledgeScorecardRequest,
  CreateScorecardRequest,
  ScorecardDashboardSummaryDto,
  ScorecardDashboardSummaryRequest,
  ScorecardDetailDto,
  ScorecardListItemDto,
  ScorecardSummaryReportDto,
  ScorecardSummaryReportRequest,
  ScorecardTableRequest,
  UpdateScorecardRequest,
} from "@features/scorecards/types";

/** `useDetail`, `useCreate`, `useRemove` (and `useUpdate`) with invalidation of every "scorecards" key. */
export const scorecardQueries = createCrudQueries<ScorecardDetailDto, CreateScorecardRequest, UpdateScorecardRequest>(
  "scorecards",
  scorecardsApi,
);

const keys = scorecardQueries.keys;

function useInvalidateScorecards() {
  const client = useQueryClient();
  return () => client.invalidateQueries({ queryKey: keys.all });
}

/** The dashboard table; keeps the previous page on screen while the next loads. */
export function useScorecardTable(
  body: ScorecardTableRequest,
): UseQueryResult<DataTableResponse<ScorecardListItemDto>, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "table", body],
    queryFn: () => scorecardsApi.getScorecardTable(body),
    placeholderData: (previous) => previous,
  });
}

/** The dashboard tiles; keeps the previous figures on screen while a filter change reloads them. */
export function useScorecardDashboardSummary(
  params: ScorecardDashboardSummaryRequest,
): UseQueryResult<ScorecardDashboardSummaryDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dashboard-summary", params],
    queryFn: () => scorecardsApi.getDashboardSummary(params),
    placeholderData: (previous) => previous,
  });
}

/** My records (GET /mine). Refetched on mount, so a signature made elsewhere shows at once. */
export function useMyScorecards(): UseQueryResult<ScorecardListItemDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "mine"], queryFn: () => scorecardsApi.getMine(), refetchOnMount: "always" });
}

/** The entry form's live Summary Report; off until an employee and a valid period are chosen. */
export function useScorecardSummaryReport(
  params: ScorecardSummaryReportRequest | null,
): UseQueryResult<ScorecardSummaryReportDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "summary-report", params],
    queryFn: () => scorecardsApi.getSummaryReport(params as ScorecardSummaryReportRequest),
    enabled: params !== null,
    retry: false,
  });
}

export function useScorecardDepartments(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "dropdowns", "departments"], queryFn: () => scorecardsApi.getDepartments() });
}

export function useScorecardBusinessUnits(departmentId: number | null): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "business-units", departmentId],
    queryFn: () => scorecardsApi.getBusinessUnits(departmentId as number),
    enabled: departmentId !== null && departmentId > 0,
  });
}

export function useScorecardEmployees(
  departmentId: number | null,
  businessUnitId: number | null,
): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "employees", departmentId, businessUnitId],
    queryFn: () => scorecardsApi.getEmployees(departmentId as number, businessUnitId as number),
    enabled: departmentId !== null && departmentId > 0 && businessUnitId !== null && businessUnitId > 0,
  });
}

export function useAcknowledgeScorecard(): UseMutationResult<void, ApiError, { id: number; body: AcknowledgeScorecardRequest }> {
  const invalidate = useInvalidateScorecards();
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: AcknowledgeScorecardRequest }) => scorecardsApi.acknowledge(id, body),
    onSuccess: invalidate,
  });
}

/** Sending changes no record, so nothing is invalidated. */
export function useEmailScorecard(): UseMutationResult<void, ApiError, number> {
  return useMutation({ mutationFn: (id: number) => scorecardsApi.email(id) });
}
