import { Controller, useWatch } from "react-hook-form";
import { useAuth } from "@app/providers/AuthProvider";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { ChoiceField } from "@features/scorecards/components/EmployeeInformationSection";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { ManagerFields } from "@features/pips/components/PipFormSections";
import type { PipEntry } from "@features/pips/hooks/usePipEntryForm";
import type { PipDetailDto } from "@features/pips/types";

/**
 * Employee Information (old form: Department, Employee, L1 Manager, L2 Manager). Department, then Business Unit (the roster team),
 * narrow the employee list; the PIP is saved under the employee's placement department, which the server resolves
 * (BR-PIP-007).
 */
export function EmployeeFormSection({ entry }: { entry: PipEntry }) {
  const { form, departments, businessUnits, employees } = entry;
  const { errors } = form.formState;
  const hasDepartment = entry.departmentId > 0;
  const businessUnitId = useWatch({ control: form.control, name: "businessUnitId" }) ?? 0;
  return (
    <FormSection
      title="Employee Information"
      description="Who the PIP is about and their managers. The PIP is saved under the employee's own department."
    >
      <div className="grid gap-4 md:grid-cols-2">
        <ChoiceField
          label="Department" required value={entry.departmentId} options={departments.data}
          loading={departments.isLoading} error={errors.departmentId?.message} onChange={(id) => entry.changeDepartment(id ?? 0)}
        />
        <Controller
          control={form.control}
          name="businessUnitId"
          render={({ field }) => (
            <ChoiceField
              label="Business Unit" required value={field.value} options={businessUnits.data}
              disabled={!hasDepartment} loading={businessUnits.isLoading} error={errors.businessUnitId?.message}
              onChange={entry.changeBusinessUnit}
            />
          )}
        />
      </div>
      <Controller
        control={form.control}
        name="employeeId"
        render={({ field, fieldState }) => (
          <ChoiceField
            label="Employee" required value={field.value} options={employees.data}
            disabled={!hasDepartment || !(businessUnitId > 0)} loading={employees.isFetching} error={fieldState.error?.message}
            onChange={(id) => field.onChange(id ?? 0)}
          />
        )}
      />
      <ManagerFields form={entry.content} managers={entry.managers} disabled={entry.isSubmitting} />
    </FormSection>
  );
}

/** The supervisor's signature only: the employee signs on the acknowledgement page. */
export function SupervisorSignatureSection({ entry }: { entry: PipEntry }) {
  const { user } = useAuth();
  return (
    <FormSection title="Supervisor Signature" description="Sign to submit. The PIP then waits for the employee's signature.">
      <Controller
        control={entry.form.control}
        name="supervisorSignature"
        render={({ field, fieldState }) => (
          <SignatureField
            label="Supervisor Signature" value={field.value} onChange={field.onChange} error={fieldState.error?.message}
            signerName={user?.fullName} signerCaption="Supervisor's Name" disabled={entry.isSubmitting}
          />
        )}
      />
    </FormSection>
  );
}

/** The edit page's read-only part: the employee, position and department stay as saved (ruling R9). */
export function EditEmployeeFacts({ record }: { record: PipDetailDto }) {
  const fields = [
    { label: "Employee", value: record.employeeName },
    { label: "Position", value: record.positionTitle },
    { label: "Department", value: record.departmentName },
  ];
  return (
    <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-3">
      {fields.map((field) => (
        <div key={field.label} className="min-w-0">
          <dt className="text-sm text-muted-foreground">{field.label}</dt>
          <dd className="mt-0.5 text-sm font-semibold break-words">{field.value || "—"}</dd>
        </div>
      ))}
    </dl>
  );
}
