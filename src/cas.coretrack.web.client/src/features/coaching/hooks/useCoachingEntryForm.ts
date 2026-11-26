import { useEffect, useRef } from "react";
import { useForm, useWatch, type UseFormReturn } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import {
  checklistFieldNames, itemsFromForm, remapTickErrors, toTicks, type ChecklistItemValue,
} from "@features/coaching/lib/checklist";
import { coachingPath } from "@features/coaching/lib/coachingRules";
import {
  coachingQueries, useCoachingDepartments, useCoachingEmployees, useCoachingForm,
} from "@features/coaching/queries";
import {
  coachingEntryDefaults, coachingEntrySchema, type CoachingContentValues, type CoachingEntryValues,
} from "@features/coaching/schema";

const FIELDS = Object.keys(coachingEntrySchema.fields);

/**
 * The data-entry form (ruling R11): the Campaign/Department picker narrows the Employee Name list (changing it
 * clears the employee and picks the first of the new list, as Scorecard's); the checklists come from the SERVER
 * for the chosen employee's placement department (GET form?employeeId=, BR-CCH-005, BR-CCH-006), and that
 * department is what is sent (display only; the server resolves it again). No date is sent (BR-CCH-003).
 */
export function useCoachingEntryForm() {
  const navigate = useNavigate();
  const create = coachingQueries.useCreate();
  const form = useForm<CoachingEntryValues>({
    resolver: yupResolver(coachingEntrySchema),
    defaultValues: coachingEntryDefaults,
    mode: "onSubmit",
  });
  const { control, setValue, getValues, formState } = form;
  const [departmentId, employeeId] = useWatch({ control, name: ["departmentId", "employeeId"] });

  const departments = useCoachingDepartments();
  const employees = useCoachingEmployees(departmentId > 0 ? departmentId : null);
  const checklist = useCoachingForm(employeeId > 0 ? employeeId : null);

  // Pick the first employee whenever the list changes under the current choice.
  useEffect(() => {
    const list = employees.data;
    if (!list) return;
    if (!list.some((option) => option.id === getValues("employeeId"))) {
      setValue("employeeId", list[0]?.id ?? 0, { shouldValidate: formState.isSubmitted });
    }
  }, [employees.data, getValues, setValue, formState.isSubmitted]);

  // One row per offered item of the employee's department. Ticks and text for an item the next employee's list
  // also offers survive the switch (the list is empty while that one loads).
  const kept = useRef<ChecklistItemValue[]>([]);
  useEffect(() => {
    const current = getValues("items");
    if (current.length > 0) kept.current = current;
    setValue("items", checklist.data ? itemsFromForm(checklist.data, kept.current) : []);
  }, [checklist.data, getValues, setValue]);

  function changeDepartment(id: number) {
    setValue("departmentId", id);
    setValue("employeeId", 0);
  }

  const submit = form.handleSubmit(async (values) => {
    const { ticks, formIndexes } = toTicks(values.items);
    try {
      const created = await create.mutateAsync({
        departmentId: checklist.data?.departmentId ?? null,
        employeeId: values.employeeId,
        ticks,
        perfConcerns: values.perfConcerns,
        supervisorNotes: values.supervisorNotes,
        supervisorSignature: values.supervisorSignature,
        files: values.files,
      });
      toast.success("Coaching form submitted successfully!");
      void navigate(coachingPath(created.id));
    } catch (error) {
      const fields = [...FIELDS, ...checklistFieldNames(values.items)];
      if (applyServerErrors(form, fields, remapTickErrors(error, formIndexes))) return;
      toast.error(apiErrorMessage(error, "Failed to submit coaching form. Please try again."));
    }
  });

  // The checklist, concern and attachment sections are shared with the edit page, whose values carry the same
  // fields; react-hook-form's types are invariant, so they get this form viewed through that subset.
  const content = form as unknown as UseFormReturn<CoachingContentValues>;

  return {
    form, content, departmentId, employeeId, departments, employees, checklist, changeDepartment, submit,
    isSubmitting: create.isPending,
  };
}

export type CoachingEntry = ReturnType<typeof useCoachingEntryForm>;
