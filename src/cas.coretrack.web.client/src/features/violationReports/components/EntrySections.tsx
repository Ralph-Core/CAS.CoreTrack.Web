import { Controller } from "react-hook-form";
import { useAuth } from "@app/providers/AuthProvider";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { ChoiceField } from "@features/scorecards/components/EmployeeInformationSection";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { ReadOnlyFacts, TeamLeadFields } from "@features/violationReports/components/FormSections";
import type { OvrEntry } from "@features/violationReports/hooks/useOvrEntryForm";
import type { OvrEdit } from "@features/violationReports/hooks/useOvrEditForm";
import type { OvrDetailDto } from "@features/violationReports/types";

/**
 * Employee Information (old form: Employee Name, Position, Department, Team Lead Name). Department, then Business
 * Unit (the roster team), narrow the employee list; Position fills in from HRIS (BR-OVR-002).
 */
export function EmployeeFormSection({ entry }: { entry: OvrEntry }) {
  const { form, departments, businessUnits, employees } = entry;
  const { errors } = form.formState;
  return (
    <FormSection
      title="Employee Information"
      description="Who the report is about and their team leads. The position and department are taken from the employee's record."
    >
      <div className="grid gap-4 md:grid-cols-2">
        <ChoiceField
          label="Department" required value={entry.departmentId} options={departments.data}
          loading={departments.isLoading} error={errors.departmentId?.message} disabled={entry.isSubmitting}
          onChange={entry.changeDepartment}
        />
        <ChoiceField
          label="Business Unit" required value={entry.businessUnitId} options={businessUnits.data}
          loading={businessUnits.isLoading} error={errors.businessUnitId?.message}
          disabled={entry.isSubmitting || !(entry.departmentId > 0)} onChange={entry.changeBusinessUnit}
        />
      </div>
      <Controller
        control={form.control}
        name="employeeId"
        render={({ field, fieldState }) => (
          <ChoiceField
            label="Employee Name" required value={field.value} options={employees.data}
            loading={employees.isFetching} error={fieldState.error?.message}
            disabled={entry.isSubmitting || !(entry.departmentId > 0 && entry.businessUnitId !== null && entry.businessUnitId > 0)}
            onChange={(id) => field.onChange(id ?? 0)}
          />
        )}
      />
      <ReadOnlyFacts fields={[{ label: "Position", value: entry.position }]} />
      <TeamLeadFields form={entry.content} teamLeads={entry.teamLeads} disabled={entry.isSubmitting} />
    </FormSection>
  );
}

/** The edit page's people: the employee, position and department as saved; the team leads can change. */
export function EditEmployeeSection({ record, edit }: { record: OvrDetailDto; edit: OvrEdit }) {
  return (
    <FormSection title="Employee Information" description="The employee stays as saved; the team leads can change.">
      <ReadOnlyFacts
        fields={[
          { label: "Employee", value: record.employeeName },
          { label: "Position", value: record.positionTitle },
          { label: "Department", value: record.departmentName },
        ]}
      />
      <TeamLeadFields form={edit.form} teamLeads={edit.teamLeads} disabled={edit.isSaving} />
    </FormSection>
  );
}

/** BR-OVR-003: the supervisor may sign now or later from the report; the employee signs on acknowledgement. */
export function SupervisorSignatureSection({ entry }: { entry: OvrEntry }) {
  const { user } = useAuth();
  return (
    <FormSection
      title="Supervisor Signature"
      description="Optional. You can sign now, or later from the report. The report is completed once both you and the employee have signed."
    >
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
