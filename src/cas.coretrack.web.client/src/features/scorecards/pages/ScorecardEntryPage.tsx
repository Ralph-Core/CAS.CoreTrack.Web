import { useId } from "react";
import { Controller } from "react-hook-form";
import { Link } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { Label } from "@shared/components/ui/label";
import { Textarea } from "@shared/components/ui/textarea";
import { PageHeader } from "@shared/components/common/PageHeader";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { EmployeeInformationSection } from "@features/scorecards/components/EmployeeInformationSection";
import { SignatureField } from "@features/scorecards/components/SignatureField";
import { SummaryReportPreview } from "@features/scorecards/components/SummaryReportPreview";
import { useScorecardEntryForm } from "@features/scorecards/hooks/useScorecardEntryForm";

/**
 * Scorecard Data Entry (BR-SCR-001): Employee Information inline, the live Summary Report,
 * Supervisor Comments, the supervisor's signature, Submit Scorecard. Required messages show
 * inline on submit; the server repeats every rule.
 */
export default function ScorecardEntryPage() {
  const entry = useScorecardEntryForm();
  const { user } = useAuth();
  const { form } = entry;
  const { errors } = form.formState;
  const commentsId = useId();

  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title="Scorecard Data Entry" description="Enter the scorecard data below:" />
      <form noValidate onSubmit={(event) => void entry.submit(event)} aria-label="Scorecard data entry">
        <EmployeeInformationSection entry={entry} />
        <SummaryReportPreview entry={entry} />

        <FormSection title="Supervisor Comments" description="Your comments on the employee's attendance and performance for the period.">
          <div className="space-y-1.5">
            <Label htmlFor={commentsId}>Supervisor Comments<span aria-hidden className="text-destructive">*</span></Label>
            <Textarea
              id={commentsId} rows={4} placeholder="Enter supervisor comments..." aria-required
              aria-invalid={errors.supervisorComments ? true : undefined} {...form.register("supervisorComments")}
            />
            {errors.supervisorComments ? <p role="alert" className="text-sm text-destructive">{errors.supervisorComments.message}</p> : null}
          </div>
        </FormSection>

        <FormSection title="Supervisor Signature" description="Sign to submit. The scorecard then waits for the employee's acknowledgement.">
          <Controller
            control={form.control}
            name="supervisorSignature"
            render={({ field, fieldState }) => (
              <SignatureField
                label="Supervisor Signature"
                value={field.value}
                onChange={field.onChange}
                error={fieldState.error?.message}
                signerName={user?.fullName}
                signerCaption="Supervisor's Name"
                disabled={entry.isSubmitting}
              />
            )}
          />
        </FormSection>

        <div className="flex flex-wrap justify-end gap-2 border-t border-border pt-4">
          <Button asChild variant="outline"><Link to={ROUTES.scorecards}>Cancel</Link></Button>
          <Button type="submit" disabled={entry.isSubmitting}>
            {entry.isSubmitting ? "Submitting..." : "Submit Scorecard"}
          </Button>
        </div>
      </form>
    </div>
  );
}
