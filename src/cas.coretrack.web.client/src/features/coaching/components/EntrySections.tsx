import { Controller, useWatch } from "react-hook-form";
import { useAuth } from "@app/providers/AuthProvider";
import { ApiError } from "@shared/api/httpClient";
import { Skeleton } from "@shared/components/ui/skeleton";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { apiErrorMessage, isNotFound } from "@shared/coretrack/lib/recordErrors";
import { ChoiceField } from "@features/scorecards/components/EmployeeInformationSection";
import { LoadError } from "@features/scorecards/components/LoadError";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { ChecklistFormSection } from "@features/coaching/components/FormSections";
import type { CoachingEntry } from "@features/coaching/hooks/useCoachingEntryForm";

/**
 * Employee Information (old form: Campaign/Department, Employee Name). Department, then Business Unit (the roster team), narrow the employee list; the
 * log is saved under the employee's placement department, which the server resolves and the form shows once the
 * employee is chosen (BR-CCH-006). There is no date: the coaching date is the day the log is saved (BR-CCH-003).
 */
export function EmployeeFormSection({ entry }: { entry: CoachingEntry }) {
  const { form, departments, businessUnits, employees, checklist } = entry;
  const businessUnitId = useWatch({ control: form.control, name: "businessUnitId" });
  const resolved = checklist.data?.departmentName;
  return (
    <FormSection
      title="Employee Information"
      description="Who the coaching is about. The coaching date is the day the log is submitted."
    >
      <div className="grid gap-4 md:grid-cols-2">
        <ChoiceField
          label="Campaign/Department" required value={entry.departmentId} options={departments.data}
          loading={departments.isLoading} error={form.formState.errors.departmentId?.message}
          onChange={(id) => entry.changeDepartment(id ?? 0)}
        />
        <ChoiceField
          label="Business Unit" required value={businessUnitId} options={businessUnits.data}
          disabled={!(entry.departmentId > 0)} loading={businessUnits.isLoading} error={form.formState.errors.businessUnitId?.message}
          onChange={entry.changeBusinessUnit}
        />
      </div>
      <Controller
        control={form.control}
        name="employeeId"
        render={({ field, fieldState }) => (
          <ChoiceField
            label="Employee Name" required value={field.value} options={employees.data}
            disabled={!(entry.departmentId > 0 && businessUnitId !== null && businessUnitId > 0)} loading={employees.isFetching} error={fieldState.error?.message}
            onChange={(id) => field.onChange(id ?? 0)}
          />
        )}
      />
      {resolved ? (
        <p className="text-sm text-muted-foreground">
          Saved under <span className="font-medium text-foreground">{resolved}</span>, the employee&apos;s placement department.
        </p>
      ) : null}
    </FormSection>
  );
}

/**
 * The checklists for the chosen employee (GET form?employeeId=). A 404 means the employee is outside the
 * caller's scope; a 409 (about yourself) carries the server's reason.
 */
export function EntryChecklistSection({ entry }: { entry: CoachingEntry }) {
  const { checklist } = entry;
  let body;
  if (!(entry.employeeId > 0)) {
    body = <p className="text-sm text-muted-foreground">Choose an employee to load the checklists.</p>;
  } else if (checklist.isLoading) {
    body = (
      <div className="grid gap-4 xl:grid-cols-2" aria-busy="true" aria-label="Loading the checklists">
        {[0, 1, 2, 3].map((n) => <Skeleton key={n} className="h-48 w-full" />)}
      </div>
    );
  } else if (checklist.isError) {
    body = isNotFound(checklist.error)
      ? <p role="alert" className="text-sm text-destructive">This employee is not available to you. Choose another employee.</p>
      : checklist.error instanceof ApiError && checklist.error.status === 409
        ? <p role="alert" className="text-sm text-destructive">{apiErrorMessage(checklist.error, "The checklists are not available.")}</p>
        : <LoadError error={checklist.error} what="the checklists" onRetry={() => void checklist.refetch()} />;
  }
  return <ChecklistFormSection form={entry.content} disabled={entry.isSubmitting}>{body}</ChecklistFormSection>;
}

/** The supervisor's signature only (Plan 03 fix: the employee signs on acknowledgement). */
export function SupervisorSignatureSection({ entry }: { entry: CoachingEntry }) {
  const { user } = useAuth();
  return (
    <FormSection title="Supervisor Signature" description="Sign to submit. The log then waits for the employee's response and signature.">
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
