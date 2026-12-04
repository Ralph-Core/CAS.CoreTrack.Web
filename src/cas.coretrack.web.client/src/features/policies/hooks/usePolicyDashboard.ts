import { useMemo, useState } from "react";
import { useAuth } from "@app/providers/AuthProvider";
import { useDataTable } from "@shared/hooks/useDataTable";
import { usePermission } from "@shared/hooks/usePermission";
import { POLICY_PERMISSIONS, parseViewMode, viewModeKey, type PolicyViewMode } from "@features/policies/lib/policyRules";
import { useInvalidatePolicies, usePolicyDepartments, usePolicyTable } from "@features/policies/queries";
import type { PolicyTableRequest } from "@features/policies/types";

/** Storage can throw (private modes, blocked cookies): the choice then lasts for this page only. */
function readStored(key: string): PolicyViewMode {
  try {
    return parseViewMode(localStorage.getItem(key));
  } catch {
    return "cards";
  }
}

function writeStored(key: string, mode: PolicyViewMode) {
  try {
    localStorage.setItem(key, mode);
  } catch {
    // ignored: see readStored
  }
}

/**
 * State and data behind the policy dashboard (ruling R10): paging (old default 12 rows, newest first), search, the
 * Department filter, and the card / table view kept per viewer (old `policy:view-mode`, default cards).
 */
export function usePolicyDashboard() {
  const { user } = useAuth();
  const { has } = usePermission();
  const key = viewModeKey(user?.userId);
  const invalidate = useInvalidatePolicies();
  const table = useDataTable({ defaultSort: "Id", defaultDirection: "desc", defaultPageSize: 12 });
  const [departmentId, setDepartmentId] = useState<number | null>(null);
  const [chosenMode, setChosenMode] = useState<{ key: string; mode: PolicyViewMode } | null>(null);
  const viewMode = chosenMode?.key === key ? chosenMode.mode : readStored(key);
  // The picker answers policy.create holders only (a DL gets their own department).
  const departments = usePolicyDepartments(has(POLICY_PERMISSIONS.create));

  const body = useMemo<PolicyTableRequest>(() => ({ ...table.request, departmentId: departmentId ?? undefined }), [table.request, departmentId]);
  const records = usePolicyTable(body);

  function changeViewMode(mode: PolicyViewMode) {
    setChosenMode({ key, mode });
    writeStored(key, mode);
  }

  function changeDepartment(id: number | null) {
    setDepartmentId(id);
    table.onPageChange(1);
  }

  /** Clear the filter and the search, then reload everything. */
  function refresh() {
    setDepartmentId(null);
    table.setSearch("");
    table.onPageChange(1);
    void invalidate();
  }

  return {
    table, records, viewMode, changeViewMode, departmentId, changeDepartment, refresh,
    departmentOptions: departments.data,
    isRefreshing: records.isFetching && !records.isLoading,
  };
}

export type PolicyDashboard = ReturnType<typeof usePolicyDashboard>;
