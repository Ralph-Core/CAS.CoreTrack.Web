import { useEffect } from "react";
import { useForm, useWatch } from "react-hook-form";
import { yupResolver } from "@hookform/resolvers/yup";
import { toast } from "sonner";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { keepOffered } from "@features/policies/lib/options";
import {
  usePolicyBusinessUnits, usePolicyDepartments, usePolicyEmployees, usePolicyManagementRoles, usePublishPolicy,
} from "@features/policies/queries";
import {
  toCreateInput, uploadPolicyDefaults, uploadPolicySchema, type AssignmentLevel, type UploadPolicyValues,
} from "@features/policies/schema";

const FIELDS = Object.keys(uploadPolicySchema.fields);

/**
 * The Upload Document dialog (rulings R3, R6): name, the .docx, the Assignment Level and its cascading pickers
 * (Departments → Business Units → Employees, each list loaded for the choices above it; a narrower choice drops
 * picks no longer offered), and the optional required signers. Only the chosen level's ids are sent.
 */
export function useUploadPolicyForm(open: boolean, onDone: () => void) {
  const publish = usePublishPolicy();
  const form = useForm<UploadPolicyValues>({
    resolver: yupResolver(uploadPolicySchema),
    defaultValues: uploadPolicyDefaults,
    mode: "onSubmit",
  });
  const { control, setValue, getValues, formState, reset } = form;
  const [level, departmentIds, businessUnitIds] = useWatch({ control, name: ["assignmentLevel", "departmentIds", "businessUnitIds"] });

  const departments = usePolicyDepartments(open);
  const roles = usePolicyManagementRoles(open);
  const wantsUnits = level !== "department";
  const businessUnits = usePolicyBusinessUnits(open && wantsUnits ? departmentIds : []);
  const units = businessUnitIds
    .filter((id) => businessUnits.departmentOf.has(id))
    .map((id) => ({ departmentId: businessUnits.departmentOf.get(id) as number, businessUnitId: id }));
  const employees = usePolicyEmployees(open && level === "employee" ? departmentIds : [], level === "employee" ? units : []);

  // Picks the new lists no longer offer are dropped once those lists have loaded.
  const unitOptions = businessUnits.options;
  const unitsSettled = !businessUnits.isLoading;
  useEffect(() => {
    if (!wantsUnits || !unitsSettled) return;
    const kept = keepOffered(getValues("businessUnitIds"), unitOptions);
    if (kept !== getValues("businessUnitIds")) setValue("businessUnitIds", [...kept]);
  }, [wantsUnits, unitsSettled, unitOptions, getValues, setValue]);

  const employeeOptions = employees.options;
  const employeesSettled = !employees.isLoading;
  useEffect(() => {
    if (level !== "employee" || !employeesSettled) return;
    const kept = keepOffered(getValues("employeeIds"), employeeOptions);
    if (kept !== getValues("employeeIds")) setValue("employeeIds", [...kept]);
  }, [level, employeesSettled, employeeOptions, getValues, setValue]);

  function changeLevel(next: AssignmentLevel) {
    setValue("assignmentLevel", next, { shouldValidate: formState.isSubmitted });
  }

  function setIds(name: "departmentIds" | "businessUnitIds" | "employeeIds" | "managementRoleIds", next: number[]) {
    setValue(name, next, { shouldDirty: true, shouldValidate: formState.isSubmitted });
  }

  const submit = form.handleSubmit(async (values) => {
    try {
      await publish.mutateAsync(toCreateInput(values));
      toast.success("Document submitted successfully!");
      reset(uploadPolicyDefaults);
      onDone();
    } catch (error) {
      if (applyServerErrors(form, FIELDS, error)) return;
      toast.error(apiErrorMessage(error, "Failed to save document. Please try again."));
    }
  });

  function close() {
    if (publish.isPending) return;
    reset(uploadPolicyDefaults);
    onDone();
  }

  return {
    form, level, departments, businessUnits, employees, roles,
    changeLevel, setIds, submit, close, isSubmitting: publish.isPending,
  };
}

export type UploadPolicyForm = ReturnType<typeof useUploadPolicyForm>;
