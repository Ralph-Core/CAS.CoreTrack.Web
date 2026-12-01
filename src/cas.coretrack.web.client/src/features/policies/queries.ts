import {
  useMutation, useQueries, useQuery, useQueryClient, type UseMutationResult, type UseQueryResult,
} from "@tanstack/react-query";
import { createCrudQueries } from "@shared/api/queryFactory";
import type { ApiError, FileDownload } from "@shared/api/httpClient";
import type { DataTableResponse, DropDownDto } from "@shared/types/api.types";
import { policiesApi, policiesCrud } from "@features/policies/api";
import type {
  AddPolicyEmployeesResultDto, CreatePolicyInput, PolicyListItemDto, PolicyManagementRoleDto, PolicyMineItemDto,
  PolicySummaryDto, PolicySummaryRequest, PolicyTableRequest, SignPolicyRequest,
} from "@features/policies/types";

/** `useDetail` (the employee page header) and `useRemove`, with invalidation of every "policies" key. */
export const policyQueries = createCrudQueries("policies", policiesCrud);

const keys = policyQueries.keys;

/** Refetches everything about policies: after every write and after a 409/404 (the screen was out of date). */
export function useInvalidatePolicies(): () => Promise<void> {
  const client = useQueryClient();
  return () => client.invalidateQueries({ queryKey: keys.all });
}

/** The dashboard rows (cards and table); keeps the previous page on screen while the next loads. */
export function usePolicyTable(body: PolicyTableRequest): UseQueryResult<DataTableResponse<PolicyListItemDto>, ApiError> {
  return useQuery({ queryKey: [...keys.all, "table", body], queryFn: () => policiesApi.getPolicyTable(body), placeholderData: (previous) => previous });
}

/** The Document Summary; keeps the previous list on screen while a filter change reloads it. */
export function usePolicySummary(id: number, params: PolicySummaryRequest): UseQueryResult<PolicySummaryDto, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "summary", id, params],
    queryFn: () => policiesApi.getSummary(id, params),
    enabled: id > 0,
    placeholderData: (previous) => (previous?.documentId === id ? previous : undefined),
  });
}

/** My records (GET /mine). Refetched on mount, so an acknowledgement made elsewhere shows at once. */
export function useMyPolicies(): UseQueryResult<PolicyMineItemDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "mine"], queryFn: () => policiesApi.getMine(), refetchOnMount: "always" });
}

/**
 * The stamped .docx for the viewer: `employeeId` = that employee's acknowledged copy (GET /download?employeeId=),
 * omitted = GET /preview (my own copy, or the document for a manager). Never cached across mounts: a signature
 * changes the bytes.
 */
export function usePolicyFile(id: number, employeeId: number | undefined, enabled = true): UseQueryResult<FileDownload, ApiError> {
  return useQuery({
    queryKey: [...keys.all, "file", id, employeeId ?? "preview"],
    queryFn: () => (employeeId ? policiesApi.download(id, employeeId) : policiesApi.preview(id)),
    enabled: enabled && id > 0,
    gcTime: 0,
    staleTime: 0,
    retry: false,
  });
}

export function usePolicyManagementRoles(enabled: boolean): UseQueryResult<PolicyManagementRoleDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "management-roles"], queryFn: () => policiesApi.getManagementRoles(), enabled });
}

export function usePolicyDepartments(enabled: boolean): UseQueryResult<DropDownDto[], ApiError> {
  return useQuery({ queryKey: [...keys.all, "dropdowns", "departments"], queryFn: () => policiesApi.getDepartments(), enabled });
}

/**
 * One picker list per department (or per business unit), merged by id; `isLoading` while any is loading, `isError`
 * when any failed, and `retry` refetches the failed ones (a failed load shows an error with Retry, never an empty list).
 */
function mergeLists(queries: readonly Pick<UseQueryResult<DropDownDto[]>, "data" | "isLoading" | "isError" | "refetch">[]) {
  const seen = new Set<number>();
  const options: DropDownDto[] = [];
  for (const query of queries) {
    for (const option of query.data ?? []) {
      if (seen.has(option.id)) continue;
      seen.add(option.id);
      options.push(option);
    }
  }
  const retry = () => {
    for (const query of queries) if (query.isError) void query.refetch();
  };
  return { options, isLoading: queries.some((q) => q.isLoading), isError: queries.some((q) => q.isError), retry };
}

/** Business units of every chosen department, each tagged with its department (the employee picker needs it). */
export function usePolicyBusinessUnits(departmentIds: readonly number[]) {
  const queries = useQueries({
    queries: departmentIds.map((departmentId) => ({
      queryKey: [...keys.all, "dropdowns", "business-units", departmentId],
      queryFn: () => policiesApi.getBusinessUnits(departmentId),
    })),
  });
  const departmentOf = new Map<number, number>();
  queries.forEach((q, index) => q.data?.forEach((option) => departmentOf.set(option.id, departmentIds[index])));
  return { ...mergeLists(queries), departmentOf };
}

/**
 * Employees of the chosen business units when any is chosen, else of the chosen departments (the server's picker
 * takes one department and an optional business unit per call).
 */
export function usePolicyEmployees(departmentIds: readonly number[], units: readonly { departmentId: number; businessUnitId: number }[]) {
  const calls = units.length > 0
    ? units.map((u) => ({ departmentId: u.departmentId, businessUnitId: u.businessUnitId as number | undefined }))
    : departmentIds.map((departmentId) => ({ departmentId, businessUnitId: undefined as number | undefined }));
  const queries = useQueries({
    queries: calls.map((call) => ({
      queryKey: [...keys.all, "dropdowns", "employees", call.departmentId, call.businessUnitId ?? null],
      queryFn: () => policiesApi.getEmployees(call.departmentId, call.businessUnitId),
    })),
  });
  return mergeLists(queries);
}

/** Publish (multipart); refetches every policies key on success. */
export function usePublishPolicy(): UseMutationResult<PolicyListItemDto, ApiError, CreatePolicyInput> {
  const invalidate = useInvalidatePolicies();
  return useMutation({ mutationFn: (input: CreatePolicyInput) => policiesApi.create(input), onSuccess: invalidate });
}

export function useAddPolicyEmployees(): UseMutationResult<AddPolicyEmployeesResultDto, ApiError, { id: number; employeeIds: number[] }> {
  const invalidate = useInvalidatePolicies();
  return useMutation({ mutationFn: ({ id, employeeIds }) => policiesApi.addEmployees(id, employeeIds), onSuccess: invalidate });
}

export function useSignManagement(): UseMutationResult<void, ApiError, { id: number; body: SignPolicyRequest }> {
  const invalidate = useInvalidatePolicies();
  return useMutation({ mutationFn: ({ id, body }) => policiesApi.signManagement(id, body), onSuccess: invalidate });
}

export function useSignCopy(): UseMutationResult<void, ApiError, { id: number; employeeId: number; signature: string }> {
  const invalidate = useInvalidatePolicies();
  return useMutation({ mutationFn: ({ id, employeeId, signature }) => policiesApi.signCopy(id, employeeId, signature), onSuccess: invalidate });
}

export function useAcknowledgePolicy(): UseMutationResult<void, ApiError, { id: number; signature: string }> {
  const invalidate = useInvalidatePolicies();
  return useMutation({ mutationFn: ({ id, signature }) => policiesApi.acknowledge(id, signature), onSuccess: invalidate });
}
