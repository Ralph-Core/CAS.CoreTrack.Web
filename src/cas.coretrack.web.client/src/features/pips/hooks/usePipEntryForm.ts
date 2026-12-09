import { useEffect } from "react";
import { useForm, useWatch, type UseFormReturn } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useSingleOptionDefault } from "@shared/coretrack/hooks/useSingleOptionDefault";
import { emptyIssues, issueFieldNames, remapIssueErrors, toIssueRequests } from "@features/pips/lib/issues";
import { pipPath } from "@features/pips/lib/pipRules";
import { pipQueries, usePipBusinessUnits, usePipDepartments, usePipEmployees, usePipManagers } from "@features/pips/queries";
import { pipContentDefaults, pipEntrySchema, type PipContentValues, type PipEntryValues } from "@features/pips/schema";
import type { PipFormDto } from "@features/pips/types";

const FIELDS = Object.keys(pipEntrySchema.fields);

/**
 * The data-entry form (ruling R7): Department narrows the Employee list (changing it clears the employee and picks
 * the first of the new list, as Coaching's) and is not sent: the server saves the employee's placement department
 * (BR-PIP-007). The issue cards start at the server's `defaultIssueCount` (BR-PIP-002). Review Length is shown, never
 * sent (BR-PIP-001).
 */
export function usePipEntryForm(pipForm: PipFormDto) {
  const navigate = useNavigate();
  const create = pipQueries.useCreate();
  const form = useForm<PipEntryValues>({
    resolver: yupResolver(pipEntrySchema),
    defaultValues: {
      departmentId: 0, businessUnitId: null, employeeId: 0, ...pipContentDefaults,
      issues: emptyIssues(pipForm.defaultIssueCount), supervisorSignature: "",
    },
    mode: "onSubmit",
  });
  const { control, setValue, getValues, formState } = form;
  const [departmentId, businessUnitId] = useWatch({ control, name: ["departmentId", "businessUnitId"] });

  const departments = usePipDepartments();
  const businessUnits = usePipBusinessUnits(departmentId > 0 ? departmentId : null);
  const employees = usePipEmployees(departmentId > 0 ? departmentId : null, businessUnitId ?? null);
  const managers = usePipManagers();

  // Pick the first employee whenever the list changes under the current choice.
  useEffect(() => {
    const list = employees.data;
    if (!list) return;
    if (!list.some((option) => option.id === getValues("employeeId"))) {
      setValue("employeeId", list[0]?.id ?? 0, { shouldValidate: formState.isSubmitted });
    }
  }, [employees.data, getValues, setValue, formState.isSubmitted]);

  function changeDepartment(id: number) {
    setValue("departmentId", id, { shouldValidate: formState.isSubmitted });
    setValue("businessUnitId", null);
    setValue("employeeId", 0);
  }

  function changeBusinessUnit(id: number | null) {
    setValue("businessUnitId", id, { shouldValidate: formState.isSubmitted });
    setValue("employeeId", 0);
  }

  // ISS-001: a caller who reaches exactly one department (or one roster team) has it selected already.
  useSingleOptionDefault(departments.data, departmentId, changeDepartment);
  useSingleOptionDefault(businessUnits.data, businessUnitId, changeBusinessUnit);

  const submit = form.handleSubmit(async (values) => {
    try {
      const created = await create.mutateAsync({
        employeeId: values.employeeId,
        l1ManagerId: values.l1ManagerId,
        l2ManagerId: values.l2ManagerId,
        periodStart: values.periodStart,
        periodEnd: values.periodEnd,
        durationStart: values.durationStart,
        durationEnd: values.durationEnd,
        firstMonthEndReview: values.firstMonthEndReview,
        secondMonthEndReview: values.secondMonthEndReview || null,
        issues: toIssueRequests(values.issues),
        supervisorSignature: values.supervisorSignature,
      });
      toast.success("PIP submitted successfully!");
      void navigate(pipPath(created.id));
    } catch (error) {
      if (applyServerErrors(form, [...FIELDS, ...issueFieldNames(values.issues)], remapIssueErrors(error))) return;
      toast.error(apiErrorMessage(error, "Failed to submit the PIP. Please try again."));
    }
  });

  // The period, manager and issue sections are shared with the edit page, whose values carry the same fields;
  // react-hook-form's types are invariant, so they get this form viewed through that subset.
  const content = form as unknown as UseFormReturn<PipContentValues>;

  return {
    form, content, departmentId, departments, businessUnits, employees, managers, maxIssues: pipForm.maxIssues,
    changeDepartment, changeBusinessUnit, submit, isSubmitting: create.isPending,
  };
}

export type PipEntry = ReturnType<typeof usePipEntryForm>;
