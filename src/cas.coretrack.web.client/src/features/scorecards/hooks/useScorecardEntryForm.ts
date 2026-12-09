import { useEffect, useMemo } from "react";
import { useForm, useWatch } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useSingleOptionDefault } from "@shared/coretrack/hooks/useSingleOptionDefault";
import type { DateRange } from "@shared/coretrack/lib/period";
import { scorecardPath } from "@features/scorecards/lib/scorecardRules";
import {
  scorecardQueries, useScorecardBusinessUnits, useScorecardDepartments, useScorecardEmployees, useScorecardSummaryReport,
} from "@features/scorecards/queries";
import {
  isValidPeriod, scorecardEntryDefaults, scorecardEntrySchema, type ScorecardEntryValues,
} from "@features/scorecards/schema";

/**
 * The data-entry form (BR-SCR-001): the Employee Information pickers, the live Summary Report for
 * the chosen employee and period, and the submit. The business unit is required and the
 * employee list is that roster team's members (ISS-001): changing the department clears the business unit and the
 * employee, changing the business unit clears the employee, and the list then picks its first employee (prototype).
 */
export function useScorecardEntryForm() {
  const navigate = useNavigate();
  const create = scorecardQueries.useCreate();
  const form = useForm<ScorecardEntryValues>({
    resolver: yupResolver(scorecardEntrySchema),
    defaultValues: scorecardEntryDefaults,
    mode: "onSubmit",
  });
  const { control, setValue, getValues, formState } = form;

  const [departmentId, businessUnitId, employeeId, periodStartDate, periodEndDate] = useWatch({
    control,
    name: ["departmentId", "businessUnitId", "employeeId", "periodStartDate", "periodEndDate"],
  });

  const departments = useScorecardDepartments();
  const businessUnits = useScorecardBusinessUnits(departmentId > 0 ? departmentId : null);
  const employees = useScorecardEmployees(departmentId > 0 ? departmentId : null, businessUnitId ?? null);

  // Pick the first employee whenever the list changes under the current choice.
  useEffect(() => {
    const list = employees.data;
    if (!list) return;
    if (!list.some((option) => option.id === getValues("employeeId"))) {
      setValue("employeeId", list[0]?.id ?? 0, { shouldValidate: formState.isSubmitted });
    }
  }, [employees.data, getValues, setValue, formState.isSubmitted]);

  const revalidate = { shouldValidate: formState.isSubmitted };

  function changeDepartment(id: number) {
    setValue("departmentId", id, revalidate);
    setValue("businessUnitId", null);
    setValue("employeeId", 0);
  }

  function changeBusinessUnit(id: number | null) {
    setValue("businessUnitId", id, revalidate);
    setValue("employeeId", 0);
  }

  // ISS-001: a caller who reaches exactly one department (or one roster team) has it selected already.
  useSingleOptionDefault(departments.data, departmentId, changeDepartment);
  useSingleOptionDefault(businessUnits.data, businessUnitId, changeBusinessUnit);

  function changePeriod(range: DateRange) {
    setValue("periodStartDate", range.start, revalidate);
    setValue("periodEndDate", range.end, revalidate);
  }

  const summaryParams = useMemo(
    () => (employeeId > 0 && isValidPeriod(periodStartDate, periodEndDate)
      ? { employeeId, periodStartDate, periodEndDate }
      : null),
    [employeeId, periodStartDate, periodEndDate],
  );
  const summary = useScorecardSummaryReport(summaryParams);

  const submit = form.handleSubmit(async (values) => {
    try {
      const created = await create.mutateAsync({
        departmentId: values.departmentId,
        employeeId: values.employeeId,
        evaluationDate: values.evaluationDate,
        periodStartDate: values.periodStartDate,
        periodEndDate: values.periodEndDate,
        supervisorComments: values.supervisorComments,
        supervisorSignature: values.supervisorSignature,
      });
      toast.success("Scorecard submitted successfully!");
      void navigate(scorecardPath(created.id));
    } catch (error) {
      if (applyServerErrors(form, Object.keys(scorecardEntrySchema.fields), error)) return;
      toast.error(apiErrorMessage(error, "Failed to submit scorecard. Please try again."));
    }
  });

  return {
    form, departments, businessUnits, employees, summaryParams, summary,
    period: periodStartDate || periodEndDate ? { start: periodStartDate, end: periodEndDate } : null,
    changeDepartment, changeBusinessUnit, changePeriod, submit, isSubmitting: create.isPending,
  };
}

export type ScorecardEntry = ReturnType<typeof useScorecardEntryForm>;
