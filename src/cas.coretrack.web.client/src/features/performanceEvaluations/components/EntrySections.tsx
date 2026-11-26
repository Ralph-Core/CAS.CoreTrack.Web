import { Controller } from "react-hook-form";
import { useAuth } from "@app/providers/AuthProvider";
import { ApiError } from "@shared/api/httpClient";
import { Skeleton } from "@shared/components/ui/skeleton";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { apiErrorMessage, isNotFound } from "@shared/coretrack/lib/recordErrors";
import { LoadError } from "@features/scorecards/components/LoadError";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { longDate } from "@features/scorecards/lib/format";
import { ActionPlanFields } from "@features/performanceEvaluations/components/ActionPlanFields";
import { PerformanceAssessment } from "@features/performanceEvaluations/components/PerformanceAssessment";
import { SummaryFigures } from "@features/performanceEvaluations/components/SummaryFigures";
import type { EvaluationEntry } from "@features/performanceEvaluations/hooks/useEvaluationEntryForm";

/**
 * Performance Assessment on the entry form: the employee's evaluation form as the server will score it
 * (GET template?employeeId=, BR-PEV-009), the rating scale with the live band, and the overall. A 404
 * means the employee is outside the caller's scope; a 409 (about yourself, no form set up) carries the
 * server's reason.
 */
export function AssessmentFormSection({ entry }: { entry: EvaluationEntry }) {
  const { template, form, editable } = entry;
  let body;
  if (!(entry.employeeId > 0)) {
    body = <p className="text-sm text-muted-foreground">Choose an employee to load the evaluation form.</p>;
  } else if (template.isLoading) {
    body = (
      <div className="space-y-3" aria-busy="true" aria-label="Loading the evaluation form">
        <Skeleton className="h-24 w-full" />
        <Skeleton className="h-48 w-full" />
      </div>
    );
  } else if (template.isError) {
    body = isNotFound(template.error)
      ? <p role="alert" className="text-sm text-destructive">This employee is not available to you. Choose another employee.</p>
      : template.error instanceof ApiError && template.error.status === 409
        ? <p role="alert" className="text-sm text-destructive">{apiErrorMessage(template.error, "The evaluation form is not available.")}</p>
        : <LoadError error={template.error} what="the evaluation form" onRetry={() => void template.refetch()} />;
  } else {
    body = (
      <PerformanceAssessment
        sections={entry.sections} bands={entry.bands} responses={entry.responses} score={entry.score}
        register={editable.register} error={form.formState.errors.responses} disabled={entry.isSubmitting}
      />
    );
  }

  return (
    <FormSection
      title="Performance Assessment"
      description={
        <>
          Score each criterion from 0 to 5 (up to 2 decimals). A section rating is its average times its weight; the
          overall is their sum, rounded once to 3 decimals.
          {template.data ? <span className="mt-1 block">Form: {template.data.templateName}</span> : null}
        </>
      }
    >
      {/* No live region here: the rating card's status line announces the score; errors are alerts. */}
      <div className="min-w-0">{body}</div>
    </FormSection>
  );
}

/** Developmental Action Plan (BR-PEV-006): Strengths and Areas for Improvement required, Additional Remarks optional. */
export function ActionPlanFormSection({ entry }: { entry: EvaluationEntry }) {
  return (
    <FormSection
      title="Developmental Action Plan"
      description="The employee's strengths, what to improve and anything else to add. Tables and screenshots can be pasted."
    >
      <ActionPlanFields control={entry.editable.control} />
    </FormSection>
  );
}

/**
 * Evaluation Summary (old EvaluationSummary.jsx): Overall Score, Remarks (the band) and Date, then the
 * supervisor's signature ("Overall Evaluation By") and the employee who will sign ("Conforme").
 */
export function EvaluationSummaryFormSection({ entry }: { entry: EvaluationEntry }) {
  const { user } = useAuth();
  const { form } = entry;
  const employee = entry.employees.data?.find((option) => option.id === entry.employeeId);

  return (
    <FormSection title="Evaluation Summary" description="Sign to submit. The evaluation then waits for the employee's acknowledgement.">
      <SummaryFigures
        overall={entry.score?.overall ?? null}
        label={entry.score?.label ?? null}
        date={longDate(entry.evaluationDate || null)}
      />
      <div className="grid gap-4 md:grid-cols-2">
        <Controller
          control={form.control}
          name="supervisorSignature"
          render={({ field, fieldState }) => (
            <SignatureField
              label="Supervisor Signature" value={field.value} onChange={field.onChange} error={fieldState.error?.message}
              signerName={user?.fullName} signerCaption="Supervisor's Name" disabled={entry.isSubmitting}
            />
          )}
        />
        <div className="space-y-1.5">
          <p className="text-sm font-medium">Conforme</p>
          <div className="flex h-40 items-center justify-center rounded-lg border-2 border-dashed border-border px-4 text-center text-sm text-muted-foreground">
            Signed by the employee on acknowledgement
          </div>
          <p className="text-base font-semibold">{employee?.name ?? "Selected Employee"}</p>
          <p className="text-sm text-muted-foreground">Employee Name</p>
        </div>
      </div>
    </FormSection>
  );
}
