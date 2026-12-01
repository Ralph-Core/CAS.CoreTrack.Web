import { useState } from "react";
import { useParams, useSearchParams } from "react-router-dom";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { useDebounce } from "@shared/hooks/useDebounce";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { parseRecordId } from "@features/scorecards/lib/recordView";
import { capSummarySearch, parseSummaryFilter } from "@features/policies/lib/policyRules";
import { useInvalidatePolicies, usePolicySummary, useSignCopy, useSignManagement } from "@features/policies/queries";
import type { PolicyEmployeeStatusDto, PolicySignerDto, PolicySummaryFilter } from "@features/policies/types";

/** What the signature dialog is signing: a management role, or one employee's copy. */
export type SummarySigning =
  | { kind: "management"; signer: PolicySignerDto }
  | { kind: "copy"; employee: PolicyEmployeeStatusDto };

/** A refusal the page answers by reloading: signed meanwhile, not acknowledged yet, out of reach or gone. */
const isStale = (error: unknown) => error instanceof ApiError && (error.status === 409 || error.status === 404);

/**
 * The Document Summary's state (ruling R10): the route's id, the status filter in the URL (`?status=`, default All,
 * so the dashboard's Acknowledged / Pending links open it filtered), the server-side name search, and the two
 * signatures (ruling R6). A 409/404 on a signature toasts the server's message, reloads the summary and closes the
 * dialog; any other failure keeps the dialog open with the message.
 */
export function usePolicySummaryPage() {
  const id = parseRecordId(useParams().id);
  const [params, setParams] = useSearchParams();
  const status = parseSummaryFilter(params.get("status"));
  const [search, setSearch] = useState("");
  const debounced = useDebounce(search);
  const summary = usePolicySummary(id ?? 0, { status, search: debounced.trim() || undefined });
  const invalidate = useInvalidatePolicies();
  const signManagement = useSignManagement();
  const signCopy = useSignCopy();
  const [signing, setSigning] = useState<SummarySigning | null>(null);

  function changeStatus(next: PolicySummaryFilter) {
    setParams(next === "all" ? {} : { status: next }, { replace: true });
  }

  async function sign(signature: string) {
    if (!signing || id === null) return;
    try {
      if (signing.kind === "management") {
        await signManagement.mutateAsync({ id, body: { managementRoleId: signing.signer.managementRoleId, signature } });
        toast.success("Management signature submitted successfully!");
      } else {
        await signCopy.mutateAsync({ id, employeeId: signing.employee.employeeId, signature });
        toast.success("Signature submitted successfully!");
      }
    } catch (error) {
      if (!isStale(error)) throw error;
      toast.error(apiErrorMessage(error, "This document changed. It has been reloaded; review it and try again."));
      void invalidate();
    }
  }

  // 5a M5: never more than the server's 200 characters, so a long search cannot become a page-wide 400.
  const changeSearch = (value: string) => setSearch(capSummarySearch(value));

  return { id, summary, status, changeStatus, search, setSearch: changeSearch, signing, setSigning, sign };
}

export type PolicySummaryPageState = ReturnType<typeof usePolicySummaryPage>;
