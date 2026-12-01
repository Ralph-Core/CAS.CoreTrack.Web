import { useState } from "react";
import { toast } from "sonner";
import { ApiError } from "@shared/api/httpClient";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { addedSummary, skippedLines, type SkippedLine } from "@features/policies/lib/policyRules";
import { useAddPolicyEmployees, useInvalidatePolicies, usePolicyDepartments, usePolicyEmployees } from "@features/policies/queries";

export interface AddEmployeesOutcome {
  summary: string;
  skipped: SkippedLine[];
}

/**
 * Add Employee (old AddEmployeeDialog.jsx; ruling R9): pick a department, tick employees (picks survive a change of
 * department), Add. The answer stays on screen: the added count and each skipped employee with the reason in words.
 */
export function useAddEmployees(documentId: number, open: boolean) {
  const add = useAddPolicyEmployees();
  const invalidate = useInvalidatePolicies();
  const departments = usePolicyDepartments(open);
  const [departmentId, setDepartmentId] = useState<number | null>(null);
  const employees = usePolicyEmployees(open && departmentId ? [departmentId] : [], []);
  const [selected, setSelected] = useState<number[]>([]);
  const [names, setNames] = useState<ReadonlyMap<number, string>>(new Map());
  const [error, setError] = useState<string | undefined>();
  const [outcome, setOutcome] = useState<AddEmployeesOutcome | null>(null);

  function choose(next: number[]) {
    // Remember the names of everyone picked, for the skipped list after other departments load.
    const known = new Map(names);
    for (const option of employees.options) if (next.includes(option.id)) known.set(option.id, option.name);
    setNames(known);
    setSelected(next);
    setError(undefined);
  }

  async function submit() {
    if (selected.length === 0) {
      setError("Select at least one employee.");
      return;
    }
    try {
      const result = await add.mutateAsync({ id: documentId, employeeIds: selected });
      const summary = addedSummary(result.added.length, result.skipped.length);
      setOutcome({ summary, skipped: skippedLines(result.skipped, names) });
      setSelected([]);
      if (result.added.length > 0) toast.success(summary);
      else toast.warning(summary);
    } catch (failure) {
      const message = apiErrorMessage(failure, "Failed to add employees. Please try again.");
      if (failure instanceof ApiError && failure.status === 400) {
        setError(message);
        return;
      }
      toast.error(message);
      if (failure instanceof ApiError && (failure.status === 409 || failure.status === 404)) void invalidate();
    }
  }

  function reset() {
    setDepartmentId(null);
    setSelected([]);
    setNames(new Map());
    setError(undefined);
    setOutcome(null);
  }

  return {
    departments, departmentId, setDepartmentId, employees, selected, choose, error, outcome, submit, reset,
    isSubmitting: add.isPending,
  };
}
