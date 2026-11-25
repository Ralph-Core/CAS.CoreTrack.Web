import { Controller } from "react-hook-form";
import { Link } from "react-router-dom";
import { useAuth } from "@app/providers/AuthProvider";
import { ROUTES } from "@app/routes/routes.config";
import { Button } from "@shared/components/ui/button";
import { PageHeader } from "@shared/components/common/PageHeader";
import { FormSection } from "@shared/coretrack/components/FormSection";
import { RichTextField } from "@shared/coretrack/components/RichTextField";
import { EmployeeInformationSection } from "@features/scorecards/components/EmployeeInformationSection";
import {
  SUPERVISOR_COMMENT_FEATURES, SUPERVISOR_COMMENT_IMAGE_MESSAGES, SUPERVISOR_COMMENT_LIMITS,
} from "@features/scorecards/lib/commentLimits";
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

  return (
    <div className="min-w-0 space-y-2">
      <PageHeader title="Scorecard Data Entry" description="Enter the scorecard data below:" />
      <form noValidate onSubmit={(event) => void entry.submit(event)} aria-label="Scorecard data entry">
        <EmployeeInformationSection entry={entry} />
        <SummaryReportPreview entry={entry} />

        <FormSection title="Supervisor Comments" description="Your comments on the employee's attendance and performance for the period.">
          {/* BR-SCR-007: tables and images; the server sanitises and checks the limits again. */}
          <Controller
            control={form.control}
            name="supervisorComments"
            render={({ field, fieldState }) => (
              <RichTextField
                label="Supervisor Comments" required placeholder="Enter supervisor comments..." minHeight="12rem"
                value={field.value} onChange={field.onChange} onBlur={field.onBlur} ref={field.ref} error={fieldState.error?.message}
                features={SUPERVISOR_COMMENT_FEATURES} limits={SUPERVISOR_COMMENT_LIMITS}
                imageMessages={SUPERVISOR_COMMENT_IMAGE_MESSAGES}
              />
            )}
          />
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
