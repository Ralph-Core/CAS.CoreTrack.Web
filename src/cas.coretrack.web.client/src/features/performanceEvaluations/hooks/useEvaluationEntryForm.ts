import { useEffect, useMemo, useRef } from "react";
import { useForm, useWatch, type UseFormReturn } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useSingleOptionDefault } from "@shared/coretrack/hooks/useSingleOptionDefault";
import type { DateRange } from "@shared/coretrack/lib/period";
import { isValidPeriod } from "@features/scorecards/schema";
import { responsesFor, scorePreview, sectionsFromTemplate, toScoreRequests } from "@features/performanceEvaluations/lib/assessment";
import { evaluationPath } from "@features/performanceEvaluations/lib/evaluationRules";
import {
  evaluationQueries, useEvaluationBusinessUnits, useEvaluationDepartments, useEvaluationEmployees,
  useEvaluationSummaryReport, useEvaluationTemplate,
} from "@features/performanceEvaluations/queries";
import {
  evaluationEntryDefaults, evaluationEntrySchema, type EvaluationEditValues, type EvaluationEntryValues,
  type EvaluationResponseValue,
} from "@features/performanceEvaluations/schema";

const FIELDS = Object.keys(evaluationEntrySchema.fields);

/**
 * The data-entry form (BR-PEV-006): the Employee Information pickers (Scorecard's behaviour: changing the
 * department clears the business unit and the employee and picks the first employee), the live Summary
 * Report, the template the SERVER will score on (GET template?employeeId=, BR-PEV-009; never chosen from
 * the department picker), the live score preview, and the submit.
 */
export function useEvaluationEntryForm() {
  const navigate = useNavigate();
  const create = evaluationQueries.useCreate();
  const form = useForm<EvaluationEntryValues>({
    resolver: yupResolver(evaluationEntrySchema),
    defaultValues: evaluationEntryDefaults,
    mode: "onSubmit",
  });
  const { control, setValue, getValues, formState } = form;
  const revalidate = { shouldValidate: formState.isSubmitted };

  const [departmentId, businessUnitId, employeeId, evaluationDate, periodStartDate, periodEndDate, responses] = useWatch({
    control,
    name: ["departmentId", "businessUnitId", "employeeId", "evaluationDate", "periodStartDate", "periodEndDate", "responses"],
  });

  const departments = useEvaluationDepartments();
  const businessUnits = useEvaluationBusinessUnits(departmentId > 0 ? departmentId : null);
  const employees = useEvaluationEmployees(departmentId > 0 ? departmentId : null, businessUnitId ?? null);
  const template = useEvaluationTemplate(employeeId > 0 ? employeeId : null);
  const sections = useMemo(() => (template.data ? sectionsFromTemplate(template.data) : []), [template.data]);

  // Pick the first employee whenever the list changes under the current choice.
  useEffect(() => {
    const list = employees.data;
    if (!list) return;
    if (!list.some((option) => option.id === getValues("employeeId"))) {
      setValue("employeeId", list[0]?.id ?? 0, { shouldValidate: formState.isSubmitted });
    }
  }, [employees.data, getValues, setValue, formState.isSubmitted]);

  // One row per criterion of the employee's form. Scores typed for a criterion that is on the next
  // employee's form too survive the switch (the list is empty while that form loads).
  const typed = useRef<EvaluationResponseValue[]>([]);
  useEffect(() => {
    const current = getValues("responses");
    if (current.length > 0) typed.current = current;
    setValue("responses", responsesFor(sections, typed.current));
  }, [sections, getValues, setValue]);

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
    () => (employeeId > 0 && isValidPeriod(periodStartDate, periodEndDate) ? { employeeId, periodStartDate, periodEndDate } : null),
    [employeeId, periodStartDate, periodEndDate],
  );
  const summary = useEvaluationSummaryReport(summaryParams);
  const bands = template.data?.ratingBands ?? [];
  const score = scorePreview(sections, responses, bands);

  const submit = form.handleSubmit(async (values) => {
    try {
      const created = await create.mutateAsync({
        departmentId: values.departmentId,
        employeeId: values.employeeId,
        evaluationDate: values.evaluationDate,
        periodStartDate: values.periodStartDate,
        periodEndDate: values.periodEndDate,
        responses: toScoreRequests(values.responses),
        strengths: values.strengths,
        areasForImprovement: values.areasForImprovement,
        additionalRemarks: values.additionalRemarks || null,
        supervisorSignature: values.supervisorSignature,
      });
      toast.success("Performance evaluation submitted successfully!");
      void navigate(evaluationPath(created.id));
    } catch (error) {
      if (applyServerErrors(form, FIELDS, error)) return;
      toast.error(apiErrorMessage(error, "Failed to submit evaluation. Please try again."));
    }
  });

  // The assessment and action-plan components are shared with the detail page's edit form, whose values
  // are a subset of these (the same field names). react-hook-form's types are invariant, so they get
  // this form viewed through that subset.
  const editable = form as unknown as UseFormReturn<EvaluationEditValues>;

  return {
    form, editable, employeeId, evaluationDate, departments, businessUnits, employees, summaryParams, summary, template, sections, bands, score, responses,
    period: periodStartDate || periodEndDate ? { start: periodStartDate, end: periodEndDate } : null,
    changeDepartment, changeBusinessUnit, changePeriod, submit, isSubmitting: create.isPending,
  };
}

export type EvaluationEntry = ReturnType<typeof useEvaluationEntryForm>;
