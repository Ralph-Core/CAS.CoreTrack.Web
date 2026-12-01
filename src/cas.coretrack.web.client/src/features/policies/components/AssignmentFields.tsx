import { useId } from "react";
import { useWatch } from "react-hook-form";
import { cn } from "@shared/lib/cn";
import { PILL_CLASS, SELECTED_CLASS } from "@shared/coretrack/lib/pill";
import { PickList } from "@features/policies/components/PickList";
import type { UploadPolicyForm } from "@features/policies/hooks/useUploadPolicyForm";
import { ASSIGNMENT_LEVELS } from "@features/policies/schema";

/**
 * Assignment Level (Department Only / Business Unit / Specific Employees) and its cascading pickers (old
 * PolicyTable.jsx upload dialog): departments always; business units for the two narrower levels; employees for
 * Specific Employees, from the chosen business units when any, else from the chosen departments.
 */
export function AssignmentFields({ upload }: { upload: UploadPolicyForm }) {
  const name = useId();
  const { form, level, departments, businessUnits, employees, changeLevel, setIds, isSubmitting } = upload;
  const [departmentIds, businessUnitIds, employeeIds] = useWatch({ control: form.control, name: ["departmentIds", "businessUnitIds", "employeeIds"] });
  const errors = form.formState.errors;

  return (
    <div className="min-w-0 space-y-4">
      <fieldset className="space-y-2" aria-describedby={errors.assignmentLevel ? `${name}-error` : undefined}>
        <legend className="text-sm font-medium">Assignment Level</legend>
        <div className="flex flex-wrap gap-2">
          {ASSIGNMENT_LEVELS.map((option) => (
            <label
              key={option.value}
              data-selected={level === option.value || undefined}
              className={cn(PILL_CLASS, SELECTED_CLASS, "cursor-pointer has-focus-visible:ring-3 has-focus-visible:ring-ring/50")}
            >
              <input
                type="radio" name={name} value={option.value} className="sr-only" disabled={isSubmitting}
                checked={level === option.value} onChange={() => changeLevel(option.value)}
              />
              {option.label}
            </label>
          ))}
        </div>
        {errors.assignmentLevel ? <p id={`${name}-error`} className="text-sm text-destructive">{errors.assignmentLevel.message}</p> : null}
      </fieldset>

      <PickList
        label="Select Departments"
        options={departments.data ?? []}
        isLoading={departments.isLoading}
        loadFailed={departments.isError}
        onRetry={() => void departments.refetch()}
        value={departmentIds}
        onChange={(next) => setIds("departmentIds", next)}
        disabled={isSubmitting}
        error={errors.departmentIds?.message}
      />
      {level !== "department" ? (
        <PickList
          label={level === "employee" ? "Select Business Units (optional)" : "Select Business Units"}
          options={businessUnits.options}
          isLoading={businessUnits.isLoading}
          loadFailed={businessUnits.isError}
          onRetry={businessUnits.retry}
          value={businessUnitIds}
          onChange={(next) => setIds("businessUnitIds", next)}
          disabled={isSubmitting}
          error={errors.businessUnitIds?.message}
          emptyMessage="Select a department first."
        />
      ) : null}
      {level === "employee" ? (
        <PickList
          label="Select Employee Names"
          options={employees.options}
          isLoading={employees.isLoading}
          loadFailed={employees.isError}
          onRetry={employees.retry}
          value={employeeIds}
          onChange={(next) => setIds("employeeIds", next)}
          disabled={isSubmitting}
          error={errors.employeeIds?.message}
          emptyMessage="Select a department first."
        />
      ) : null}
      <p className="text-xs text-muted-foreground">
        This document will be accessible to the selected departments, business units, and employees.
      </p>
    </div>
  );
}
