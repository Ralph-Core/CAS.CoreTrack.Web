import {
  useMutation, useQuery, useQueryClient, type UseMutationResult, type UseQueryResult,
} from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import type { ScorecardSummaryReportDto } from "@features/scorecards/types";
import { performanceEvaluationsApi } from "@features/performanceEvaluations/api";
import type {
  AcknowledgeEvaluationRequest,
  CreateEvaluationRequest,
  EvaluationDashboardSummaryDto,
  EvaluationDashboardSummaryRequest,
  EvaluationDetailDto,
  EvaluationListItemDto,
  EvaluationSummaryReportRequest,
  EvaluationTableRequest,
  EvaluationTemplateDto,
  UpdateEvaluationRequest,
} from "@features/performanceEvaluations/types";

/** `useDetail`, `useCreate`, `useUpdate`, `useRemove` with invalidation of every "performance-evaluations" key. */
export const evaluationQueries = createCrudQueries<EvaluationDetailDto, CreateEvaluationRequest, UpdateEvaluationRequest>(
  "performance-evaluations",
  performanceEvaluationsApi,
);

const keys = evaluationQueries.keys;

/** Refetches everything about evaluations; used after a 409 so the page shows the server's current state. */
export function useInvalidateEvaluations(): () => Promise<void> {
  const client = useQueryClient();
  return () => client.invalidateQueries({ queryKey: keys.all });
}

/** The dashboard table; keeps the previous page on screen while the next loads. */
export function useEvaluationTable(
  body: EvaluationTableRequest,
): UseQueryResult<DataTableResponse<EvaluationListItemDto>, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "table", body],
    queryFn: () => performanceEvaluationsApi.getEvaluationTable(body),
    placeholderData: (previous) => previous,
  });
}

/** The dashboard tiles; keeps the previous figures on screen while a filter change reloads them. */
export function useEvaluationDashboardSummary(
  params: EvaluationDashboardSummaryRequest,
): UseQueryResult<EvaluationDashboardSummaryDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dashboard-summary", params],
    queryFn: () => performanceEvaluationsApi.getDashboardSummary(params),
    placeholderData: (previous) => previous,
  });
}

/** My records (GET /mine). Refetched on mount, so a signature made elsewhere shows at once. */
export function useMyEvaluations(): UseQueryResult<EvaluationListItemDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "mine"],
    queryFn: () => performanceEvaluationsApi.getMine(),
    refetchOnMount: "always",
  });
}

/**
 * The form the server scores a new evaluation about this employee on (GET template?employeeId=);
 * off until an employee is chosen. Never picked from the department dropdown (BR-PEV-009).
 */
export function useEvaluationTemplate(employeeId: number | null): UseQueryResult<EvaluationTemplateDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "template", employeeId],
    queryFn: () => performanceEvaluationsApi.getTemplate({ employeeId: employeeId as number }),
    enabled: employeeId !== null && employeeId > 0,
    retry: false,
  });
}

/** The entry form's live Summary Report; off until an employee and a valid period are chosen. */
export function useEvaluationSummaryReport(
  params: EvaluationSummaryReportRequest | null,
): UseQueryResult<ScorecardSummaryReportDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "summary-report", params],
    queryFn: () => performanceEvaluationsApi.getSummaryReport(params as EvaluationSummaryReportRequest),
    enabled: params !== null,
    retry: false,
  });
}

export function useEvaluationDepartments(): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "departments"],
    queryFn: () => performanceEvaluationsApi.getDepartments(),
  });
}

export function useEvaluationBusinessUnits(departmentId: number | null): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "business-units", departmentId],
    queryFn: () => performanceEvaluationsApi.getBusinessUnits(departmentId as number),
    enabled: departmentId !== null && departmentId > 0,
  });
}

export function useEvaluationEmployees(
  departmentId: number | null,
  businessUnitId: number | null,
): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({
    queryKey: [...keys.all, "dropdowns", "employees", departmentId, businessUnitId],
    queryFn: () => performanceEvaluationsApi.getEmployees(departmentId as number, businessUnitId as number),
    enabled: departmentId !== null && departmentId > 0 && businessUnitId !== null && businessUnitId > 0,
  });
}

export function useAcknowledgeEvaluation(): UseMutationResult<void, ApiError, { id: number; body: AcknowledgeEvaluationRequest }> {
  const invalidate = useInvalidateEvaluations();
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: AcknowledgeEvaluationRequest }) => performanceEvaluationsApi.acknowledge(id, body),
    onSuccess: invalidate,
  });
}

/** Sending changes no record, so nothing is invalidated. */
export function useEmailEvaluation(): UseMutationResult<void, ApiError, number> {
  return useMutation({ mutationFn: (id: number) => performanceEvaluationsApi.email(id) });
}
