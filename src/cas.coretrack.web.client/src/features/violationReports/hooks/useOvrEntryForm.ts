import { useEffect } from "react";
import { useForm, useWatch, type UseFormReturn } from "react-hook-form";
import { useQueryClient } from "@tanstack/react-query";
import { yupResolver } from "@hookform/resolvers/yup";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { applyServerErrors } from "@shared/lib/applyServerErrors";
import { apiErrorMessage } from "@shared/coretrack/lib/recordErrors";
import { useSingleOptionDefault } from "@shared/coretrack/hooks/useSingleOptionDefault";
import { useOvrTickCascade } from "@features/violationReports/hooks/useOvrTickCascade";
import { NO_KEPT, toTickRequests } from "@features/violationReports/lib/cascade";
import { isStaleTick, remapOvrErrors, tickFieldNames } from "@features/violationReports/lib/formErrors";
import { ovrPath } from "@features/violationReports/lib/ovrRules";
import {
  ovrQueries, useOvrBusinessUnits, useOvrDepartments, useOvrEmployees, useOvrPlacement, useOvrTeamLeads,
} from "@features/violationReports/queries";
import { ovrContentDefaults, ovrEntrySchema, type OvrContentValues, type OvrEntryValues } from "@features/violationReports/schema";

const FIELDS = Object.keys(ovrEntrySchema.fields);

/**
 * The data-entry form (BR-OVR-001..003). Department and Business Unit (the roster team) are both chosen first and are
 * required; the Employee Name list is that team's members. Changing the Department clears the Business Unit and the
 * employee, changing the Business Unit clears the employee (ISS-001). Picking the employee fills the read-only Position
 * only (BR-OVR-002 as amended by ADR 0011); the department and business unit are never sent (the create request has no
 * such field, and the server copies the department from HRIS). The supervisor signature is optional (BR-OVR-003).
 */
export function useOvrEntryForm() {
  const navigate = useNavigate();
  const create = ovrQueries.useCreate();
  const queryClient = useQueryClient();
  const form = useForm<OvrEntryValues>({
    resolver: yupResolver(ovrEntrySchema),
    defaultValues: { departmentId: 0, businessUnitId: null, ...ovrContentDefaults, supervisorSignature: "" },
    mode: "onSubmit",
  });
  const { control, setValue, getValues, formState } = form;
  const [departmentId, businessUnitId, employeeId] = useWatch({ control, name: ["departmentId", "businessUnitId", "employeeId"] });

  const departments = useOvrDepartments();
  const businessUnits = useOvrBusinessUnits(departmentId > 0 ? departmentId : null);
  const employees = useOvrEmployees(departmentId > 0 ? departmentId : null, businessUnitId ?? null);
  const teamLeads = useOvrTeamLeads();
  const placement = useOvrPlacement(employeeId > 0 ? employeeId : null);
  // The cascade, team-lead and write-up sections are shared with the edit page, whose values carry the same fields;
  // react-hook-form's types are invariant, so they get this form viewed through that subset.
  const content = form as unknown as UseFormReturn<OvrContentValues>;
  const cascade = useOvrTickCascade(content, NO_KEPT);

  // A team that no longer lists the chosen employee clears the choice.
  useEffect(() => {
    const list = employees.data;
    if (!list) return;
    const chosen = getValues("employeeId");
    if (chosen > 0 && !list.some((option) => option.id === chosen)) setValue("employeeId", 0);
  }, [employees.data, getValues, setValue]);

  function changeDepartment(id: number | null) {
    setValue("departmentId", id ?? 0, { shouldValidate: formState.isSubmitted });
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

  const position = placement.data?.employeeId === employeeId ? placement.data.positionTitle : null;

  const submit = form.handleSubmit(async (values) => {
    try {
      const created = await create.mutateAsync({
        employeeId: values.employeeId,
        teamLeadIds: [values.teamLead1Id, values.teamLead2Id].filter((id) => id > 0),
        ...toTickRequests(values),
        discussionSummary: values.discussionSummary,
        violationSummary: values.violationSummary,
        supervisorCommentsCommitments: values.supervisorCommentsCommitments,
        additionalNotes: values.additionalNotes,
        ...(values.supervisorSignature ? { supervisorSignature: values.supervisorSignature } : {}),
      });
      toast.success("Violation report submitted successfully!");
      void navigate(ovrPath(created.id));
    } catch (error) {
      // The setup changed while the form was open: the lists reload, ticks still offered stay.
      if (isStaleTick(error)) void queryClient.invalidateQueries({ queryKey: [...ovrQueries.keys.all, "cascade"] });
      if (applyServerErrors(form, [...FIELDS, ...tickFieldNames(values)], remapOvrErrors(error))) return;
      toast.error(apiErrorMessage(error, "Failed to submit the violation report. Please try again."));
    }
  });

  return {
    form, content, cascade, departmentId, businessUnitId, departments, businessUnits, employees, teamLeads, position,
    changeDepartment, changeBusinessUnit,
    submit, isSubmitting: create.isPending,
  };
}

export type OvrEntry = ReturnType<typeof useOvrEntryForm>;
